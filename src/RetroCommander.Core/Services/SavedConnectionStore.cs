//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Services;

/// <summary>
/// One connection the user saved under a name: the kind, its settings, and the password when the
/// user chose to keep it.
/// </summary>
/// <param name="Name">
/// The name the user gave it, shown in the sidebar and the Open window.
/// </param>
/// <param name="KindId">
/// RetroIO's id for the kind, for example <c>sftp</c>.
/// </param>
/// <param name="Values">
/// The settings by RetroIO's ids. A secret setting (RetroIO marks it) is here only when
/// <paramref name="KeepsSecrets"/> is true.
/// </param>
/// <param name="KeepsSecrets">
/// True when the user chose to keep the password; false when it is asked for at every connect.
/// </param>
public sealed record SavedConnection(string Name, string KindId, IReadOnlyDictionary<string, string> Values, bool KeepsSecrets);

/// <summary>
/// Keeps the connections the user saved, in a file beside the RetroCommander settings.
/// </summary>
/// <remarks>
/// <para><b>Which settings are secret</b></para>
/// RetroIO marks a setting secret (<see cref="OptionDescription.Secret"/>), such as a password. No
/// setting is named here.
/// <para><b>How a kept password is stored, and why that is not safe (Ronny, 2026-11-30)</b></para>
/// Where the computer has a safe password store (<see cref="ISecretStore"/>, today the Windows
/// Credential Manager), a kept password goes there and the list holds only its key. Elsewhere:
/// it must work the same on every operating system, so a kept secret is encrypted (AES-GCM) with a
/// random key kept in a second file beside the list. That stops a casual look at the file, but
/// anyone who can read both files, as the user can, can get the password back. The program says
/// so where the user chooses to keep it. Not keeping it is always offered: then it is asked for at
/// every connect. A safer place (the Windows credential store, the Linux and Mac keyrings) is a
/// later plan item.
/// </remarks>
public sealed class SavedConnectionStore
{
    private const string SecretPrefix = "enc1:";
    private const string StorePrefix = "store:";

    private readonly string _fixedFile;
    private readonly string? _settingsName;

    // The file written: the user's own looked up now, or the one a test gave.
    private string _file => _settingsName != null ? Configuration.RetroCommanderSettings.FilePath(_settingsName) : _fixedFile;

    // The key file, beside the list.
    private string _keyFile => Path.ChangeExtension(_file, ".key");
    private readonly List<Stored> _list = new();
    private readonly ISecretStore? _secrets;

    /// <summary>
    /// Opens the store kept in the user's RetroCommander settings folder, with this computer's safe
    /// password store when it has one (<see cref="SecretStores.ForThisComputer"/>).
    /// </summary>
    public SavedConnectionStore()
        : this(Configuration.RetroCommanderSettings.FilePath("connections.json"), SecretStores.ForThisComputer())
    {
        // The user's own file is looked up each time it is written, so a home folder moved while the program runs
        // (the Storage page) is used at once.
        _settingsName = "connections.json";
    }

    /// <summary>
    /// Opens the store kept in the given file, keeping passwords in the given safe store.
    /// </summary>
    /// <param name="file">
    /// The file; it need not exist yet.
    /// </param>
    /// <param name="secrets">
    /// The safe password store, or null to keep passwords encrypted in a file beside the list.
    /// </param>
    public SavedConnectionStore(string file, ISecretStore? secrets)
        : this(file)
    {
        _secrets = secrets;
    }

    /// <summary>
    /// Gets the name of the safe store kept passwords go to, or null when they are kept encrypted
    /// in a file beside the list, which is not safe.
    /// </summary>
    public string? SecretPlace => _secrets?.Name;

    /// <summary>
    /// Opens the store kept in the given file; the key is kept beside it.
    /// </summary>
    /// <param name="file">
    /// The file; it need not exist yet.
    /// </param>
    public SavedConnectionStore(string file)
    {
        _fixedFile = file;
        if (!File.Exists(file))
            return;

        List<Stored>? read = JsonSerializer.Deserialize<List<Stored>>(File.ReadAllText(file));
        if (read != null)
            _list.AddRange(read);
    }

    /// <summary>
    /// Gets the saved connections, in the order they were saved, with their secrets put back.
    /// </summary>
    /// <returns>
    /// A new list.
    /// </returns>
    /// <exception cref="InvalidDataException">
    /// Thrown when a kept secret cannot be read back, such as when the key file was removed.
    /// </exception>
    public List<SavedConnection> All()
    {
        List<SavedConnection> all = new(_list.Count);
        for (int i = 0; i < _list.Count; i++)
            all.Add(Open(_list[i]));
        return all;
    }

    /// <summary>
    /// Finds a saved connection by name, ignoring case.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The connection, or null.
    /// </returns>
    public SavedConnection? Find(string name)
    {
        int i = IndexOf(name);
        return i < 0 ? null : Open(_list[i]);
    }

    /// <summary>
    /// Saves a connection, replacing one of the same name, and writes the file.
    /// </summary>
    /// <param name="kind">
    /// The kind, which says which of its settings are secret.
    /// </param>
    /// <param name="name">
    /// The name to save it under.
    /// </param>
    /// <param name="values">
    /// The settings as typed in.
    /// </param>
    /// <param name="keepSecrets">
    /// True to keep the secret settings, encrypted; false to leave them out.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="name"/> is empty.
    /// </exception>
    public void Save(IFileSourceKind kind, string name, IReadOnlyDictionary<string, string> values, bool keepSecrets)
    {
        ArgumentNullException.ThrowIfNull(kind);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A saved connection needs a name.", nameof(name));

        // What an older save of the same name kept in the safe store goes first.
        int old = IndexOf(name);
        if (old >= 0)
            ForgetSecrets(_list[old]);

        Dictionary<string, string> kept = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in values)
        {
            if (!IsSecret(kind, pair.Key))
                kept[pair.Key] = pair.Value;
            else if (keepSecrets && pair.Value.Length > 0)
                kept[pair.Key] = Keep(kind.Id, name.Trim(), pair.Key, pair.Value);
        }

