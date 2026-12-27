//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.IO;
using System.Text;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// Makes a small Unix cpio archive for tests, as the files of an Amiga Unix install tape are.
    /// </summary>
    internal static class CpioSample
    {
        /// <summary>
        /// Makes an archive with one file, in the "new ASCII" form (cpio(5), "New ASCII Format").
        /// </summary>
        /// <param name="name">
        /// Name of the file.
        /// </param>
        /// <param name="text">
        /// What is in it.
        /// </param>
        /// <returns>
        /// The archive.
        /// </returns>
        public static byte[] Make(string name, string text)
        {
            MemoryStream archive = new MemoryStream();
            Add(archive, 1, 0x81A4, name, text); // an ordinary file, rw-r--r--
            Add(archive, 0, 0, "TRAILER!!!", string.Empty);
            archive.Write(new byte[(512 - (archive.Length % 512)) % 512]);
            return archive.ToArray();
        }

        // Mark, then 13 numbers of eight hexadecimal digits: inode, mode, user, group, links, time, size, four device numbers,
        // length of the name with its zero, checksum. The name and the contents are each filled up to four bytes.
        private static void Add(MemoryStream archive, int inode, int mode, string name, string text)
        {
            string header = $"070701{inode:X8}{mode:X8}{0:X8}{0:X8}{1:X8}{0x29000000:X8}{text.Length:X8}{0:X8}{0:X8}{0:X8}{0:X8}{name.Length + 1:X8}{0:X8}";
            archive.Write(Encoding.ASCII.GetBytes(header + name + "\0"));
            Fill(archive);
            archive.Write(Encoding.ASCII.GetBytes(text));
            Fill(archive);
        }

        private static void Fill(MemoryStream archive) => archive.Write(new byte[(4 - (archive.Length % 4)) % 4]);
    }
}
