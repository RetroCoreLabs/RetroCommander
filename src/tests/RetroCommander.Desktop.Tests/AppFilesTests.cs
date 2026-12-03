//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroFrame.Avalonia.Controls;
using RetroFrame.Avalonia.Storage;

namespace RetroCommander.Desktop.Tests
{
    // The settings move from AppData\Roaming to Documents (UI style guide section 17): copied once, the old kept.
    [TestFixture]
    public class AppFilesTests
    {
        private string _root = string.Empty;
        private AppFolders? _before;

        [SetUp]
        public void MakeFolders()
        {
            _root = Path.Combine(Path.GetTempPath(), "RetroCommander AppFiles " + Guid.NewGuid().ToString("N"));
            _before = AppFiles.InUse;
        }

        [TearDown]
        public void DeleteFolders()
        {
            AppFiles.TakeCopied();
            AppFiles.PutBack(_before);
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }

        [Test]
        public void OldSettings_AreCopiedOnce_AndKept()
        {
            string old = Path.Combine(_root, "Roaming", "RetroCommander");
            Directory.CreateDirectory(old);
            File.WriteAllText(Path.Combine(old, "ui-settings.json"), "old ui");
            File.WriteAllText(Path.Combine(old, "favorites.json"), "old favourites");
            File.WriteAllText(Path.Combine(old, "notes.txt"), "not a settings file");
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Documents"), Path.Combine(_root, "Local"), Path.Combine(_root, "Roaming"));

            AppFiles.TakeCopied();
            AppFiles.Prepare(folders);
            CopyResult[] copied = AppFiles.TakeCopied();
            Assert.That(copied.Length, Is.EqualTo(2));
            Assert.That(File.ReadAllText(Path.Combine(folders.Settings, "ui-settings.json")), Is.EqualTo("old ui"));
            Assert.That(File.ReadAllText(Path.Combine(folders.Settings, "favorites.json")), Is.EqualTo("old favourites"));
            Assert.That(File.Exists(Path.Combine(folders.Settings, "notes.txt")), Is.False, "only the settings files");
            Assert.That(File.Exists(Path.Combine(old, "ui-settings.json")), Is.True, "the old file is kept");

            // A second start: the new file has changed and is not overwritten; nothing is reported again.
            File.WriteAllText(Path.Combine(folders.Settings, "ui-settings.json"), "new ui");
            AppFiles.Prepare(folders);
            Assert.That(AppFiles.TakeCopied().Length, Is.EqualTo(0));
            Assert.That(File.ReadAllText(Path.Combine(folders.Settings, "ui-settings.json")), Is.EqualTo("new ui"));
        }

        // The move is told once on screen: an information note that names the new folder and each file copied.
        [AvaloniaTest]
        public void MovedSettings_AreToldInANote()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Documents"), Path.Combine(_root, "Local"), Path.Combine(_root, "Roaming"));
            CopyResult[] moved = { new CopyResult("ui-settings.json", CopyOutcome.Copied, Path.Combine(folders.Settings, "ui-settings.json"), Path.Combine(folders.Settings, "ui-settings.json"), 6, 1000) };
            _ = host.Window.ReportMovedSettingsAsync(moved, folders);
            Dispatcher.UIThread.RunJobs();
            Assert.That(host.Window.OwnedWindows.Count, Is.EqualTo(1));
            DialogWindow note = (DialogWindow)host.Window.OwnedWindows[0];
            Assert.That(note.Kind, Is.EqualTo(DialogKind.Information));
            Assert.That(note.Heading, Does.Contain(folders.Settings));
            Assert.That(note.ButtonWords, Is.EqualTo(new[] { "Close" }));
            note.Close();
        }

        // A full disk: nothing is copied, the file is still read and written in the old place, and the note warns.
        [AvaloniaTest]
        public void FullDisk_KeepsTheOldFile_AndWarns()
        {
            string old = Path.Combine(_root, "Roaming", "RetroCommander");
            Directory.CreateDirectory(old);
            File.WriteAllText(Path.Combine(old, "favorites.json"), "old favourites");
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Documents"), Path.Combine(_root, "Local"), Path.Combine(_root, "Roaming"), _ => 3);

            AppFiles.TakeCopied();
            AppFiles.Prepare(folders);
            CopyResult[] results = AppFiles.TakeCopied();
            Assert.That(results.Length, Is.EqualTo(1));
            Assert.That(results[0].Outcome, Is.EqualTo(CopyOutcome.NotEnoughSpace));
            Assert.That(File.Exists(Path.Combine(folders.Settings, "favorites.json")), Is.False, "nothing copied");
            Assert.That(RetroCommander.Core.Configuration.RetroCommanderSettings.FilePath("favorites.json"), Is.EqualTo(Path.Combine(old, "favorites.json")));
            Assert.That(RetroCommander.Core.Configuration.RetroCommanderSettings.FilePath("layouts.json"), Is.EqualTo(Path.Combine(folders.Settings, "layouts.json")));

            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            _ = host.Window.ReportMovedSettingsAsync(results, folders);
            Dispatcher.UIThread.RunJobs();
            DialogWindow note = (DialogWindow)host.Window.OwnedWindows[0];
            Assert.That(note.Kind, Is.EqualTo(DialogKind.Question));
            Assert.That(note.Heading, Does.Contain("Not enough space"));
            note.Close();
        }
    }
}
