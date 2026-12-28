//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroIO.Storage.Local.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// Floppies of the Atari ST with copy protection (.stx) in the real window. They are only read.
    /// </summary>
    [TestFixture]
    public class AtariStxTests
    {
        [AvaloniaTest]
        public void AFile_IsCopiedOut_AndAFileWithAProtectedSector_SaysWhyNot()
        {
            byte[] content = new byte[30000];
            new Random(5).NextBytes(content);
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string folder = host.OpenBesideAFolder(NewDisk(host, content));

            host.Run("ui.pane.select", "BAD.DAT", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, host.Status);
            Assert.That(host.Error, Does.Contain("1 failed: BAD.DAT").And.Contain("Sector 1 of track 1, side 0, has no data"));
            Assert.That(File.Exists(Path.Combine(folder, "BAD.DAT")), Is.False, "no half file is left");

            host.Run("ui.pane.select", "GOOD.DAT", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "\u2713 Copied GOOD.DAT"), Is.True, host.Status + " " + host.Error);
            Assert.That(File.ReadAllBytes(Path.Combine(folder, "GOOD.DAT")), Is.EqualTo(content));
        }

        [AvaloniaTest]
        public void NothingIsCopiedIn_AndTheImageStaysTheSame()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host, new byte[600]);
            byte[] before = File.ReadAllBytes(disk);
            string folder = host.OpenBesideAFolder(disk);
            File.WriteAllText(Path.Combine(folder, "NEW.TXT"), "new");
            host.Run("ui.pane.refresh", "right");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("right", "NEW.TXT")), Is.True);

            host.Run("ui.pane.activate", "right");
            host.Run("ui.pane.select", "NEW.TXT", "right");
            Assert.That(() => host.Run("ui.file.copy"), Throws.ArgumentException.With.Message.Contains("filesystem is read-only"));
            Assert.That(host.Has("left", "NEW.TXT"), Is.False);

            // The image is still open. Windows lets it be read then only when writing is allowed too (FileShare.ReadWrite).
            using FileStream image = new FileStream(disk, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            byte[] after = new byte[image.Length];
            image.ReadExactly(after);
            Assert.That(after, Is.EqualTo(before));
        }

        // Makes a 720 KB disk with BAD.DAT, whose first sector has no data, and GOOD.DAT, and packs it as .stx.
        // The numbers are from the Pasti File Documentation 0.5, as RetroIO's StxImage.cs describes them.
        private static string NewDisk(MainWindowTestHost host, byte[] good)
        {
            const int perTrack = 9;
            const int trackBytes = perTrack * 512;
            const int badRecord = 2; // the files start at sector 18: track 1, side 0, sector 1
            byte[] disk = new AtariFloppyDriverProvider().CreateBlank("atari-720k", new Dictionary<string, string>());
            using (PcFloppyDriver driver = new PcFloppyDriver())
            {
                driver.Mount(new MemoryStream(disk), readOnly: false);
                driver.WriteFile("/BAD.DAT", new byte[100]);
                driver.WriteFile("/GOOD.DAT", good);
            }

            string path = Path.Combine(host.Folder, "Game.stx");
            using FileStream file = new FileStream(path, FileMode.Create);
            int records = disk.Length / trackBytes;
            file.Write(Encoding.ASCII.GetBytes("RSY\0"));
            file.Write(new byte[] { 3, 0, 1, 0, 0, 0, (byte)records, 0, 1, 0, 0, 0 });
            for (int number = 0; number < records; number++)
            {
                // Only a track with a list of its sectors can say that one of them has no data.
                byte[] list = new byte[number == badRecord ? perTrack * 16 : 0];
                for (int sector = 0; sector < list.Length / 16; sector++)
                {
                    Span<byte> entry = list.AsSpan(sector * 16, 16);
                    BinaryPrimitives.WriteInt32LittleEndian(entry, sector * 512);
                    entry[8] = (byte)(number / 2);
                    entry[9] = (byte)(number % 2);
                    entry[10] = (byte)(sector + 1);
                    entry[11] = 2; // 512 bytes
                    entry[14] = (byte)(sector == 0 ? 0x10 : 0); // no data
                }

                byte[] header = new byte[16];
                BinaryPrimitives.WriteInt32LittleEndian(header, header.Length + list.Length + trackBytes);
                header[8] = perTrack;
                header[10] = (byte)(list.Length > 0 ? 1 : 0);
                header[14] = (byte)((number / 2) | ((number % 2) << 7));
                file.Write(header);
                file.Write(list);
                file.Write(disk.AsSpan(number * trackBytes, trackBytes));
            }

            return path;
        }
    }
}
