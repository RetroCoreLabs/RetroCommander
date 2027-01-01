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
using RetroCommander.Core.Providers;
using RetroIO.Storage.Formats.Drivers;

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
        public async Task AFolderWithMissingFiles_IsCopied_AndReported()
        {
            string disk = Path.Combine(_dir, "disk.adf");
            DamagedAmigaDisk.Create(disk);
            using FileStream stream = File.OpenRead(disk);
            using AmigaFloppyDriver driver = new AmigaFloppyDriver();
            driver.Mount(stream, readOnly: true);
            DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel("disk", driver, "disk");
            await panel.RefreshAsync();
            Assert.That(panel.Damage, Is.Empty, "the top folder is whole");
            List<IFileSystemEntry> folders = new List<IFileSystemEntry>(panel.Entries);
            List<string> copied = new List<string>();
            List<string> problems = new List<string>();
            FolderCopy copy = new FolderCopy(new CopyOptions(), (e, r) => (r.Success ? copied : problems).Add(e.FullPath + " " + r.ErrorMessage));

            for (int i = 0; i < folders.Count; i++)
            {
                await copy.CopyAsync(FolderCopy.SecondPanel(panel), folders[i], _dir);
            }

            Assert.That(copied, Is.EquivalentTo(new[] { "/Good/ok ", "/Bad/one " }));
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.StartWith("/Bad files are missing from it"));
            await panel.NavigateAsync("/Bad");
            Assert.That(panel.Damage, Has.Count.EqualTo(1));
            await panel.NavigateAsync("/Good");
            Assert.That(panel.Damage, Is.Empty);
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

        [Test]
        public async Task AFolderOfThisComputer_IsNotCopiedIntoItself()
        {
            string inner = Path.Combine(_dir, "a", "b");
            Directory.CreateDirectory(inner);
            File.WriteAllText(Path.Combine(_dir, "a", "file"), "text");
            IFileSystemPanel panel = FolderCopy.SecondPanel(new NativeFileSystemPanel("host", _dir));
            IFileSystemEntry folder = new NativeFileSystemEntry(new DirectoryInfo(Path.Combine(_dir, "a")));
            List<CopyResult> results = new List<CopyResult>();
            FolderCopy copy = new FolderCopy(new CopyOptions { Overwrite = true }, (_, r) => results.Add(r));

            await copy.CopyAsync(panel, folder, _dir);
            await copy.CopyAsync(panel, folder, inner);
            Assert.That(results, Has.Count.EqualTo(2));
            Assert.That(results[0].ErrorMessage, Does.Contain("into itself"));
            Assert.That(results[1].ErrorMessage, Does.Contain("into itself"));
            Assert.That(Directory.GetFileSystemEntries(inner), Is.Empty);
            Assert.That(File.ReadAllText(Path.Combine(_dir, "a", "file")), Is.EqualTo("text"));

            // A folder beside it whose name begins the same is not inside it.
            string beside = Path.Combine(_dir, "ab");
            Directory.CreateDirectory(beside);
            await copy.CopyAsync(panel, folder, beside);
            Assert.That(File.ReadAllText(Path.Combine(beside, "a", "file")), Is.EqualTo("text"));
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
