//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Globalization;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Services;

/// <summary>
/// The free space of what a panel shows, as RetroIO reports it, in words for the status line.
/// </summary>
/// <remarks>
/// The numbers come from RetroIO's description of the open source
/// (<see cref="FileSourceDescription.FreeBytes"/> and <see cref="FileSourceDescription.TotalBytes"/>),
/// so every format and server RetroIO can count is shown the same way, and nothing here knows a
/// format. A source that cannot count gives no text.
/// </remarks>
public static class PanelSpace
{
    /// <summary>
    /// Gets the free and total space of a panel's source, such as "120 KB free of 170 KB".
    /// </summary>
    /// <param name="panel">
    /// The panel.
    /// </param>
    /// <returns>
    /// The text, or null when the panel is not a RetroIO source or the source cannot tell.
    /// </returns>
    public static string? Describe(IFileSystemPanel? panel)
    {
        IFileSource? source = panel switch
        {
            FileSourcePanel f => f.Source,
            DriverAdapterFileSystemPanel d => d.FileSource,
            _ => null,
        };
        if (source == null)
            return null;

        FileSourceDescription description = source.Describe();
        return Describe(description.FreeBytes, description.TotalBytes);
    }

    /// <summary>
    /// Puts free and total space in words.
    /// </summary>
    /// <param name="freeBytes">
    /// The free space, or null when not known.
    /// </param>
    /// <param name="totalBytes">
    /// The total space, or null when not known.
    /// </param>
    /// <returns>
    /// "x free of y", "x free", or null when the free space is not known.
    /// </returns>
    public static string? Describe(long? freeBytes, long? totalBytes)
    {
        if (freeBytes == null)
            return null;

        string free = Size(freeBytes.Value) + " free";
        return totalBytes == null ? free : free + " of " + Size(totalBytes.Value);
    }

    /// <summary>
    /// Puts a byte count in words, in bytes, KB, MB or GB (1024 to the next).
    /// </summary>
    /// <param name="bytes">
    /// The count.
    /// </param>
    /// <returns>
    /// The text, such as "1.5 MB".
    /// </returns>
    public static string Size(long bytes)
    {
        if (bytes < 1024)
            return bytes.ToString(CultureInfo.InvariantCulture) + " bytes";

        double value = bytes / 1024.0;
        string unit = "KB";
        if (value >= 1024)
        {
            value /= 1024;
            unit = "MB";
        }

        if (value >= 1024)
        {
            value /= 1024;
            unit = "GB";
        }

        string format = value >= 100 ? "0" : "0.#";
        return value.ToString(format, CultureInfo.InvariantCulture) + " " + unit;
    }
}
