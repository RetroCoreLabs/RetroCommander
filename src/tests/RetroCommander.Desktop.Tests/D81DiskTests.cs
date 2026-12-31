//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// A Commodore 1581 disk (.d81) in the real window: copy, rename and delete reach the image, the
    /// free space is shown, a formatted 1581 partition is a folder, and any other gives no wrong copy.
    /// </summary>
    [TestFixture]
    public class D81DiskTests
    {
        private const string DiskName = "Disk 1581.d81";
        private const string PartitionName = "PART";

        // The error table some programs put after the sectors: one byte for each of the 3200 sectors.
        private const int ErrorTableSize = 3200;

        [AvaloniaTest]
        public void CopyIn_CopyOut_Rename_Delete_ReachTheImage([Values(false, true)] bool withErrorTable)
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            if (withErrorTable)
            {
                byte[] table = new byte[ErrorTableSize];
                Array.Fill(table, (byte)1);
                using FileStream end = new FileStream(disk, FileMode.Append, FileAccess.Write);
                end.Write(table);
            }

            long imageSize = new FileInfo(disk).Length;
            byte[] content = Pattern(30000);
            string folder = host.OpenBesideAFolder(disk);
            File.WriteAllBytes(Path.Combine(folder, "DATA"), content);
            host.Run("ui.pane.refresh", "right");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("right", "DATA")), Is.True, "the host file is listed");
            string blankSpace = host.Window.LeftPanelStatus.Text ?? string.Empty;
            Assert.That(blankSpace, Does.Contain("790 KB free of 790 KB"), "3160 blocks of 256 bytes on a blank disk");

            // Host folder to disk.
            host.Run("ui.pane.activate", "right");
            host.Run("ui.pane.select", "DATA", "right");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "DATA")), Is.True, "copied in: " + host.Status + " " + host.Error);
            Assert.That(host.Window.LeftPanelStatus.Text, Does.Not.Contain("790 KB free"), "the file takes space");

            // Rename on the disk.
            host.Run("ui.pane.activate", "left");
            host.Run("ui.pane.select", "DATA", "left");
            host.Run("ui.file.rename");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("DialogInput")), Is.True, "asks for the new name");
            host.Run("ui.dialog.set", "DialogInput", "MOVED");
            host.Run("ui.dialog.answer", "Rename");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "MOVED")), Is.True, "renamed: " + host.Status + " " + host.Error);

            // Disk to host folder: the same bytes come back.
            host.Run("ui.pane.select", "MOVED", "left");
            host.Run("ui.file.copy");
            string copied = Path.Combine(folder, "MOVED");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "✓ Copied MOVED" || host.Error.Length > 0), Is.True, host.Status);
            Assert.That(host.Error, Is.Empty);
            Assert.That(File.ReadAllBytes(copied), Is.EqualTo(content));

            // Delete on the disk gives the space back.
            host.Run("ui.pane.select", "MOVED", "left");
            host.Run("ui.file.delete");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("This cannot be undone.")), Is.True, "asks first");
            host.Run("ui.dialog.answer", "Delete");
            Assert.That(MainWindowTestHost.PollUntil(() => !host.Has("left", "MOVED")), Is.True, "deleted: " + host.Status + " " + host.Error);
            Assert.That(host.Window.LeftPanelStatus.Text, Is.EqualTo(blankSpace), "all blocks are free again");
            Assert.That(new FileInfo(disk).Length, Is.EqualTo(imageSize), "the image keeps its size");
        }

        // Its first sector holds no 1581 header, so it is not a folder; Enter does what it does on a file.
        [AvaloniaTest]
        public void EnterOnAPartitionThatIsNotFormatted_StaysInTheTopFolder()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            AddFileAndPartition(disk);
            host.OpenBesideAFolder(disk);

            host.Run("ui.pane.select", PartitionName, "left");
            host.Run("ui.pane.enter", "left");
            host.Run("ui.pane.refresh", "left");
            host.WaitForStatus("Refreshed");
            Assert.That(host.Window.LeftPanelPath.Text, Is.EqualTo("/"));
            Assert.That(host.Has("left", "HELLO"), Is.True);
        }

        [AvaloniaTest]
        public void AFormattedPartition_IsAFolder()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            AddFormattedPartition(disk, damaged: false);
            string folder = host.OpenBesideAFolder(disk);
            host.CopyRenameAndCopyBackInAFolder(PartitionName, folder, Pattern(3000));
        }

        [AvaloniaTest]
        public void OpeningADamagedPartition_SaysWhyNot_AndThePaneStaysWhereItWas()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            AddFormattedPartition(disk, damaged: true);
            host.OpenBesideAFolder(disk);

            host.Run("ui.pane.select", PartitionName, "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, "a message is shown; status: " + host.Status);
            Assert.That(host.Error, Does.Contain(PartitionName), "it names what could not be opened");
            Assert.That(host.Window.LeftPanelPath.Text, Is.EqualTo("/"));

            // A refresh asks the panel itself, so it shows a panel left inside the partition.
            host.Run("ui.error.dismiss");
            host.Run("ui.pane.refresh", "left");
            host.WaitForStatus("Refreshed");
            Assert.That(host.Has("left", PartitionName), Is.True, "the panel still lists the top folder");
        }

        [AvaloniaTest]
        public void CopyingOrDeletingAPartition_Fails_AndChangesNothing()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            AddFileAndPartition(disk);
            byte[] before = File.ReadAllBytes(disk);
            string folder = host.OpenBesideAFolder(disk);

            host.Run("ui.pane.select", PartitionName, "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, "copy: a message is shown; status: " + host.Status);
            Assert.That(Directory.GetFileSystemEntries(folder), Is.Empty, "nothing is left in the folder");

            host.Run("ui.error.dismiss");
            host.Run("ui.pane.select", PartitionName, "left");
            host.Run("ui.file.delete");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("This cannot be undone.")), Is.True, "asks first");
            host.Run("ui.dialog.answer", "Delete");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, "delete: a message is shown; status: " + host.Status);
            Assert.That(host.Has("left", PartitionName), Is.True);
            Assert.That(ReadShared(disk), Is.EqualTo(before), "the image is unchanged");
        }

        private static string NewDisk(MainWindowTestHost host)
        {
            string disk = Path.Combine(host.Folder, DiskName);
            CbmImageFactory.CreateBlankFile(CbmDiskType.D81, disk, "TEST", "01");
            return disk;
        }

        // Writes the file HELLO, then a partition entry in the next directory slot. RetroIO cannot
        // make a partition, so the entry is written by hand: type 85h (closed, CBM), first sector
        // 60/0, 120 sectors. The first directory sector of a 1581 disk is track 40 sector 3.
        private static void AddFileAndPartition(string disk)
        {
            using (FileStream stream = new FileStream(disk, FileMode.Open, FileAccess.ReadWrite))
            using (CommodoreDiskDriver driver = new CommodoreDiskDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.WriteFile("HELLO", Pattern(100));
            }

            byte[] image = File.ReadAllBytes(disk);
            int slot = Sector(40, 3) + 32;
            Assert.That(image[slot + 2], Is.EqualTo(0), "the second directory slot is free");
            image[slot + 2] = 0x85;
            image[slot + 3] = 60;
            image[slot + 4] = 0;
            PutName(image, slot + 5);

            image[slot + 30] = 120;
            image[slot + 31] = 0;
            File.WriteAllBytes(disk, image);
        }

        // A formatted partition of three tracks (120 sectors) from track 60, first in the directory.
        // The layout is the 1581's own: a header at sector 0, two block maps at 1 and 2 and the
        // directory from 3, as RetroIO's CbmPartitionTests make it.
        private static void AddFormattedPartition(string disk, bool damaged)
        {
            const int Start = 60;
            const int Tracks = 3;
            byte[] image = File.ReadAllBytes(disk);
            int entry = Sector(40, 3) + 2;
            image[entry] = 0x85;
            image[entry + 1] = Start;
            PutName(image, entry + 3);
            image[entry + 28] = Tracks * 40;

            int header = Sector(Start, 0);
            new byte[] { Start, 3, 0x44, 0 }.CopyTo(image, header);
            PutName(image, header + 4);
            new byte[] { 0xA0, 0xA0, (byte)'0', (byte)'1', 0xA0, (byte)'3', (byte)'D', 0xA0, 0xA0 }.CopyTo(image, header + 0x14);
            new byte[] { Start, 2, 0x44, 0xBB, (byte)'0', (byte)'1', 0xC0 }.CopyTo(image, Sector(Start, 1));
            new byte[] { 0, 0xFF, 0x44, 0xBB, (byte)'0', (byte)'1', 0xC0 }.CopyTo(image, Sector(Start, 2));
            image[Sector(Start, 3) + 1] = 0xFF;
            for (int t = Start; t < Start + Tracks; t++)
            {
                // Tracks 41 to 80 are in the second map, six bytes for each track.
                int place = 0x10 + ((t - 41) * 6);
                new byte[6].CopyTo(image, Sector(40, 2) + place);
                byte[] free = t == Start ? new byte[] { 36, 0xF0, 0xFF, 0xFF, 0xFF, 0xFF } : new byte[] { 40, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
                free.CopyTo(image, Sector(Start, 2) + place);
            }

            if (damaged)
            {
                // The directory goes on at a track the disk does not have.
                image[Sector(Start, 3)] = 200;
            }

            File.WriteAllBytes(disk, image);
        }

        private static int Sector(int track, int sector) => (((track - 1) * 40) + sector) * 256;

        private static void PutName(byte[] image, int at)
        {
            for (int i = 0; i < 16; i++)
            {
                image[at + i] = i < PartitionName.Length ? (byte)PartitionName[i] : (byte)0xA0;
            }
        }

        private static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++)
            {
                bytes[i] = (byte)((i * 7) + (i / 251));
            }

            return bytes;
        }

        // The window has the image open for writing, so it is read with sharing allowed.
        private static byte[] ReadShared(string path)
        {
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            byte[] bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
    }
}
