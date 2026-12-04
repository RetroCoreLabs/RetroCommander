//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using System.Text.Json;

namespace RetroCommander.Core.Configuration
{
    /// <summary>
    /// Persistent settings for RetroCommander application.
    /// Stored in %APPDATA%\RetroCommander\settings.json
    /// </summary>
    public class RetroCommanderSettings
    {
        /// <summary>
        /// When true, skip NDFS info dialog and mount directly.
        /// Default: false (show dialog).
        /// </summary>
        public bool SkipNdfsInfoDialog { get; set; } = false;

        /// <summary>
        /// When true, skip BSD info dialog and mount directly.
        /// Default: false (show dialog).
        /// </summary>
        public bool SkipBsdInfoDialog { get; set; } = false;

        /// <summary>
        /// How disk images are opened when auto-mounted (double-click / navigate / F9 mount).
        /// One of "Auto", "ReadOnly", "ReadWrite" — see <see cref="Providers.MountMode"/>.
        ///
        /// "Auto" (default) mounts read-write when the file allows it and silently falls back to
        /// read-only otherwise. "ReadWrite" refuses to mount rather than silently degrading (useful
        /// when you intend to modify the image — e.g. NDFS rename / clear-entered need write access).
        /// "ReadOnly" always mounts read-only, protecting the image from any accidental change.
        ///
        /// The right-click "Open Read/Write" / "Open Read Only" commands override this per-mount.
        /// </summary>
        public string DefaultMountMode { get; set; } = "Auto";

        /// <summary>
        /// Parses <see cref="DefaultMountMode"/> into the enum, falling back to
        /// <see cref="Providers.MountMode.Auto"/> for an unrecognised value.
        /// </summary>
        public Providers.MountMode GetDefaultMountMode()
        {
            if (string.Equals(DefaultMountMode, "ReadOnly", System.StringComparison.OrdinalIgnoreCase))
                return Providers.MountMode.ReadOnly;
            if (string.Equals(DefaultMountMode, "ReadWrite", System.StringComparison.OrdinalIgnoreCase))
                return Providers.MountMode.ReadWrite;
            return Providers.MountMode.Auto;
        }

        /// <summary>
        /// Logging level for application.
        /// </summary>
        public string LogLevel { get; set; } = "Info";

        /// <summary>
        /// Default path for left panel on startup.
        /// </summary>
        public string? DefaultLeftPath { get; set; }

        /// <summary>
        /// Default path for right panel on startup.
        /// </summary>
        public string? DefaultRightPath { get; set; }

        /// <summary>
        /// Gets or sets the folder that holds the settings files (settings, saved connections, layouts). The app sets it
        /// at start from RetroFrame's folders (the home folder's Settings folder, %USERPROFILE%\RetroCore Labs\RetroCommander\Settings, UI style guide section 17); tests set their own.
        /// </summary>
        public static string? Folder
        {
            get => s_folderReader != null ? s_folderReader() : s_folder;
            set
            {
                // New folders start with no file kept in an old place.
                s_folder = value;
                s_folderReader = null;
                s_keptOld.Clear();
            }
        }

        // The settings files that stay in the old place because the new one had no room for them (name -> full path).
        private static readonly System.Collections.Generic.Dictionary<string, string> s_keptOld =
            new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static string? s_folder;
        private static FolderReader? s_folderReader;

        /// <summary>
        /// Reads the settings folder where it is now.
        /// </summary>
        /// <returns>
        /// The folder's full path.
        /// </returns>
        public delegate string FolderReader();

        /// <summary>
        /// Takes the settings folder from the app's folders each time it is needed, so a home folder moved while the
        /// program runs (the Storage page) is used at once, never the old one.
        /// </summary>
        /// <param name="reader">
        /// Gives the settings folder where it is now.
        /// </param>
        public static void FolderFrom(FolderReader reader)
        {
            s_folder = null;
            s_folderReader = reader;
            s_keptOld.Clear();
        }

        /// <summary>
        /// Keeps one settings file in its old place: it is read and written there instead of in <see cref="Folder"/>.
        /// </summary>
        /// <param name="name">
        /// The file name, for example <c>settings.json</c>.
        /// </param>
        /// <param name="path">
        /// The full path of the file in the old place.
        /// </param>
        public static void KeepInOldPlace(string name, string path) => s_keptOld[name] = path;

        /// <summary>
        /// Gets the full path of one settings file: in <see cref="Folder"/>, or in the old place when it was kept there.
        /// </summary>
        /// <param name="name">
        /// The file name, for example <c>layouts.json</c>.
        /// </param>
        /// <returns>
        /// The path to read and write.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when <see cref="Folder"/> was never set: nothing guesses a folder of its own.
        /// </exception>
        public static string FilePath(string name)
        {
            if (s_keptOld.TryGetValue(name, out string? old))
                return old;

            string folder = Folder ?? throw new InvalidOperationException("The settings folder was not set (RetroCommanderSettings.Folder).");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, name);
        }

        /// <summary>
        /// Gets the settings file path (see <see cref="FilePath"/>).
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// Thrown when <see cref="Folder"/> was never set: nothing guesses a folder of its own.
        /// </exception>
        public static string GetSettingsPath() => FilePath("settings.json");

        /// <summary>
        /// Loads settings from disk, or creates default if not found.
        /// </summary>
        public static RetroCommanderSettings Load()
        {
            string path = GetSettingsPath();

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var settings = JsonSerializer.Deserialize<RetroCommanderSettings>(json);
                    return settings ?? new RetroCommanderSettings();
                }
            }
            catch
            {
                // If load fails, return defaults
            }

            return new RetroCommanderSettings();
        }

        /// <summary>
        /// Saves settings to disk.
        /// </summary>
        public void Save()
        {
            try
            {
                Write();
            }
            catch (Exception ex)
            {
                // Log error but don't throw - settings save failures shouldn't crash app
                Console.WriteLine($"Warning: Failed to save settings: {ex.Message}");
            }
        }

        /// <summary>
        /// Saves settings to disk, and throws when it cannot.
        /// </summary>
        public void Write()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            string json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(GetSettingsPath(), json);
        }
    }
}
