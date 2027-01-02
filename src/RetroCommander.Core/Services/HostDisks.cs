//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

namespace RetroCommander.Core.Services;

/// <summary>
/// Picks the disks worth showing among everything the system has mounted.
/// </summary>
/// <remarks>
/// On Windows every fixed drive is a disk. On Linux .NET calls the system's own file systems and every installed Snap
/// program a fixed drive too, so a list of them all is long and holds nothing a user would open.
/// </remarks>
public static class HostDisks
{
    // Folders of the system itself, by the Filesystem Hierarchy Standard; /snap is where snapd mounts programs.
    private static readonly string[] s_systemFolders = { "/boot", "/dev", "/proc", "/run", "/snap", "/sys", "/var/lib/snapd" };

    // Where a desktop puts the disks the user plugs in, inside a folder of the system.
    private const string UserDisksInRun = "/run/media";

    /// <summary>
    /// Gets the root paths of the fixed disks of this computer, sorted.
    /// </summary>
    /// <returns>
    /// The root paths, such as <c>C:\</c> on Windows, or <c>/</c> and <c>/mnt/data</c> on Linux.
    /// </returns>
    public static List<string> Find()
    {
        List<string> found = new List<string>();
        DriveInfo[] drives = DriveInfo.GetDrives();
        for (int i = 0; i < drives.Length; i++)
        {
            string path = drives[i].Name;
            if (!IsForTheUser(path) || found.Contains(path))
                continue;

            try
            {
                if (drives[i].IsReady && drives[i].DriveType == DriveType.Fixed)
                    found.Add(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // One disk that cannot be asked does not take the others out of the list.
            }
        }

        found.Sort(StringComparer.Ordinal);
        return found;
    }

    /// <summary>
    /// Tells whether a mounted file system is a disk of the user and not a part of the system.
    /// </summary>
    /// <param name="path">
    /// The folder it is mounted on.
    /// </param>
    /// <returns>
    /// False for the system's own folders on Linux; true for all others, and always true for a Windows drive.
    /// </returns>
    public static bool IsForTheUser(string path)
    {
        if (IsIn(path, UserDisksInRun))
            return true;

        for (int i = 0; i < s_systemFolders.Length; i++)
        {
            if (IsIn(path, s_systemFolders[i]))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Gets the short name to show for a disk.
    /// </summary>
    /// <param name="path">
    /// Its root path.
    /// </param>
    /// <returns>
    /// <c>C:</c> for a Windows drive, <c>/</c> for the root of Linux, else the last part of the path.
    /// </returns>
    public static string NameOf(string path)
    {
        string trimmed = path.TrimEnd('/', '\\');
        if (trimmed.Length == 0)
            return path;
        return trimmed.Substring(trimmed.LastIndexOfAny(new[] { '/', '\\' }) + 1);
    }

    private static bool IsIn(string path, string folder) =>
        path.StartsWith(folder, StringComparison.Ordinal) && (path.Length == folder.Length || path[folder.Length] == '/');
}
