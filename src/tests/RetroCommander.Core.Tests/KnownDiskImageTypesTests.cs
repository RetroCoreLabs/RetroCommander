//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.IO;
using System.Text;
using NUnit.Framework;
using RetroCommander.Core.Services;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// Tests for <see cref="KnownDiskImageTypes"/>, the one extension list the app builds from the
    /// registered drivers.
    /// </summary>
    [TestFixture]
    public class KnownDiskImageTypesTests
    {
        [Test]
        public void Extensions_ComeFromEveryRegisteredDriver()
        {
            // The drivers registered by DriverFactoryBuilder.CreateWithAllDrivers, sorted, each once.
            string[] expected =
            {
                ".adf", ".bsd", ".cpio", ".crt", ".d64", ".d71", ".d81", ".dhd", ".dmk", ".dms", ".dsk", ".ffs", ".flp", ".g64", ".hdd", ".hdf", ".ima",
                ".imd", ".img", ".jvc", ".lha", ".lzh", ".lzx", ".msa", ".nd", ".ndf", ".ndfs", ".nord", ".p00", ".prg", ".st", ".stx", ".t64", ".tap", ".tape",
                ".ufs", ".vdk", ".vfd", ".vhd", ".zip"
            };
            Assert.That(KnownDiskImageTypes.Extensions, Is.EqualTo(expected));
        }

        [TestCase("GAME.D64", true)]
        [TestCase(@"C:\disks\sintran.img", true)]
        [TestCase("demo.d81", true)]
        [TestCase("system.ndfs", true)]
        [TestCase("readme.txt", false)]
        [TestCase("noextension", false)]
        public void IsKnown_UsesTheDriverList(string fileName, bool expected)
        {
            Assert.That(KnownDiskImageTypes.IsKnown(fileName), Is.EqualTo(expected));
        }

        [Test]
        public void IsImageFile_LooksInsideAFileWithoutAKnownExtension()
        {
            string folder = Directory.CreateTempSubdirectory("rc-known-").FullName;
            try
            {
                string Write(string name, byte[] content)
                {
                    string path = Path.Combine(folder, name);
                    File.WriteAllBytes(path, content);
                    return path;
                }

                Assert.That(KnownDiskImageTypes.IsImageFile(Write("03", CpioSample.Make("List", "hello"))), Is.True);
                Assert.That(KnownDiskImageTypes.IsImageFile(Write("README", Encoding.ASCII.GetBytes("Just some text.\n"))), Is.False);
                Assert.That(KnownDiskImageTypes.IsImageFile(Write("empty", System.Array.Empty<byte>())), Is.False);
                Assert.That(KnownDiskImageTypes.IsImageFile(Write("any.d64", new byte[10])), Is.True, "the extension is enough");
                Assert.That(KnownDiskImageTypes.IsImageFile(Path.Combine(folder, "missing.d64")), Is.False);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void Describe_SharedExtension_NamesEveryFormat()
        {
            string text = KnownDiskImageTypes.Describe(".img");

            // .img is listed by the PC floppy, V7/BSD, FFS and CP/M drivers. The CP/M description
            // has "; " inside its own brackets, so check each format by name rather than count parts.
            Assert.That(text, Does.Contain("PC floppy"), text);
            Assert.That(text, Does.Contain("UNIX V7"), text);
            Assert.That(text, Does.Contain("Fast File System"), text);
            Assert.That(text, Does.Contain("CP/M"), text);
        }

        [Test]
        public void GetFilePickerPatterns_OnePatternPerExtension()
        {
            string[] patterns = KnownDiskImageTypes.GetFilePickerPatterns();

            Assert.That(patterns.Length, Is.EqualTo(KnownDiskImageTypes.Extensions.Count));
            Assert.That(patterns, Does.Contain("*.d64"));
        }
    }
}
