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
using RetroFrame.Storage;

namespace RetroCommander.Desktop.Tests
{
    // The settings move from AppData\Roaming to the home folder (UI style guide section 17): copied once, the old kept.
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
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Home"), Path.Combine(_root, "Local"), Path.Combine(_root, "Roaming"));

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
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Home"), Path.Combine(_root, "Local"), Path.Combine(_root, "Roaming"));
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

        // A moved home folder that is not there (a drive unplugged): nothing is made, nothing copied, and no settings
        // file can be read or written until the user says where the home folder is.
        [Test]
        public void MissingHome_MakesNothing()
        {
            string old = Path.Combine(_root, "Roaming", "RetroCommander");
            Directory.CreateDirectory(old);
            File.WriteAllText(Path.Combine(old, "favorites.json"), "old favourites");
            string gone = Path.Combine(_root, "Unplugged", "RetroCommander");
            // The pointer to the data root lives in the fixed folder (%USERPROFILE%\RetroCommander).
            string fixedFolder = Path.Combine(_root, "Home", "RetroCommander");
            Directory.CreateDirectory(fixedFolder);
            File.WriteAllText(Path.Combine(fixedFolder, AppFolders.PointerName), "{\"dataRoot\": " + System.Text.Json.JsonSerializer.Serialize(gone) + "}");
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Home"), Path.Combine(_root, "Local"), Path.Combine(_root, "Roaming"));

            AppFiles.TakeCopied();
            AppFiles.Prepare(folders);
            Assert.That(AppFiles.HomeMissing, Is.True);
            Assert.That(AppFiles.TakeCopied().Length, Is.EqualTo(0), "nothing copied");
            Assert.That(Directory.Exists(gone), Is.False, "the missing home is not made");
            Assert.That(Directory.Exists(Path.Combine(fixedFolder, "Settings")), Is.False, "no settings are made in the fixed folder either");
            Assert.Throws<InvalidOperationException>(() => RetroCommander.Core.Configuration.RetroCommanderSettings.FilePath("favorites.json"));
        }

        // With the home folder missing, the theme is first set up with nothing saved (for the start-up question), then
        // again with the saved choice once the folder is found; the second set-up must give the saved theme.
        [AvaloniaTest]
        public void ThemeSetUpTwice_GivesTheSavedTheme()
        {
            RetroFrame.Avalonia.Themes.ThemeManager themes = RetroFrame.Avalonia.Themes.ThemeManager.Instance;
            string before = themes.SavedChoice;
            try
            {
                themes.Initialize(Avalonia.Application.Current!, null, null);
                Assert.That(themes.IsFollowingWindows, Is.True, "nothing saved: follow Windows");
                themes.Initialize(Avalonia.Application.Current!, "Dark;Light;RetroDark", null);
                Assert.That(themes.Mode, Is.EqualTo(RetroFrame.Avalonia.Themes.ThemeMode.Dark));
                Assert.That(themes.ActiveThemeId, Is.EqualTo("RetroDark"));
            }
            finally
            {
                themes.Initialize(Avalonia.Application.Current!, before, null);
            }
        }

        // The home folder moved on the Storage page while the program runs: a store made before the move writes to the
        // new home at once, never to the old one.
        [AvaloniaTest]
        public void HomeMovedOnTheStoragePage_SettingsFollow()
        {
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Home"), Path.Combine(_root, "Local"), null);
            AppFiles.Prepare(folders);
            RetroCommander.Core.Services.SharedSettingsStore store = new RetroCommander.Core.Services.SharedSettingsStore();
            StorageSettings page = new StorageSettings(folders);
            string to = Path.Combine(_root, "BigDrive", "RetroCommander");
            System.Threading.Tasks.Task<MoveResult?> move = page.MoveAsync(to);
            while (!move.IsCompleted)
                Dispatcher.UIThread.RunJobs();
            // Null means the move threw a file error part-way; the page shows why, so the failure carries the page's text
            // (BUGS.md B6: failed once like this on 2026-12-05 with no reason kept).
            Assert.That(move.Result, Is.Not.Null, "the page says: " + ShownText(page));
            Assert.That(move.Result!.Value.Outcome, Is.EqualTo(MoveOutcome.Moved));

            store.Set("tnfs", new System.Collections.Generic.Dictionary<string, string> { ["port"] = "16384" });
            Assert.That(File.Exists(Path.Combine(to, "Settings", "shared-settings.json")), Is.True, "written in the new home");
            Assert.That(File.Exists(Path.Combine(_root, "Home", "RetroCommander", "Settings", "shared-settings.json")), Is.False, "not in the old one");
        }

