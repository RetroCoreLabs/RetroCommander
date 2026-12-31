//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroCommander.Core.Abstractions;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Providers;

/// <summary>
/// The one rule for a backslash in a path of a panel.
/// </summary>
/// <remarks>
/// On an Amiga, Unix or CP/M disk a backslash is an ordinary letter of a name, which RetroIO's
/// driver says itself (<see cref="FileSystemCapabilities.BackslashInNames"/>). Everywhere else it is
/// another way to write <c>/</c>.
/// </remarks>
public static class PanelPaths
{
    /// <summary>
    /// Writes the folder signs of a path as <c>/</c>.
    /// </summary>
    /// <param name="panel">
    /// The panel the path belongs to.
    /// </param>
    /// <param name="path">
    /// The path.
    /// </param>
    /// <returns>
    /// The path, with its backslashes kept when they are letters on the panel's disk.
    /// </returns>
    public static string ForwardSlashes(IFileSystemPanel panel, string path)
    {
        // The driver is asked only when it matters: it makes its whole answer anew each time.
        return path.Contains('\\') && !BackslashIsLetter(panel) ? path.Replace('\\', '/') : path;
    }

    private static bool BackslashIsLetter(IFileSystemPanel panel)
    {
        return panel is DriverAdapterFileSystemPanel { Driver: IExtendedAttributeSupport disk } && disk.GetCapabilities().BackslashInNames;
    }
}
