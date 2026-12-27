//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.IO;
using NUnit.Framework;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core.Utilities;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// An address has three slashes on every system, and gives back the path it was made from.
    /// </summary>
    [TestFixture]
    public class FileUrnTests
    {
        [TestCase("/disks/a.d64", "file:///disks/a.d64")]
        [TestCase("/", "file:///")]
        [TestCase("E:/disks/a.d64", "file:///E:/disks/a.d64")]
        [TestCase("E:\\disks\\a.d64", "file:///E:/disks/a.d64")]
        [TestCase("\\\\server\\share\\a.d64", "file://///server/share/a.d64")]
        public void AnAddress_HasThreeSlashesInFrontOfThePath(string path, string urn)
        {
            Assert.That(FileUrn.FromPath(path), Is.EqualTo(urn));
        }

        [TestCase("file:////disks/a.d64", "file:///disks/a.d64")]
        [TestCase("file:///disks/a.d64", "file:///disks/a.d64")]
        [TestCase("file:///E:/disks/a.d64", "file:///E:/disks/a.d64")]
        [TestCase("file://///server/share/a.d64", "file://///server/share/a.d64")]
        [TestCase("ndfs:///disks/a.ndfs", "ndfs:///disks/a.ndfs")]
        [TestCase("/disks/a.d64", "/disks/a.d64")]
        public void ASavedAddressWithOneSlashTooMany_IsRepaired(string saved, string urn)
        {
            Assert.That(FileUrn.Repair(saved), Is.EqualTo(urn));
        }

        [Test]
        public void AFolderPanel_GivesBackItsOwnPath()
        {
            string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
            NativeFileSystemPanel panel = new NativeFileSystemPanel("test", folder);
            Assert.That(PathCleaner.ExtractFilePathFromUri(panel.VolumeUrn), Is.EqualTo(folder));
        }
    }
}
