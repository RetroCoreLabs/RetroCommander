//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// Floppies of the Atari ST (.st and .msa) and of the PC in the real window. All of them hold a FAT file system.
    /// </summary>
    [TestFixture]
    public class FatFloppyTests
    {
        private static readonly Dictionary<string, string> NoOptions = new Dictionary<string, string>();

        [AvaloniaTest]
        public void AFile_IsCopiedIn_Renamed_AndCopiedOut_InAFolder(
            [Values("atari-360k", "atari-800k", "atari-msa-720k", "pc-720k")] string layout)
        {
            byte[] content = new byte[70000];
            new Random(3).NextBytes(content);
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host, layout);
            string folder = host.OpenBesideAFolder(disk);
            host.CopyRenameAndCopyBackInAFolder("LETTERS", folder, content);

            // The driver keeps an .msa file unpacked while it is open; the change must be in the file itself, as another program sees it.
            // Windows lets a second program read a file that is open for writing only when it allows that writing (FileShare.ReadWrite).
            using FileStream saved = new FileStream(disk, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using IFileSystemDriver driver = Choice(layout).Provider.Mount(saved, readOnly: true, layout);
            Assert.That(driver.ReadFile("/LETTERS/MOVED"), Is.EqualTo(content));
        }

        [AvaloniaTest]
        public void APcDisk_WithoutSectorsAndHeads_StillOpens_AndShowsTheDateOfAFile()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host, "pc-1440k");

            // PC disks made before RetroIO 635a634f have no sectors per track and no heads (bytes 24 to 27), and the media byte of a
            // hard disk, in the boot sector and in both tables.
            byte[] image = File.ReadAllBytes(disk);
            int tableBytes = (image[22] | (image[23] << 8)) * 512;
            image.AsSpan(24, 4).Clear();
            image[21] = 0xF8;
            image[512] = 0xF8;
            image[512 + tableBytes] = 0xF8;
            File.WriteAllBytes(disk, image);

            host.OpenBesideAFolder(disk);
            IFileSystemEntry? entry = null;
            foreach (object row in host.Window.LeftPanel.ItemsSource!)
            {
                if (row is FileEntryViewModel { Entry: IFileSystemEntry found } && found.Name == "HELLO.TXT")
                {
                    entry = found;
                }
            }

            Assert.That(entry, Is.Not.Null, "the file is listed");
            Assert.That(entry!.ModifiedDate, Is.EqualTo(DateTime.Now).Within(TimeSpan.FromMinutes(5)));
        }

        // Makes a disk with the folder LETTERS and the file HELLO.TXT.
        private static string NewDisk(MainWindowTestHost host, string layout)
        {
            BlankImageChoice choice = Choice(layout);
            string path = Path.Combine(host.Folder, "Work" + choice.Layout.Extension);
            BlankImageCatalogue.Create(choice, NoOptions, path);
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
            using IFileSystemDriver driver = choice.Provider.Mount(stream, readOnly: false, layout);
            driver.CreateDirectory("/LETTERS");
            driver.WriteFile("/HELLO.TXT", new byte[] { 72, 105 });
            return path;
        }

        private static BlankImageChoice Choice(string layout)
        {
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Layout.Id == layout)
                {
                    return all[i];
                }
            }

            throw new AssertionException("no new disk " + layout);
        }
    }
}