        Stored entry = new Stored { Name = name.Trim(), KindId = kind.Id, Values = kept, KeepsSecrets = keepSecrets };
        int i = IndexOf(entry.Name);
        if (i < 0)
            _list.Add(entry);
        else
            _list[i] = entry;

        Write();
    }

    /// <summary>
    /// Removes a saved connection and writes the file.
    /// </summary>
    /// <param name="name">
    /// Its name.
    /// </param>
    /// <returns>
    /// True when one was removed.
    /// </returns>
    public bool Remove(string name)
    {
        int i = IndexOf(name);
        if (i < 0)
            return false;

        ForgetSecrets(_list[i]);
        _list.RemoveAt(i);
        Write();
        return true;
    }

    /// <summary>
    /// Tells whether a kind's setting is secret, as RetroIO marks it.
    /// </summary>
    /// <param name="kind">
    /// The kind.
    /// </param>
    /// <param name="id">
    /// The setting's id.
    /// </param>
    /// <returns>
    /// True for a secret setting, such as a password.
    /// </returns>
    public static bool IsSecret(IFileSourceKind kind, string id)
    {
        IReadOnlyList<OptionDescription> options = kind.ConnectionOptions;
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i].Id == id)
                return options[i].Secret;
        }

        return false;
    }

    private int IndexOf(string name)
    {
        for (int i = 0; i < _list.Count; i++)
        {
            if (string.Equals(_list[i].Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private SavedConnection Open(Stored s)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        bool allThere = true;
        foreach (KeyValuePair<string, string> pair in s.Values)
        {
            if (pair.Value.StartsWith(StorePrefix, StringComparison.Ordinal))
            {
                // Gone from the safe store (removed there by hand, or another computer): the
                // password is then asked for, as for one not kept.
                if (_secrets != null && _secrets.TryRead(pair.Value.Substring(StorePrefix.Length), out string secret))
                    values[pair.Key] = secret;
                else
                    allThere = false;
            }
            else
            {
                values[pair.Key] = pair.Value.StartsWith(SecretPrefix, StringComparison.Ordinal)
                    ? Decrypt(pair.Value.Substring(SecretPrefix.Length), s.Name)
                    : pair.Value;
            }
        }

        return new SavedConnection(s.Name, s.KindId, values, s.KeepsSecrets && allThere);
    }

    // Keeps one secret: in the safe store when there is one and it takes it, else encrypted here.
    private string Keep(string kindId, string name, string id, string secret)
    {
        string key = kindId + ":" + name.ToLowerInvariant() + ":" + id;
        if (_secrets != null && _secrets.TryWrite(key, secret))
            return StorePrefix + key;

        return SecretPrefix + Encrypt(secret);
    }

    private void ForgetSecrets(Stored s)
    {
        if (_secrets == null)
            return;

        foreach (KeyValuePair<string, string> pair in s.Values)
        {
            if (pair.Value.StartsWith(StorePrefix, StringComparison.Ordinal))
                _secrets.Delete(pair.Value.Substring(StorePrefix.Length));
        }
    }

    private void Write()
    {
        string? dir = Path.GetDirectoryName(_file);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllText(_file, JsonSerializer.Serialize(_list, new JsonSerializerOptions { WriteIndented = true }));
    }

    // AES-GCM: the text is the nonce (12 bytes), the tag (16) and the encrypted bytes, as base64.
    private string Encrypt(string secret)
    {
        byte[] plain = Encoding.UTF8.GetBytes(secret);
        byte[] packed = new byte[12 + 16 + plain.Length];
        Span<byte> nonce = packed.AsSpan(0, 12);
        RandomNumberGenerator.Fill(nonce);
        using (AesGcm aes = new AesGcm(Key(create: true), 16))
        {
            aes.Encrypt(nonce, plain, packed.AsSpan(28), packed.AsSpan(12, 16));
        }

        CryptographicOperations.ZeroMemory(plain);
        return Convert.ToBase64String(packed);
    }

    private string Decrypt(string text, string name)
    {
        try
        {
            byte[] packed = Convert.FromBase64String(text);
            byte[] plain = new byte[packed.Length - 28];
            using (AesGcm aes = new AesGcm(Key(create: false), 16))
            {
                aes.Decrypt(packed.AsSpan(0, 12), packed.AsSpan(28), packed.AsSpan(12, 16), plain);
            }

            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception e) when (e is CryptographicException || e is FormatException || e is FileNotFoundException || e is ArgumentException)
        {
            throw new InvalidDataException("The kept password of '" + name + "' cannot be read back (" + e.Message + "). Save the connection again with its password.", e);
        }
    }

    private byte[] Key(bool create)
    {
        if (File.Exists(_keyFile))
            return File.ReadAllBytes(_keyFile);

        if (!create)
            throw new FileNotFoundException("The key file is missing", _keyFile);

        byte[] key = RandomNumberGenerator.GetBytes(32);
        string? dir = Path.GetDirectoryName(_keyFile);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllBytes(_keyFile, key);
        return key;
    }

    // The form kept in the file.
    private sealed class Stored
    {
        public string Name { get; set; } = string.Empty;

        public string KindId { get; set; } = string.Empty;

        public Dictionary<string, string> Values { get; set; } = new();

        public bool KeepsSecrets { get; set; }
    }
}
