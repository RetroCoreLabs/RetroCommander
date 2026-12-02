//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// An ND floppy writes only the directory entry at the end of page 0; the rest of the page keeps the
// formatter fill (0x40 or 0xF6 on every ND floppy image looked at, 2026-12-02). The disk information
// window called such a disk corrupted, said its size was unknown and gave the unreserved pages as
// free space. These tests build that page on a fresh floppy and read it the way the window does.

using System;
using System.IO;
using NUnit.Framework;
using RetroCommander.Core.Metadata;
using RetroCommander.Core.Services;
using RetroIO.Storage.Ndfs.Creation;

namespace RetroCommander.Core.Tests
{
    [TestFixture]
    [Category("NDFS")]
    public class NdfsFloppyInfoTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc_floppyinfo_" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, recursive: true);
        }

        [TestCase((byte)0x40)]
        [TestCase((byte)0xF6)]
        public void AFloppyWithFormatterFill_IsNotCalledCorrupt_AndItsSizeComesFromTheBitFile(byte fill)
        {
            string path = Path.Combine(_dir, "fill.img");
            NdfsImageCreator.CreateImageFromTemplate(path, NdfsImageTemplate.Floppy12MB, directoryName: "FLOPPY");
            FillPageZeroBeforeTheDirectoryEntry(path, fill);

            NdfsMetadata? m = new FileSystemMetadataService(DriverFactoryBuilder.CreateWithAllDrivers()).ReadNdfsMetadata(path);

            Assert.That(m, Is.Not.Null);
            Assert.That(m!.HasErrors, Is.False, m.ErrorMessage);
            Assert.That(m.ChecksumStatus, Does.Contain("Not used"));
            for (int i = 0; i < m.Warnings.Count; i++)
            {
                Assert.That(m.Warnings[i], Does.Not.Contain("checksum"), "an unwritten area is not damage");
                Assert.That(m.Warnings[i], Does.Not.Contain("Reserved fields"), "fill bytes are not reserved fields");
                Assert.That(m.Warnings[i], Does.Not.Contain("Extended Info"), "a floppy never has it");
                Assert.That(m.Warnings[i], Does.Not.Contain("not bootable"), "a data floppy is normal");
            }

            Assert.That(m.HasCapacity, Is.True, "the bit file gives the size");
            Assert.That(m.TotalCapacityPages, Is.EqualTo(m.BitmapTotalPages));
            Assert.That(m.FreeSpacePages, Is.EqualTo(m.BitmapFreePages), "free space is the bit file's, not the unreserved pages");
            Assert.That(m.UsedSpacePages, Is.EqualTo(m.BitmapUsedPages));
            Assert.That(m.FreeSpacePages, Is.GreaterThan(1u));
        }

        // Page 0 up to the 32-byte directory entry at 0x7E0, written with the formatter's byte.
        private static void FillPageZeroBeforeTheDirectoryEntry(string path, byte fill)
        {
            byte[] bytes = new byte[0x7E0];
            Array.Fill(bytes, fill);
            using FileStream f = new FileStream(path, FileMode.Open, FileAccess.Write);
            f.Write(bytes, 0, bytes.Length);
        }
    }
}
