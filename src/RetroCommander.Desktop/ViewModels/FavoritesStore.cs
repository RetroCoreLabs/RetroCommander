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
using RetroCommander.Core.Configuration;

namespace RetroCommander.Desktop.ViewModels
{
    /// <summary>
    /// One persisted favorite. Stored as plain data (not the view-model) so the on-disk shape is
    /// stable and independent of UI types. <see cref="OriginType"/> is persisted as the enum name
    /// (e.g. "Mount", "UserFolder") so re-ordering the enum never corrupts existing favorites.
    /// </summary>
    public sealed class FavoriteRecord
    {
        /// <summary>
        /// Gets or sets the name shown for the favorite in the sidebar.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// The mount URN (for Mount favorites, re-mountable) or the folder path.
        /// </summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the filesystem type label of the favorite's target, such as <c>NDFS</c>
        /// or <c>D64</c>. It picks the sidebar icon for a mount favorite and may be empty.
        /// </summary>
        public string FilesystemType { get; set; } = string.Empty;

        /// <summary>
        /// Enum name of <see cref="SidebarItemType"/> the favorite points at.
        /// </summary>
        public string OriginType { get; set; } = nameof(SidebarItemType.UserFolder);
    }

    /// <summary>
    /// Persists the user's pinned favorites as a single JSON document at
    /// %USERPROFILE%\RetroCore Labs\RetroCommander\Settings\favorites.json. Mirrors the best-effort pattern used by UiSettings:
    /// IO failures never break the app, they just mean favorites are not saved/restored this run.
    /// </summary>
    public static class FavoritesStore
    {
        /// <summary>
        /// Test seam: when set, favorites are read/written under this directory instead of
        /// %USERPROFILE%\RetroCore Labs\RetroCommander\Settings. Lets unit tests use a temp directory without ever touching the
        /// real user's favorites file. Null in normal operation.
        /// </summary>
        internal static string? DirectoryOverride { get; set; }

        private static string GetPath()
        {
            if (!string.IsNullOrEmpty(DirectoryOverride))
                return Path.Combine(DirectoryOverride!, "favorites.json");

            // %USERPROFILE%\RetroCore Labs\RetroCommander\Settings, or the old place when the new one had no room for it.
            _ = AppFiles.Folders;
            return RetroCommanderSettings.FilePath("favorites.json");
        }

        /// <summary>
        /// Load the persisted favorites (empty list if none / unreadable).
        /// </summary>
        public static List<FavoriteRecord> Load()
        {
            try
            {
                string file = GetPath();
                if (File.Exists(file))
                {
                    string json = File.ReadAllText(file);
                    List<FavoriteRecord>? loaded = JsonSerializer.Deserialize<List<FavoriteRecord>>(json);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
            }
            catch (Exception)
            {
                // A corrupt/unreadable favorites file must never break startup.
            }
            return new List<FavoriteRecord>();
        }

        /// <summary>
        /// Persist the given favorites (best-effort; IO failures are ignored).
        /// </summary>
        public static void Save(IList<FavoriteRecord> favorites)
        {
            try
            {
                string file = GetPath();
                string? dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(favorites,
                    new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(file, json);
            }
            catch (Exception)
            {
                // Persisting favorites is best-effort; ignore IO/permission failures.
            }
        }
    }
}
