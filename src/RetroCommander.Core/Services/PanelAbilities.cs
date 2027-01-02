//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Services
{
    /// <summary>
    /// What can be done in the folder a pane shows, as the disk's driver or the server's source reports it.
    /// </summary>
    /// <remarks>
    /// The one place that is asked before a function is offered, so nothing here or in the window
    /// goes by the name of a file system.
    /// </remarks>
    public static class PanelAbilities
    {
        /// <summary>
        /// Gets what can be done in the folder a pane shows now.
        /// </summary>
        /// <remarks>
        /// One disk can differ from folder to folder: on a CMD hard disk only some partitions hold folders.
        /// </remarks>
        /// <param name="panel">
        /// The pane.
        /// </param>
        /// <returns>
        /// The abilities; a folder on this computer has them all.
        /// </returns>
        public static DriverCapabilities In(IFileSystemPanel panel)
        {
            DriverCapabilities abilities = panel switch
            {
                DriverAdapterFileSystemPanel disk => disk.Driver.CapabilitiesAt(disk.CurrentPath),
                FileSourcePanel source => source.Source.Describe().Abilities,
                _ => (DriverCapabilities)ulong.MaxValue,
            };
            return panel.IsReadOnly ? abilities & ~DriverCapabilities.AllChanges : abilities;
        }

        /// <summary>
        /// Says why something cannot be done in the folder a pane shows.
        /// </summary>
        /// <param name="panel">
        /// The pane.
        /// </param>
        /// <param name="needed">
        /// The abilities of which one is enough, for example deleting a file or deleting a folder.
        /// </param>
        /// <param name="what">
        /// What is wanted, for the message: "delete", "make a folder".
        /// </param>
        /// <returns>
        /// The reason, or <c>null</c> when it can be done.
        /// </returns>
        public static string? WhyNot(IFileSystemPanel panel, DriverCapabilities needed, string what)
        {
            if ((In(panel) & needed) != 0)
            {
                return null;
            }

            return panel.IsReadOnly
                ? "Cannot " + what + ": filesystem is read-only"
                : "Cannot " + what + " here: " + FileSystemName(panel) + " does not support it in this place";
        }

        /// <summary>
        /// Gets the name to show for the kind of file system a panel is on.
        /// </summary>
        /// <param name="panel">
        /// The panel.
        /// </param>
        /// <returns>
        /// The name of this computer's system for a folder on it, else the panel's own file system type.
        /// </returns>
        public static string FileSystemName(IFileSystemPanel panel)
        {
            return panel is NativeFileSystemPanel ? NativeFileSystemPanel.SystemName : panel.FileSystemType;
        }
    }
}
