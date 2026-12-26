//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// File, New Image, below the window: every blank disk the drivers describe can be created
    /// through <see cref="BlankImageCatalogue"/> and opened again as the layout that was picked.
    /// </summary>
    [TestFixture]
    public class BlankImageCatalogueTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc_blank_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        // Ronny, 26 December 2026: the ready-made Amiga 500 floppy is the first Amiga disk. It has the
        // size of the plain 880 KB one, so this also holds the order of disks of one size.
        [Test]
        public void TheReadyMadeAmiga500Floppy_IsTheFirstAmigaDisk()
        {
            BlankImageChoice first = Array.Find(BlankImageCatalogue.List(), static c => c.Layout.Machine == "Commodore Amiga")!;
            Assert.That(first.Layout.Id, Is.EqualTo("amiga-a500-boot"));
        }

        [Test]
        public void List_HasTheFormatsRetroIOCreates()
        {
            BlankImageChoice[] choices = BlankImageCatalogue.List();
            Assert.That(Ids(choices), Does.Contain("cbm-d64"));
            Assert.That(Ids(choices), Does.Contain("pc-1440k"));
            Assert.That(Ids(choices), Does.Contain("ndfs-smd-75m"));
            Assert.That(Ids(choices), Does.Contain("tiki100-400k"));
            Assert.That(Ids(choices), Does.Contain("tiki100-hd"));
            Assert.That(Ids(choices), Does.Contain("kaypro4"));
            Assert.That(Ids(choices), Does.Contain("dragon-dsk-40ss"));
        }

        [Test]
        public void TheBiggestBlankDisk_IsWrittenWithoutHoldingItInMemory()
        {
            // The disk is written straight to the file (RetroIO's stream form of CreateBlank). Before,
            // the whole disk was made as one array of its full size, up to 601 MB, and a full test run
            // ran out of memory there (BUGS.md B4). Measured: the memory this thread allocates while the
            // biggest disk the drivers offer is written must be well under the size of that disk.
            BlankImageChoice[] all = BlankImageCatalogue.List();
            BlankImageChoice biggest = all[0];
            for (int i = 1; i < all.Length; i++)
            {
                if (all[i].Layout.SizeBytes > biggest.Layout.SizeBytes)
                {
                    biggest = all[i];
                }
            }

            string path = Path.Combine(_dir, "big" + biggest.Layout.Extension);
            long before = GC.GetAllocatedBytesForCurrentThread();
            BlankImageCatalogue.Create(biggest, new Dictionary<string, string>(), path);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            long written = new FileInfo(path).Length;
            Assert.That(written, Is.GreaterThan(100L * 1024 * 1024), biggest.Layout.Id + " is not a big disk; nothing is measured");
            Assert.That(allocated, Is.LessThan(written / 4), biggest.Layout.Id + ": " + allocated + " bytes allocated to write " + written);
        }

        [Test]
        public void AFailedWrite_LeavesNoFile()
        {
            // An option value the layout refuses stops the write; the file this code made is removed.
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                IReadOnlyList<OptionDescription> options = all[i].Layout.Options;
                for (int k = 0; k < options.Count; k++)
                {
                    if (options[k].Kind != OptionKind.Text || options[k].MaxLength <= 0)
                    {
                        continue;
                    }

                    string path = Path.Combine(_dir, "bad" + all[i].Layout.Extension);
                    Dictionary<string, string> tooLong = new Dictionary<string, string> { [options[k].Id] = new string('A', options[k].MaxLength + 1) };
                    Assert.Throws<ArgumentException>(() => BlankImageCatalogue.Create(all[i], tooLong, path));
                    Assert.That(File.Exists(path), Is.False, "the half-made file was left behind");
                    return;
                }
            }

            Assert.Inconclusive("no blank disk has a text option with a length limit");
        }

        [Test]
        public void Machines_AreEachListedOnce()
        {
            string[] machines = BlankImageCatalogue.Machines(BlankImageCatalogue.List());
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < machines.Length; i++)
            {
                Assert.That(seen.Add(machines[i]), Is.True, "listed twice: " + machines[i]);
            }
            Assert.That(machines.Length, Is.GreaterThan(3));
        }

        [Test]
        public void EveryLayout_CreatesAFileOfItsSize_ThatOpensAsThatLayout()
        {
            BlankImageChoice[] choices = BlankImageCatalogue.List();
            Dictionary<string, string> noOptions = new Dictionary<string, string>();
            for (int i = 0; i < choices.Length; i++)
            {
                BlankImageLayout layout = choices[i].Layout;
                string path = Path.Combine(_dir, layout.Id + layout.Extension);
                BlankImageCatalogue.Create(choices[i], noOptions, path);
                Assert.That(new FileInfo(path).Length, Is.EqualTo(layout.SizeBytes), layout.Id);

                // Deleted when closed: all blank disks together are several GB, too much to keep at once.
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read, 4096, FileOptions.DeleteOnClose);
                IFileSystemDriver driver = choices[i].Provider.Mount(stream, readOnly: false, layout.Id);
                try
                {
                    // Every new disk is empty, except NDFS: a SINTRAN disk is always made with the
                    // SYSTEM user, and the NDFS driver lists users at the top level. A disk with a
                    // partition table has its partition there, and that one is empty.
                    var root = driver.ListDirectory("/");
                    if (root.Length == 1 && choices[i].FileSystemType == "Amiga-HD")
                    {
                        Assert.That(root[0].Name, Is.EqualTo("DH0"), layout.Id);
                        root = driver.ListDirectory("/DH0");
                    }

                    if (choices[i].FileSystemType == "NDFS")
                    {
                        Assert.That(root.Length, Is.EqualTo(1), layout.Id);
                        Assert.That(root[0].Name, Is.EqualTo("SYSTEM"), layout.Id);
                    }
                    else
                    {
                        Assert.That(root.Length, Is.EqualTo(0), layout.Id + " starts empty");
                    }
                }
                finally
                {
                    driver.Dispose();
                }
            }
        }

        [Test]
        public void Create_RefusesToOverwriteAnExistingFile()
        {
            BlankImageChoice d64 = Find(BlankImageCatalogue.List(), "cbm-d64");
            string path = Path.Combine(_dir, "taken.d64");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            Assert.Throws<IOException>(() => BlankImageCatalogue.Create(d64, new Dictionary<string, string>(), path));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(new byte[] { 1, 2, 3 }), "the old file is untouched");
        }

        private static BlankImageChoice Find(BlankImageChoice[] choices, string id)
        {
            for (int i = 0; i < choices.Length; i++)
            {
                if (choices[i].Layout.Id == id)
                {
                    return choices[i];
                }
            }
            throw new AssertionException("no layout " + id);
        }

        private static List<string> Ids(BlankImageChoice[] choices)
        {
            List<string> ids = new List<string>(choices.Length);
            for (int i = 0; i < choices.Length; i++)
            {
                ids.Add(choices[i].Layout.Id);
            }
            return ids;
        }
    }
}
