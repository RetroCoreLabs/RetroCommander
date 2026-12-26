//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroIO.Storage.Core;

namespace RetroCommander.Core.Services;

/// <summary>
/// Decides whether the user is asked which partition of a disk to open.
/// </summary>
public static class PartitionChoice
{
    /// <summary>
    /// Tells whether to ask for an image file, searching it for partitions only when that can matter.
    /// </summary>
    /// <remarks>
    /// Only a driver that can open one partition (<see cref="IPartitionProvider"/>) makes the search
    /// worth doing. The search also refuses an image that is not made of 512-byte sectors, as every
    /// 1541 disk with its 256-byte sectors: a D64 is 174848 bytes, 341 and a half such sectors.
    /// </remarks>
    /// <param name="fileSystemType">
    /// The name the window has for the recognised file system.
    /// </param>
    /// <param name="imagePath">
    /// Path of the image file.
    /// </param>
    /// <returns>
    /// True when the user is to pick a partition.
    /// </returns>
    public static bool IsNeededFor(string fileSystemType, string imagePath)
    {
        if (IsBerkeley(fileSystemType))
        {
            return true;
        }

        using IFileSystemDriver? driver = DriverFactoryBuilder.CreateWithAllDrivers().Create(fileSystemType);
        return driver is IPartitionProvider && IsNeeded(fileSystemType, PartitionDetector.DetectFromFile(imagePath));
    }

    /// <summary>
    /// Tells whether to ask, for a disk whose file system was recognised with confidence.
    /// </summary>
    /// <remarks>
    /// A partition table is reason to ask, whatever the file system is called, with one exception:
    /// RetroIO can take the boot sector of a PC floppy for a PC partition table (MBR), so a disk
    /// recognised as a whole is not asked about for that table.
    /// The two Berkeley file systems are asked about even without a table, because their label is not
    /// always found and the letter can then be picked by hand. Their names are compared whole: another
    /// system's name may start the same way (Amiga disks have a "Fast File System" too).
    /// </remarks>
    /// <param name="fileSystemType">
    /// The name the window has for the recognised file system.
    /// </param>
    /// <param name="found">
    /// What RetroIO's partition search found on the disk.
    /// </param>
    /// <returns>
    /// True when the user is to pick a partition.
    /// </returns>
    public static bool IsNeeded(string fileSystemType, PartitionDetectionResult found)
    {
        return IsBerkeley(fileSystemType) || (found.HasPartitions && found.TableType != PartitionTableType.Mbr);
    }

    // The window calls RetroIO's V7 driver "BSD".
    private static bool IsBerkeley(string fileSystemType) => fileSystemType == "FFS" || fileSystemType == "BSD";
}
