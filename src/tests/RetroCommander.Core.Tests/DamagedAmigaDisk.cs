//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// An Amiga floppy with a whole folder Good (file ok) and a folder Bad (files one and two), where the block that describes
    /// two is not there any more.
    /// </summary>
    internal static class DamagedAmigaDisk
    {
        private const int BlockBytes = 512;
        private const int NameAt = 432; // where the block of a file has its name, the length first

        /// <summary>
        /// Makes the disk image.
        /// </summary>
        /// <param name="path">
        /// The file to make.
        /// </param>
        internal static void Create(string path)
        {
            MemoryStream stream = new MemoryStream();
            stream.Write(new AmigaFloppyDriverProvider().CreateBlank("amiga-880k", new Dictionary<string, string>()));
            using (AmigaFloppyDriver driver = new AmigaFloppyDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.CreateDirectory("/Good");
                driver.WriteFile("/Good/ok", new byte[10]);
                driver.CreateDirectory("/Bad");
                driver.WriteFile("/Bad/one", new byte[10]);
                driver.WriteFile("/Bad/two", new byte[10]);
            }

            byte[] disk = stream.ToArray();
            for (int at = 0; at < disk.Length; at += BlockBytes)
            {
                if (disk.AsSpan(at + NameAt, 4).SequenceEqual("\u0003two"u8))
                {
                    disk.AsSpan(at, BlockBytes).Clear();
                }
            }

            File.WriteAllBytes(path, disk);
        }
    }
}
