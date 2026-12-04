//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using System.Text.Json;

namespace RetroCommander.Desktop.Themes
{
    /// <summary>
    /// Persisted UI preferences for RetroCommander, stored as a single JSON document at
    /// %USERPROFILE%\RetroCore Labs\RetroCommander\Settings\ui-settings.json. This is the one place that owns the on-disk
    /// settings shape; the theme choice (RetroFrame's ThemeManager, saved by App.SaveTheme) and the file viewer both read/write through it.
    ///
    /// A single in-memory instance (<see cref="Instance"/>) is loaded once at startup. Mutate its
    /// properties and call <see cref="Save"/> to persist.
    /// </summary>
    public sealed class UiSettings
    {
        // Curated default monospace stack for the file viewer (text + hex dumps).
        /// <summary>
        /// The default font family list for the File Viewer dialog, used as the starting value
        /// of <see cref="ViewerFontFamily"/>.
        /// </summary>
        public const string DefaultViewerFontFamily = "Consolas, Courier New, monospace";

        /// <summary>
        /// The default font size for the File Viewer dialog, used as the starting value of
        /// <see cref="ViewerFontSize"/>.
        /// </summary>
        public const double DefaultViewerFontSize = 13.0;

        /// <summary>
        /// The theme choice as RetroFrame's ThemeManager saves it (mode;light theme;dark theme); an old single
        /// theme id still loads. Null = first run, which follows Windows.
        /// </summary>
        public string? Theme { get; set; }

        /// <summary>
        /// Monospace font family used by the File Viewer dialog.
        /// </summary>
        public string ViewerFontFamily { get; set; } = DefaultViewerFontFamily;

        /// <summary>
        /// Font size (points) used by the File Viewer dialog.
        /// </summary>
        public double ViewerFontSize { get; set; } = DefaultViewerFontSize;

        /// <summary>
        /// When true, a mounted disk image is automatically unmounted once neither panel is showing
        /// it (its root or any subdirectory), so the "Mounts" list cannot grow without bound.
        /// Reference-counted by panel: a mount is kept while a panel is "inside" it. Off by default
        /// because auto-unmounting is surprising if unexpected.
        /// </summary>
        public bool AutoUnmountIdleDisks { get; set; } = false;

        /// <summary>
        /// When true, copying a file OUT of a mounted NDFS disk image to another filesystem saves
        /// NDFS-specific details (owner, dates, access, page layout) in a companion ".xat" sidecar
        /// file next to the copy, so they aren't silently dropped. Copies between two NDFS images
        /// always keep this information automatically, regardless of this setting. On by default —
        /// preserving metadata is the safer default for a tool built around retro filesystems.
        /// </summary>
        public bool PreserveNdfsMetadataOnExport { get; set; } = true;

        /// <summary>
        /// When true, copying a file INTO a mounted NDFS disk image restores NDFS-specific details
        /// (owner, dates, access, page layout) from a companion ".xat" sidecar file sitting next to
        /// the source, if one exists (typically produced by a previous export via
        /// <see cref="PreserveNdfsMetadataOnExport"/>). The sidecar itself is used only as metadata
        /// for its paired file — it is not copied into the NDFS image as a separate file. On by
        /// default, matching the export default.
        /// </summary>
        public bool UseXatMetadataOnImport { get; set; } = true;

        /// <summary>
        /// The last state of "Strip parity from text files (readable on the PC)" in the copy window
        /// shown when copying out of a file system that stores text with parity (an NDFS disk image)
        /// into a host folder. Off by default: a copy is byte for byte unless the user asks.
        /// </summary>
        public bool StripTextParityOnCopyOut { get; set; } = false;

        /// <summary>
        /// The main window's last size, place and monitor; nothing in it on the first run.
        /// </summary>
        public RetroFrame.Avalonia.Controls.WindowPlacement MainWindow { get; set; } = new();