        // The named command (the one the MCP server runs) moves the home folder the same way as the Storage page's
        // button: Settings opens at Storage, the files land in the new home, and the settings follow it.
        [AvaloniaTest]
        public void MoveCommand_MovesTheHome_AndShowsStorage()
        {
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Home"), Path.Combine(_root, "Local"), null);
            AppFiles.Prepare(folders);
            // Written the way the app writes it: the path lookup makes the Settings folder, which RetroFrame does not.
            File.WriteAllText(RetroCommander.Core.Configuration.RetroCommanderSettings.FilePath("favorites.json"), "kept favourites");
            string to = Path.Combine(_root, "BigDrive", "RetroCommander");
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.SettingsMaker = () => new SettingsPage(new Themes.UiSettings(), () => { }, new RetroCommander.Core.Configuration.RetroCommanderSettings(), associations: null, () => { });
            host.Window.Show();
            Assert.That(host.Window.RunCommand("ui.storage.move", to), Is.True);
            Assert.That(host.Window.Tabs.SelectedKey, Is.EqualTo("settings"));
            Assert.That(host.Window.Settings!.Tab.SelectedSection, Is.EqualTo("Storage"));
            // A move that fails part-way shows its reason on the Storage page; the failure carries the window's text
            // (failed once like this in a full run on 2026-12-06 with no reason kept, beside BUGS.md B6).
            // Wait for the whole move, not for the new home to show: the home is set before the note naming it is
            // written, and a test that ended at the new home deleted its folders under that write (CI on main,
            // 2026-12-09: "The process cannot access the file 'data-root.json.new'" in the cleanup).
            bool finished = MainWindowTestHost.PollUntil(() => host.Window.StorageMove != null && host.Window.StorageMove.IsCompleted);
            Assert.That(finished, Is.True, "the move finished; the window says: " + ShownText(host.Window));
            Assert.That(folders.Home, Is.EqualTo(to), "the home is moved; the window says: " + ShownText(host.Window));
            Assert.That(File.ReadAllText(Path.Combine(to, "Settings", "favorites.json")), Is.EqualTo("kept favourites"));
            Assert.That(RetroCommander.Core.Configuration.RetroCommanderSettings.FilePath("layouts.json"), Is.EqualTo(Path.Combine(to, "Settings", "layouts.json")));
            Assert.That(File.Exists(Path.Combine(_root, "Home", "RetroCommander", "Settings", "favorites.json")), Is.True, "the old folder is kept");
            host.Window.RunCommand("ui.settings.cancel");
        }

        // A folder that is not a full path is refused before anything moves.
        [AvaloniaTest]
        public void MoveCommand_RefusesAPathThatIsNotFull()
        {
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Home"), Path.Combine(_root, "Local"), null);
            AppFiles.Prepare(folders);
            string home = folders.Home;
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.Throws<ArgumentException>(() => host.Window.Commands["ui.storage.move"].Execute("BigDrive"));
            Assert.That(folders.Home, Is.EqualTo(home));
        }

        // Settings has the Storage section, showing RetroFrame's Storage page on the app's own folders.
        [AvaloniaTest]
        public void Settings_HaveAStorageSection()
        {
            SettingsPage page = new SettingsPage(new Themes.UiSettings(), () => { }, new RetroCommander.Core.Configuration.RetroCommanderSettings(), associations: null, () => { });
            SettingsSection? storage = null;
            for (int i = 0; i < page.Tab.Sections.Count; i++)
            {
                if (page.Tab.Sections[i].Title == "Storage")
                    storage = page.Tab.Sections[i];
            }

            Assert.That(storage, Is.Not.Null);
            Assert.That(((StorageSettings)storage!.Content!).Folders, Is.SameAs(AppFiles.Folders));
            page.Release();
        }

        // A full disk: nothing is copied, the file is still read and written in the old place, and the note warns.
        [AvaloniaTest]
        public void FullDisk_KeepsTheOldFile_AndWarns()
        {
            string old = Path.Combine(_root, "Roaming", "RetroCommander");
            Directory.CreateDirectory(old);
            File.WriteAllText(Path.Combine(old, "favorites.json"), "old favourites");
            AppFolders folders = new AppFolders("RetroCommander", Path.Combine(_root, "Home"), Path.Combine(_root, "Local"), Path.Combine(_root, "Roaming"), _ => 3);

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

        // Every visible text on a control and inside it, joined with " | " (the Storage page shows a failed move's
        // reason in a text line of its own).
        private static string ShownText(Avalonia.Controls.Control control)
        {
            System.Text.StringBuilder all = new System.Text.StringBuilder();
            AddShownText(control, all);
            return all.Length == 0 ? "(nothing)" : all.ToString();
        }

        private static void AddShownText(Avalonia.LogicalTree.ILogical item, System.Text.StringBuilder all)
        {
            if (item is Avalonia.Controls.TextBlock text && text.IsVisible && !string.IsNullOrEmpty(text.Text))
                all.Append(all.Length > 0 ? " | " : string.Empty).Append(text.Text);
            for (int i = 0; i < item.LogicalChildren.Count; i++)
                AddShownText(item.LogicalChildren[i], all);
        }
    }
}
