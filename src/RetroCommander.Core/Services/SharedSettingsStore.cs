//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Services;

/// <summary>
/// Keeps the settings a kind of source shares between all its connections, such as the link a
/// network of machines is reached through, by the kind's id.
/// </summary>
/// <remarks>
/// <para><b>What is kept</b></para>
/// A kind declares such settings through RetroIO's <see cref="ISharedSettingsKind"/>; this store
/// only keeps their values, as text by RetroIO's ids, and gives them to the kind before it opens.
/// No kind is named here.
/// <para><b>Where</b></para>
/// A small file beside the RetroCommander settings, or the file a test names.
/// </remarks>
public sealed class SharedSettingsStore
{
    private readonly string _fixedFile;
    private readonly string? _settingsName;

    // The file written: the user's own looked up now, or the one a test gave.
    private string _file => _settingsName != null ? Configuration.RetroCommanderSettings.FilePath(_settingsName) : _fixedFile;
    private Dictionary<string, Dictionary<string, string>> _byKind;

    /// <summary>
    /// Opens the store kept in the user's RetroCommander settings folder.
    /// </summary>
    public SharedSettingsStore()
        : this(Configuration.RetroCommanderSettings.FilePath("shared-settings.json"))
    {
        // The user's own file is looked up each time it is written, so a home folder moved while the program runs
        // (the Storage page) is used at once.
        _settingsName = "shared-settings.json";
    }

    /// <summary>
    /// Opens the store kept in the given file.
    /// </summary>
    /// <param name="file">
    /// The file; it need not exist yet.
    /// </param>
    public SharedSettingsStore(string file)
    {
        _fixedFile = file;
        _byKind = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(file))
        {
            Dictionary<string, Dictionary<string, string>>? read = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(file));
            if (read != null)
            {
                _byKind = new Dictionary<string, Dictionary<string, string>>(read, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    /// <summary>
    /// Gets the values kept for a kind.
    /// </summary>
    /// <param name="kindId">
    /// RetroIO's id for the kind.
    /// </param>
    /// <returns>
    /// A copy of the values, empty when none are kept.
    /// </returns>
    public Dictionary<string, string> Get(string kindId)
    {
        return _byKind.TryGetValue(kindId, out Dictionary<string, string>? v)
            ? new Dictionary<string, string>(v, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Keeps the values for a kind and writes the file.
    /// </summary>
    /// <param name="kindId">
    /// RetroIO's id for the kind.
    /// </param>
    /// <param name="values">
    /// The values, by RetroIO's ids.
    /// </param>
    public void Set(string kindId, IReadOnlyDictionary<string, string> values)
    {
        _byKind[kindId] = new Dictionary<string, string>(values, StringComparer.Ordinal);
        string? dir = Path.GetDirectoryName(_file);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(_file, JsonSerializer.Serialize(_byKind, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>
    /// Gives a kind that shares settings the values kept for it, before it opens a connection.
    /// </summary>
    /// <param name="kind">
    /// The kind; one that shares no settings is left as it is.
    /// </param>
    /// <returns>
    /// Null when the values are good or the kind shares none; otherwise RetroIO's reason, to be
    /// shown with a way to change the settings.
    /// </returns>
    public string? Apply(IFileSourceKind kind)
    {
        if (kind is not ISharedSettingsKind shared)
        {
            return null;
        }

        Dictionary<string, string> values = Get(kind.Id);
        string? problem = shared.CheckSharedSettings(values);
        if (problem != null)
        {
            return shared.SharedSettingsName + ": " + problem;
        }

        shared.ApplySharedSettings(values);
        return null;
    }
}
