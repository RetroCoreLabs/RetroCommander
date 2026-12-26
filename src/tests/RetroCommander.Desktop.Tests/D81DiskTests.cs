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
using RetroIO.Storage.Local;
using RetroIO.Storage.Local.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// A Commodore 1581 disk (.d81) in the real window: copy, rename and delete reach the image, the
    /// free space is shown, and a 1581 partition (file type CBM) gives a message and never a wrong copy.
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
            string folder = Open(host, disk);
            File.WriteAllBytes(Path.Combine(folder, "DATA"), content);
            Run(host, "ui.pane.refresh", "right");
            Assert.That(MainWindowTestHost.PollUntil(() => Has(host, "right", "DATA")), Is.True, "the host file is listed");
            string blankSpace = host.Window.LeftPanelStatus.Text ?? string.Empty;
            Assert.That(blankSpace, Does.Contain("790 KB free of 790 KB"), "3160 blocks of 256 bytes on a blank disk");

            // Host folder to disk.
            Run(host, "ui.pane.activate", "right");
            Run(host, "ui.pane.select", "DATA", "right");
            Run(host, "ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => Has(host, "left", "DATA")), Is.True, "copied in: " + host.Status + " " + host.Error);
            Assert.That(host.Window.LeftPanelStatus.Text, Does.Not.Contain("790 KB free"), "the file takes space");

            // Rename on the disk.
            Run(host, "ui.pane.activate", "left");
            Run(host, "ui.pane.select", "DATA", "left");
            Run(host, "ui.file.rename");
            Assert.That(MainWindowTestHost.PollUntil(() => State(host).Contains("DialogInput")), Is.True, "asks for the new name");
            Run(host, "ui.dialog.set", "DialogInput", "MOVED");
            Run(host, "ui.dialog.answer", "Rename");
            Assert.That(MainWindowTestHost.PollUntil(() => Has(host, "left", "MOVED")), Is.True, "renamed: " + host.Status + " " + host.Error);

            // Disk to host folder: the same bytes come back.
            Run(host, "ui.pane.select", "MOVED", "left");
            Run(host, "ui.file.copy");
            string copied = Path.Combine(folder, "MOVED");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "✓ Copied MOVED" || host.Error.Length > 0), Is.True, host.Status);
            Assert.That(host.Error, Is.Empty);
            Assert.That(File.ReadAllBytes(copied), Is.EqualTo(content));

            // Delete on the disk gives the space back.
            Run(host, "ui.pane.select", "MOVED", "left");
            Run(host, "ui.file.delete");
            Assert.That(MainWindowTestHost.PollUntil(() => State(host).Contains("This cannot be undone.")), Is.True, "asks first");
            Run(host, "ui.dialog.answer", "Delete");
            Assert.That(MainWindowTestHost.PollUntil(() => !Has(host, "left", "MOVED")), Is.True, "deleted: " + host.Status + " " + host.Error);
            Assert.That(host.Window.LeftPanelStatus.Text, Is.EqualTo(blankSpace), "all blocks are free again");
            Assert.That(new FileInfo(disk).Length, Is.EqualTo(imageSize), "the image keeps its size");
        }

        [AvaloniaTest]
        public void OpeningAPartition_SaysWhyNot_AndThePaneStaysWhereItWas()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            AddFileAndPartition(disk);
            Open(host, disk);

            Run(host, "ui.pane.select", PartitionName, "left");
            Run(host, "ui.pane.enter", "left");

            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, "a message is shown; status: " + host.Status);
            Assert.That(host.Error, Does.Contain(PartitionName), "it names what could not be opened");
            Assert.That(host.Window.LeftPanelPath.Text, Is.EqualTo("/"));

            // A refresh asks the panel itself, so it shows a panel left inside the partition.
            Run(host, "ui.error.dismiss");
            Run(host, "ui.pane.refresh", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "Refreshed"), Is.True, host.Status);
            Assert.That(host.Error, Is.Empty, "the panel still lists the top folder");
            Assert.That(Has(host, "left", "HELLO"), Is.True);
        }

        [AvaloniaTest]
        public void CopyingOrDeletingAPartition_Fails_AndChangesNothing()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            AddFileAndPartition(disk);
            byte[] before = File.ReadAllBytes(disk);
            string folder = Open(host, disk);

            Run(host, "ui.pane.select", PartitionName, "left");
            Run(host, "ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, "copy: a message is shown; status: " + host.Status);
            Assert.That(Directory.GetFileSystemEntries(folder), Is.Empty, "nothing is left in the folder");

            Run(host, "ui.error.dismiss");
            Run(host, "ui.pane.select", PartitionName, "left");
            Run(host, "ui.file.delete");
            Assert.That(MainWindowTestHost.PollUntil(() => State(host).Contains("This cannot be undone.")), Is.True, "asks first");
            Run(host, "ui.dialog.answer", "Delete");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, "delete: a message is shown; status: " + host.Status);
            Assert.That(Has(host, "left", PartitionName), Is.True);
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
            int slot = ((39 * 40) + 3) * 256 + 32;
            Assert.That(image[slot + 2], Is.EqualTo(0), "the second directory slot is free");
            image[slot + 2] = 0x85;
            image[slot + 3] = 60;
            image[slot + 4] = 0;
            for (int i = 0; i < 16; i++)
            {
                image[slot + 5 + i] = i < PartitionName.Length ? (byte)PartitionName[i] : (byte)0xA0;
            }

            image[slot + 30] = 120;
            image[slot + 31] = 0;
            File.WriteAllBytes(disk, image);
        }

        // Shows the window with the disk on the left and an empty folder on the right.
        private static string Open(MainWindowTestHost host, string disk)
        {
            string folder = Path.Combine(host.Folder, "Out");
            Directory.CreateDirectory(folder);
            host.Window.StartupImagePath = disk;
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + DiskName + " on left panel");
            Run(host, "ui.pane.goto", folder, "right");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.RightPanelPath.Text == folder), Is.True);
            Run(host, "ui.pane.activate", "left");
            return folder;
        }

        private static bool Has(MainWindowTestHost host, string side, string name)
        {
            System.Collections.IEnumerable? rows = (side == "left" ? host.Window.LeftPanel : host.Window.RightPanel).ItemsSource;
            if (rows == null)
            {
                return false;
            }

            foreach (object row in rows)
            {
                if (row is FileEntryViewModel { Entry: IFileSystemEntry entry } && entry.Name == name)
                {
                    return true;
                }
            }

            return false;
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

        private static void Run(MainWindowTestHost host, string command, params string[] values) => host.Window.Commands[command].Invoke(values);

        private static string State(MainWindowTestHost host) => host.Window.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty;
    }
}
