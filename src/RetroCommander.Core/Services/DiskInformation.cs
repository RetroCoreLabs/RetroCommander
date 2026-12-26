//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Globalization;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Services;

/// <summary>
/// The facts about a disk that the Disk Info window and the command line's info both show.
/// </summary>
public static class DiskInformation
{
    /// <summary>
    /// The label of the free space line.
    /// </summary>
    public const string FreeSpaceLabel = "Free space";

    /// <summary>
    /// Builds RetroIO's description of a disk and adds the free space RetroIO counts for it.
    /// </summary>
    /// <remarks>
    /// RetroIO's own description (<see cref="VolumeInfoBuilder"/>) leaves the free space out for most
    /// disks. A driver that already describes it keeps its own line, and a driver that cannot count
    /// it (no <see cref="ISpaceReport"/>) gets none.
    /// </remarks>
    /// <param name="driver">
    /// The driver of the open disk.
    /// </param>
    /// <param name="imagePath">
    /// Path of the image file, or an empty string when not known.
    /// </param>
    /// <param name="isReadOnly">
    /// True when the disk was opened read-only.
    /// </param>
    /// <returns>
    /// The description.
    /// </returns>
    public static VolumeInfo Build(IFileSystemDriver driver, string imagePath, bool isReadOnly)
    {
        VolumeInfo info = VolumeInfoBuilder.Build(driver, imagePath, isReadOnly);
        if (!HasField(info, FreeSpaceLabel) && driver is ISpaceReport space && space.TryGetSpace(out long free, out long total))
        {
            VolumeInfoSection section = info.AddSection("Space");
            int blockSize = driver.HasBlockAccess ? driver.GetBlockDeviceInfo()?.BlockSize ?? 0 : 0;
            section.Add(FreeSpaceLabel, Bytes(free), Blocks(free, blockSize));
            section.Add("Space for files", Bytes(total), Blocks(total, blockSize));
        }

        return info;
    }

    private static bool HasField(VolumeInfo info, string label)
    {
        for (int s = 0; s < info.Sections.Count; s++)
        {
            for (int f = 0; f < info.Sections[s].Fields.Count; f++)
            {
                if (string.Equals(info.Sections[s].Fields[f].Label, label, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string Bytes(long count) => count.ToString("N0", CultureInfo.InvariantCulture) + " bytes";

    // The count in the disk's own sectors, the way a Commodore directory ends with "BLOCKS FREE".
    private static string Blocks(long bytes, int blockSize)
    {
        if (blockSize <= 0 || bytes % blockSize != 0)
        {
            return string.Empty;
        }

        return (bytes / blockSize).ToString("N0", CultureInfo.InvariantCulture)
            + " blocks of " + blockSize.ToString("N0", CultureInfo.InvariantCulture) + " bytes";
    }
}
