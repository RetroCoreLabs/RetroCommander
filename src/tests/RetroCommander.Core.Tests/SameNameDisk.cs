//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.IO;
using System.Text;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// Makes a Commodore disk with two files that have the same name, as real disks have them: the separator lines of Maverick
    /// 5.02, and the two names in graphics characters of The Hulk, which both read as question marks.
    /// </summary>
    internal static class SameNameDisk
    {
        /// <summary>
        /// The name of both files.
        /// </summary>
        public const string Name = "NOTE";

        /// <summary>
        /// Makes the disk. The files hold the texts "first" and "second", in that order.
        /// </summary>
        /// <param name="path">
        /// The new image, a .d64 file.
        /// </param>
        public static void Create(string path)
        {
            CbmImageFactory.CreateBlankFile(CbmDiskType.D64, path, "TEST", "01");
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
            using CommodoreDiskDriver driver = new CommodoreDiskDriver();
            driver.Mount(stream, readOnly: false);
            driver.WriteFile("NOTE", Encoding.ASCII.GetBytes("first"));
            driver.WriteFile("NOT2", Encoding.ASCII.GetBytes("second"));
            IRawDirectoryNames names = driver;
            RawDirectoryEntry[] entries = names.ReadRawDirectory();
            names.WriteRawName(entries[1].Index, entries[0].Name);
        }

        /// <summary>
        /// Reads what the files with the name hold, in the order of the disk.
        /// </summary>
        /// <param name="path">
        /// The image. It may be open in the program under test.
        /// </param>
        /// <returns>
        /// The texts.
        /// </returns>
        public static string[] Read(string path)
        {
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using CommodoreDiskDriver driver = new CommodoreDiskDriver();
            driver.Mount(stream, readOnly: true);
            DirectoryEntry[] entries = driver.ListDirectory("/");
            string[] texts = new string[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                texts[i] = Encoding.ASCII.GetString(driver.ReadFile(entries[i].Metadata.Path));
            }

            return texts;
        }
    }
}
