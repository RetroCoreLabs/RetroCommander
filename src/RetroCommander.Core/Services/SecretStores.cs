//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace RetroCommander.Core.Services;

/// <summary>
/// A safe place the operating system keeps passwords in for the user, such as the Windows
/// Credential Manager.
/// </summary>
/// <remarks>
/// A saved connection keeps its password here when the user chooses to keep it and the store is
/// there; otherwise it falls back to the encrypted file (<see cref="SavedConnectionStore"/>).
/// </remarks>
public interface ISecretStore
{
    /// <summary>
    /// Gets the name of the store, to show the user where a password is kept.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Keeps a secret under a key, replacing one already kept under it.
    /// </summary>
    /// <param name="key">
    /// The key.
    /// </param>
    /// <param name="secret">
    /// The secret.
    /// </param>
    /// <returns>
    /// True when it was kept.
    /// </returns>
    bool TryWrite(string key, string secret);

    /// <summary>
    /// Reads the secret kept under a key.
    /// </summary>
    /// <param name="key">
    /// The key.
    /// </param>
    /// <param name="secret">
    /// The secret, or empty when there is none.
    /// </param>
    /// <returns>
    /// True when one was found.
    /// </returns>
    bool TryRead(string key, out string secret);

    /// <summary>
    /// Removes the secret kept under a key.
    /// </summary>
    /// <param name="key">
    /// The key.
    /// </param>
    /// <returns>
    /// True when one was removed.
    /// </returns>
    bool Delete(string key);
}

/// <summary>
/// Picks the safe password store of this computer.
/// </summary>
/// <remarks>
/// Windows has the Credential Manager; Linux has the keyring (Secret Service) through libsecret,
/// when that library is installed; a Mac has the keychain (not yet run on a Mac, PLAN.md).
/// Anywhere else this gives null and passwords fall back to the encrypted file.
/// </remarks>
public static class SecretStores
{
    /// <summary>
    /// Gets the store of this computer, or null when there is none that RetroCommander can use.
    /// </summary>
    /// <returns>
    /// The store, or null.
    /// </returns>
    public static ISecretStore? ForThisComputer()
    {
        if (OperatingSystem.IsWindows())
            return new WindowsCredentialStore();

        if (OperatingSystem.IsLinux())
            return LinuxSecretStore.IsLibraryThere() ? new LinuxSecretStore() : null;

        if (OperatingSystem.IsMacOS())
            return MacKeychainStore.IsLibraryThere() ? new MacKeychainStore() : null;

        return null;
    }
}

/// <summary>
/// The Windows Credential Manager, as generic credentials of the current user on this computer.
/// </summary>
/// <remarks>
/// The calls are advapi32's CredWriteW, CredReadW, CredDeleteW and CredFree. Each key gets the
/// prefix <c>RetroCommander:</c> (Microsoft asks programs to prefix their names). A secret is kept
/// as UTF-8 and may be at most 2560 bytes, the store's limit; a longer one is not kept.
/// Windows Credential Manager shows them under "Windows Credentials", "Generic Credentials".
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class WindowsCredentialStore : ISecretStore
{
    private const string Prefix = "RetroCommander:";
    private const int GenericType = 1;          // CRED_TYPE_GENERIC
    private const int PersistLocalMachine = 2;  // CRED_PERSIST_LOCAL_MACHINE: this user, this computer
    private const int MaxBlob = 2560;           // CRED_MAX_CREDENTIAL_BLOB_SIZE
    private const int NotFound = 1168;          // ERROR_NOT_FOUND

    /// <inheritdoc/>
    public string Name => "Windows Credential Manager";

    /// <inheritdoc/>
    public bool TryWrite(string key, string secret)
    {
        byte[] blob = Encoding.UTF8.GetBytes(secret);
        if (blob.Length > MaxBlob)
            return false;

        IntPtr data = Marshal.AllocHGlobal(Math.Max(1, blob.Length));
        try
        {
            Marshal.Copy(blob, 0, data, blob.Length);
            Credential c = new Credential
            {
                Type = GenericType,
                TargetName = Prefix + key,
                CredentialBlobSize = blob.Length,
                CredentialBlob = data,
                Persist = PersistLocalMachine,
                UserName = Environment.UserName,
            };
            return CredWrite(ref c, 0);
        }
        finally
        {
            for (int i = 0; i < blob.Length; i++)
                Marshal.WriteByte(data, i, 0);
            Marshal.FreeHGlobal(data);
            Array.Clear(blob);
        }
    }

    /// <inheritdoc/>
    public bool TryRead(string key, out string secret)
    {
        secret = string.Empty;
        if (!CredRead(Prefix + key, GenericType, 0, out IntPtr found))
        {
            int error = Marshal.GetLastWin32Error();
            if (error == NotFound)
                return false;

            throw new Win32Exception(error, "Could not read '" + key + "' from the Windows Credential Manager");
        }

        try
        {
            Credential c = Marshal.PtrToStructure<Credential>(found);
            byte[] blob = new byte[c.CredentialBlobSize];
            if (blob.Length > 0)
                Marshal.Copy(c.CredentialBlob, blob, 0, blob.Length);
            secret = Encoding.UTF8.GetString(blob);
            Array.Clear(blob);
            return true;
        }
        finally
        {
            CredFree(found);
        }
    }

    /// <inheritdoc/>
    public bool Delete(string key) => CredDelete(Prefix + key, GenericType, 0);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref Credential credential, int flags);

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, int type, int flags);

    [DllImport("advapi32.dll", SetLastError = false)]
    private static extern void CredFree(IntPtr buffer);

    // CREDENTIALW, as wincred.h lays it out.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public int Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public long LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }
}
