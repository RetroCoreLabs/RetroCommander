//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// The properties view and editor, below the window: rows come from RetroIO's descriptions, values
    /// read as a person reads them, and a change is checked and then made in place on a real disk.
    /// </summary>
    /// <remarks>
    /// The tests name formats and keys to pick a disk and a property to try; the code under test
    /// names none.
    /// </remarks>
    [TestFixture]
    public class FilePropertiesTests
    {
        private string _dir = string.Empty;
        private readonly List<IDisposable> _open = new List<IDisposable>();

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc_props_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _open.Count; i++)
            {
                _open[i].Dispose();
            }

            _open.Clear();
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Test]
        public async Task Commodore_LockIsAChangeableFlag_AndChangesOnTheDisk()
        {
            IFileSource source = OpenBlankWithFile("cbm-d64", "HELLO", readOnly: false);

            FilePropertyRow[] rows = await FileProperties.ReadAsync(source, "HELLO");
            FilePropertyRow locked = Row(rows, "cbm.locked");
            Assert.That(locked.CanChange, Is.True);
            Assert.That(locked.Description!.Kind, Is.EqualTo(OptionKind.Flag));
            Assert.That(locked.Shown, Is.EqualTo("no"));

            await FileProperties.ChangeAsync(source, "HELLO", new Dictionary<string, string> { ["cbm.locked"] = "true" });

            FilePropertyRow after = Row(await FileProperties.ReadAsync(source, "HELLO"), "cbm.locked");
            Assert.That(after.Shown, Is.EqualTo("yes"));
        }

        [Test]
        public async Task Commodore_FileTypeIsAChoice_ShownByItsLabel()
        {
            IFileSource source = OpenBlankWithFile("cbm-d64", "HELLO", readOnly: false);
            FilePropertyRow type = Row(await FileProperties.ReadAsync(source, "HELLO"), "cbm.file_type");
            Assert.That(type.Description!.Kind, Is.EqualTo(OptionKind.Choice));
            Assert.That(type.Description.Choices, Is.Not.Empty);
            Assert.That(type.Shown, Is.EqualTo(type.Description.ChoiceLabel(type.Value)));
        }

        [Test]
        public async Task AValueOutsideTheChoices_IsRefused_AndNothingChanges()
        {
            IFileSource source = OpenBlankWithFile("cbm-d64", "HELLO", readOnly: false);
            FilePropertyRow before = Row(await FileProperties.ReadAsync(source, "HELLO"), "cbm.file_type");

            ArgumentException? refused = Assert.ThrowsAsync<ArgumentException>(() =>
                FileProperties.ChangeAsync(source, "HELLO", new Dictionary<string, string> { ["cbm.file_type"] = "NOT-A-TYPE" }));
            Assert.That(refused!.Message, Does.Contain(before.Label));

            FilePropertyRow after = Row(await FileProperties.ReadAsync(source, "HELLO"), "cbm.file_type");
            Assert.That(after.Value, Is.EqualTo(before.Value));
        }

        [Test]
        public void APropertyThatCannotChange_OrHasNoDescription_OrIsUnknown_IsRefused()
        {
            // Built by hand: every property of a Commodore file can be changed, so a real disk would
            // not give all three cases.
            FilePropertyRow[] rows =
            {
                new FilePropertyRow { Key = "fixed", Value = "1", Description = new OptionDescription { Id = "fixed", Label = "Fixed", Kind = OptionKind.Number, CanChange = false } },
                new FilePropertyRow { Key = "bare", Value = "1", Description = null },
            };

            Assert.That(FileProperties.Check(rows, new Dictionary<string, string> { ["fixed"] = "2" }), Does.Contain("cannot be changed"));
            Assert.That(FileProperties.Check(rows, new Dictionary<string, string> { ["bare"] = "2" }), Does.Contain("cannot be changed"));
            Assert.That(FileProperties.Check(rows, new Dictionary<string, string> { ["nope"] = "2" }), Does.Contain("no such property"));
        }

        [Test]
        public async Task AReadOnlyDisk_RefusesTheChange()
        {
            IFileSource source = OpenBlankWithFile("cbm-d64", "HELLO", readOnly: true);
            FileSourceException? refused = Assert.ThrowsAsync<FileSourceException>(() =>
                FileProperties.ChangeAsync(source, "HELLO", new Dictionary<string, string> { ["cbm.locked"] = "true" }));
            Assert.That(refused!.Error, Is.EqualTo(FileSourceError.ReadOnly));
        }

        [Test]
        public async Task CpmPassword_IsSecret_NeverShown_AndCanBeSet()
        {
            IFileSource source = OpenBlankWithFile("kaypro4", "HELLO.TXT", readOnly: false);
            FilePropertyRow password = Row(await FileProperties.ReadAsync(source, "HELLO.TXT"), "cpm.password");
            Assert.That(password.Description!.Secret, Is.True);
            Assert.That(password.CanChange, Is.True);
            Assert.That(password.Shown, Is.EqualTo("(none)"));

            await FileProperties.ChangeAsync(source, "HELLO.TXT", new Dictionary<string, string> { ["cpm.password"] = "SECRET" });

            FilePropertyRow after = Row(await FileProperties.ReadAsync(source, "HELLO.TXT"), "cpm.password");
            Assert.That(after.Shown, Is.EqualTo("(set)"));
            Assert.That(after.Shown, Does.Not.Contain("SECRET"));
        }

        [Test]
        public void Show_GivesEachKindItsOwnForm()
        {
            OptionDescription flag = new OptionDescription { Id = "f", Label = "F", Kind = OptionKind.Flag };
            OptionDescription choice = new OptionDescription { Id = "c", Label = "C", Kind = OptionKind.Choice, Choices = new[] { "1" }, ChoiceLabels = new[] { "one" } };
            OptionDescription secret = new OptionDescription { Id = "s", Label = "S", Kind = OptionKind.Text, Secret = true };

            Assert.That(FileProperties.Show(flag, "true"), Is.EqualTo("yes"));
            Assert.That(FileProperties.Show(flag, "false"), Is.EqualTo("no"));
            Assert.That(FileProperties.Show(choice, "1"), Is.EqualTo("one"));
            Assert.That(FileProperties.Show(secret, "x"), Is.EqualTo("(set)"));
            Assert.That(FileProperties.Show(secret, string.Empty), Is.EqualTo("(none)"));
            Assert.That(FileProperties.Show(null, string.Empty), Is.EqualTo("(not set)"));
        }

        private static FilePropertyRow Row(FilePropertyRow[] rows, string key)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Key == key)
                {
                    return rows[i];
                }
            }

            Assert.Fail("no row for " + key);
            return null!;
        }

        // Makes a blank disk of one layout, writes one small file to it, and opens it again.
        private IFileSource OpenBlankWithFile(string layoutId, string fileName, bool readOnly)
        {
            BlankImageChoice choice = Choice(layoutId);
            string path = Path.Combine(_dir, layoutId + choice.Layout.Extension);
            BlankImageCatalogue.Create(choice, new Dictionary<string, string>(), path);

            using (DriverFileSource writer = Mount(choice, path, readOnly: false))
            {
                using MemoryStream data = new MemoryStream(new byte[] { 1, 2, 3, 4 });
                writer.WriteAsync(fileName, data).GetAwaiter().GetResult();
            }

            DriverFileSource source = Mount(choice, path, readOnly);
            _open.Add(source);
            return source;
        }

        private static DriverFileSource Mount(BlankImageChoice choice, string path, bool readOnly)
        {
            FileStream stream = new FileStream(path, FileMode.Open, readOnly ? FileAccess.Read : FileAccess.ReadWrite, FileShare.Read);
            IFileSystemDriver driver = choice.Provider.Mount(stream, readOnly, choice.Layout.Id);
            return new DriverFileSource(driver, choice.Layout.Id, path, readOnly);
        }

        private static BlankImageChoice Choice(string layoutId)
        {
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Layout.Id == layoutId)
                {
                    return all[i];
                }
            }

            Assert.Fail("RetroIO offers no blank disk " + layoutId);
            return null!;
        }
    }
}
