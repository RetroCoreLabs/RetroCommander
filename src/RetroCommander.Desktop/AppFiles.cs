//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using RetroCommander.Core.Configuration;
using RetroFrame.Avalonia.Storage;

namespace RetroCommander.Desktop
{
    /// <summary>
    /// Where RetroCommander keeps its files: the settings in %USERPROFILE%\RetroCore Labs\RetroCommander\Settings, data in AppData\Local\RetroCommander
    /// (UI style guide section 17). The folders come from RetroFrame, so every Retro app finds them the same way.
    /// </summary>
    /// <remarks>
    /// On first use the settings files of older versions are copied once from AppData\Roaming\RetroCommander, only when
    /// the new place does not have them yet. The old files are never deleted: they stay as a backup.
    /// </remarks>
    internal static class AppFiles
    {
        // The settings files older versions kept in AppData\Roaming\RetroCommander.
        private static readonly string[] s_oldSettings =
        {
            "ui-settings.json", "settings.json", "favorites.json", "connections.json", "shared-settings.json", "layouts.json",
        };

        private static AppFolders? s_folders;
        private static readonly List<CopyResult> s_copied = new List<CopyResult>();

        /// <summary>
        /// Gets or sets the folders. The first read makes them and copies the old settings over; the tests set folders
        /// of their own first, so they never touch the user's files.
        /// </summary>
        internal static AppFolders Folders
        {
            get
            {
                if (s_folders == null)
                    Prepare(AppFolders.For("RetroCommander"));

                return s_folders!;
            }

            set
            {
                s_folders = value;
                // Read each time, so a home folder moved on the Storage page is used at once.
                RetroCommanderSettings.FolderFrom(() => value.Settings);
            }
        }

        /// <summary>
        /// Makes the folders, uses them, and copies the old settings files over once, noting each one copied or kept in
        /// the old place for <see cref="TakeCopied"/>.
        /// </summary>
        /// <remarks>
        /// When the new place has no room for a file, RetroFrame copies nothing and that file is read and written in the
        /// old place from then on, until a later start finds the room.
        /// </remarks>
        /// <param name="folders">
        /// The folders; the tests pass folders of their own.
        /// </param>
        /// <returns>
        /// The same folders.
        /// </returns>
        internal static AppFolders Prepare(AppFolders folders)
        {
            // A moved home folder that is not there (a drive unplugged): nothing is made and nothing copied. The
            // settings folder stays unset, so any read or write of a settings file fails loudly instead of making a
            // new, empty home somewhere; the app asks the user where the home folder is (HomeMissing).
            if (!folders.Create())
            {
                s_folders = folders;
                RetroCommanderSettings.Folder = null;
                return folders;
            }

            Folders = folders;
            for (int i = 0; i < s_oldSettings.Length; i++)
            {
                CopyResult result = folders.CopyOld(s_oldSettings[i], folders.Settings);
                if (result.Outcome == CopyOutcome.NotEnoughSpace)
                    RetroCommanderSettings.KeepInOldPlace(result.Name, result.UsePath);
                if (result.Outcome == CopyOutcome.Copied || result.Outcome == CopyOutcome.NotEnoughSpace)
                    s_copied.Add(result);
            }

            return folders;
        }

        /// <summary>
        /// Gets the folders in use without making them; null before the first use.
        /// </summary>
        internal static AppFolders? InUse => s_folders;

        /// <summary>
        /// Gets whether the home folder was moved to a place that is not there now, so no settings can be read yet.
        /// </summary>
        internal static bool HomeMissing => Folders.State == HomeState.Missing;

        /// <summary>
        /// Puts back folders a test had before it called <see cref="Prepare"/>; null forgets them.
        /// </summary>
        /// <param name="folders">
        /// The folders from <see cref="InUse"/>.
        /// </param>
        internal static void PutBack(AppFolders? folders)
        {
            if (folders != null)
            {
                Folders = folders;
                return;
            }

            s_folders = null;
            RetroCommanderSettings.Folder = null;
        }

        /// <summary>
        /// Takes the copied files, so they are reported once.
        /// </summary>
        /// <returns>
        /// The files copied at this start, or an empty list once taken.
        /// </returns>
        internal static CopyResult[] TakeCopied()
        {
            CopyResult[] copied = s_copied.ToArray();
            s_copied.Clear();
            return copied;
        }
    }
}
