//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Operations;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// Copying a folder off a disk that is damaged, or made to do harm.
    /// </summary>
    [TestFixture]
    public class FolderCopyTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void MakeFolder()
        {
            _dir = Directory.CreateTempSubdirectory("rc_folder_copy_").FullName;
        }

        [TearDown]
        public void RemoveFolder()
        {
            Directory.Delete(_dir, recursive: true);
        }

        [TestCase("..")]
        [TestCase("::")]
        [TestCase(".")]
        [TestCase("")]
        public async Task AFolderNameThatLeadsOutside_IsRefused(string name)
        {
            string target = Path.Combine(_dir, "target");
            Directory.CreateDirectory(target);
            Mock<IFileSystemPanel> panel = new Mock<IFileSystemPanel>();
            panel.Setup(static p => p.Entries).Returns(new List<IFileSystemEntry> { Folder("inner") });
            List<CopyResult> results = new List<CopyResult>();

            await new FolderCopy(new CopyOptions(), (_, r) => results.Add(r)).CopyAsync(panel.Object, Folder(name), target);

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].Success, Is.False);
            Assert.That(Directory.GetFileSystemEntries(_dir), Has.Length.EqualTo(1), "nothing beside the target");
            Assert.That(Directory.GetFileSystemEntries(target), Is.Empty);
        }

        [Test]
        public async Task AFolderInsideItself_EndsWithAnError()
        {
            Mock<IFileSystemPanel> panel = new Mock<IFileSystemPanel>();
            panel.Setup(static p => p.Entries).Returns(new List<IFileSystemEntry> { Folder("a") });
            List<CopyResult> results = new List<CopyResult>();
            using CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));

            await new FolderCopy(new CopyOptions(), (_, r) => results.Add(r)).CopyAsync(panel.Object, Folder("a"), _dir, limit.Token);

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].ErrorMessage, Does.Contain("deep"));
        }

        private static IFileSystemEntry Folder(string name)
        {
            Mock<IFileSystemEntry> entry = new Mock<IFileSystemEntry>();
            entry.Setup(static e => e.Name).Returns(name);
            entry.Setup(static e => e.FullPath).Returns("/" + name);
            entry.Setup(static e => e.IsDirectory).Returns(true);
            return entry.Object;
        }
    }
}
