//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;

namespace RetroCommander.Core.Services;

/// <summary>
/// Makes the <c>file:///</c> address of a file or folder on this computer.
/// </summary>
/// <remarks>
/// A Windows path starts with a drive letter and a Linux or macOS path with a slash. Putting <c>file:///</c> in front of both
/// gave the second one four slashes, and RetroIO's PathCleaner then read a path starting with two.
/// </remarks>
public static class FileUrn
{
    /// <summary>
    /// The start of every address made here.
    /// </summary>
    public const string Prefix = "file:///";

    /// <summary>
    /// Makes the address of a path.
    /// </summary>
    /// <param name="path">
    /// Full path of a file or folder, with either kind of slash.
    /// </param>
    /// <returns>
    /// The address, from which PathCleaner gives the same path back.
    /// </returns>
    public static string FromPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string rest = path.Replace('\\', '/');

        // Two slashes start a Windows network path; both belong to it.
        bool rooted = rest.StartsWith('/') && !rest.StartsWith("//", StringComparison.Ordinal);
        return Prefix + (rooted ? rest.Substring(1) : rest);
    }

    /// <summary>
    /// Takes the extra slash out of an address saved by an earlier version, such as a favorite.
    /// </summary>
    /// <param name="urn">
    /// Any address or path.
    /// </param>
    /// <returns>
    /// The address as <see cref="FromPath"/> makes it; anything else is returned as it is.
    /// </returns>
    public static string Repair(string urn)
    {
        ArgumentNullException.ThrowIfNull(urn);
        bool extra = urn.StartsWith(Prefix + "/", StringComparison.OrdinalIgnoreCase)
            && !urn.StartsWith(Prefix + "//", StringComparison.OrdinalIgnoreCase);
        return extra ? urn.Remove(Prefix.Length, 1) : urn;
    }
}