        /// <summary>
        /// The tool windows' last sizes and places, by the tool's name (log, help).
        /// </summary>
        public System.Collections.Generic.Dictionary<string, RetroFrame.Avalonia.Controls.WindowPlacement> Tools { get; set; } = new();

        /// <summary>
        /// Puts a tool window where it was last time, and keeps its size and place when it closes.
        /// </summary>
        /// <param name="window">
        /// The window, not shown yet.
        /// </param>
        /// <param name="name">
        /// The tool's name.
        /// </param>
        /// <param name="save">
        /// Saves these settings.
        /// </param>
        internal void PlaceTool(Avalonia.Controls.Window window, string name, RetroFrame.Avalonia.Controls.WindowPlacement.PlacementChanged save)
        {
            if (!Tools.TryGetValue(name, out RetroFrame.Avalonia.Controls.WindowPlacement? placement))
            {
                placement = new RetroFrame.Avalonia.Controls.WindowPlacement();
                Tools.Add(name, placement);
            }

            bool first = placement.Width <= 0;
            placement.Track(window, save);

            // The first time a tool opens centred on the main window.
            if (first)
                window.WindowStartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner;
        }

        /// <summary>
        /// The side panel's last state: open, narrow strip or hidden.
        /// </summary>
        public RetroFrame.Avalonia.Controls.SidePanelState SidePanel { get; set; }

        /// <summary>
        /// The open side panel's last width.
        /// </summary>
        public double SidePanelWidth { get; set; } = RetroFrame.Avalonia.Controls.AppFrame.OpenWidth;

        /// <summary>
        /// The character ROM file the Directory listing window draws names with, chosen once in that
        /// window; null until one is chosen. RetroCommander ships no ROM.
        /// </summary>
        public string? CharacterRomPath { get; set; }

        // ------------------------------------------------------------------

        private static UiSettings? s_instance;

        /// <summary>
        /// The process-wide settings instance (loaded from disk on first access).
        /// </summary>
        public static UiSettings Instance => s_instance ??= Load();

        /// <summary>
        /// Gets or sets the file the settings are read from and written to; null for the user's own. The tests set it
        /// before the app starts, so they never touch the user's settings.
        /// </summary>
        internal static string? FileForTests { get; set; }

        private static string GetSettingsPath()
        {
            if (FileForTests != null)
                return FileForTests;
            // %USERPROFILE%\RetroCore Labs\RetroCommander\Settings (UI style guide section 17), or the old place when the new one had no room for it.
            _ = AppFiles.Folders;
            return RetroCommander.Core.Configuration.RetroCommanderSettings.FilePath("ui-settings.json");
        }

        private static UiSettings Load()
        {
            try
            {
                string file = GetSettingsPath();
                if (File.Exists(file))
                {
                    string json = File.ReadAllText(file);
                    UiSettings? loaded = JsonSerializer.Deserialize<UiSettings>(json);
                    if (loaded != null)
                    {
                        // Guard against a corrupt/zero size sneaking in from a hand-edited file.
                        if (string.IsNullOrWhiteSpace(loaded.ViewerFontFamily))
                            loaded.ViewerFontFamily = DefaultViewerFontFamily;
                        if (loaded.ViewerFontSize < 6 || loaded.ViewerFontSize > 48)
                            loaded.ViewerFontSize = DefaultViewerFontSize;
                        return loaded;
                    }
                }
            }
            catch (Exception)
            {
                // A corrupt/unreadable settings file must never break startup — fall back to defaults.
            }
            return new UiSettings();
        }

        /// <summary>
        /// Writes the current settings to disk (best-effort; IO failures are ignored).
        /// </summary>
        public void Save()
        {
            try
            {
                Write();
            }
            catch (Exception)
            {
                // Persisting a preference is best-effort; ignore IO/permission failures.
            }
        }

        /// <summary>
        /// Writes the current settings to disk, and throws when it cannot. The settings page uses this, because its
        /// Save has to say when it failed.
        /// </summary>
        public void Write()
        {
            string file = GetSettingsPath();
            string? dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(this,
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(file, json);
        }
    }
}
