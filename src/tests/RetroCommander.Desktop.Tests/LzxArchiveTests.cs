//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using Avalonia.Headless.NUnit;
using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// .lzx archives of the Amiga in the real window: opened like a disk and copied out of. They are only read.
    /// </summary>
    [TestFixture]
    public class LzxArchiveTests
    {
        [AvaloniaTest]
        public void AFolderIsEntered_AndAFileInItIsCopiedOut()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string folder = host.OpenBesideAFolder(NewArchive(host));
            host.Run("ui.pane.select", "Game", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Game.slave")), Is.True, "the folder in it is listed: " + host.Error);
            host.Run("ui.pane.select", "Game.slave", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "\u2713 Copied Game.slave"), Is.True, host.Status + " " + host.Error);
            Assert.That(File.ReadAllText(Path.Combine(folder, "Game.slave")), Is.EqualTo("the slave"));
        }

        [AvaloniaTest]
        public void NothingIsCopiedIn_AndTheArchiveStaysTheSame()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.CopyInIsRefused(NewArchive(host));
        }

        private static string NewArchive(MainWindowTestHost host)
        {
            string path = Path.Combine(host.Folder, "Game.lzx");
            using FileStream file = new FileStream(path, FileMode.Create);
            file.Write(new byte[] { (byte)'L', (byte)'Z', (byte)'X', 0, 12, 0, 10, 4, 0, 0 });
            Add(file, "Game/Game.slave", "the slave");
            Add(file, "Readme", "hello");
            return path;
        }

        // A file that is not packed: a header of 31 bytes, its name, its bytes. The places are those of unlzx.c, as RetroIO's
        // LzxArchive reads them. The checksum of the header is made while its own place is zero.
        private static void Add(Stream archive, string name, string text)
        {
            byte[] content = Encoding.ASCII.GetBytes(text);
            byte[] header = new byte[31 + name.Length];
            header[0] = 0x0F; // read, write, delete and execute are allowed
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(2), content.Length);
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(6), content.Length);
            header[10] = 10; // packed on an Amiga
            header[15] = 10; // the version needed to unpack it
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(18), (7u << 27) | (4u << 23) | (23u << 17) | (12u << 12)); // 7 May 1993, 12:00
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(22), Sum(content));
            header[30] = (byte)name.Length;
            Encoding.ASCII.GetBytes(name, header.AsSpan(31));
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(26), Sum(header));
            archive.Write(header);
            archive.Write(content);
        }

        // The ordinary CRC-32. A gzip file has it eight bytes before its end.
        private static uint Sum(byte[] data)
        {
            using MemoryStream packed = new MemoryStream();
            using (GZipStream gzip = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true))
            {
                gzip.Write(data);
            }

            return BinaryPrimitives.ReadUInt32LittleEndian(packed.ToArray().AsSpan((int)packed.Length - 8));
        }
    }
}
