//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Tests;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// Two files with one name on a disk, in the real window: neither may take the place of the other.
    /// </summary>
    [TestFixture]
    public class SameNameTests
    {
        [AvaloniaTest]
        public void BothAreCopied_AndTheSecondAsksForAnotherName()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string folder = host.OpenBesideAFolder(NewDisk(host));
            host.Window.LeftPanel.SelectAll();
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("DialogInput")), Is.True, "asks for a name: " + host.Status + " " + host.Error);
            Assert.That(host.State(), Does.Contain("is the name of another file in this copy too"));
            host.Run("ui.dialog.answer", "Copy"); // with the name it suggests
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "\u2713 Copied 2 items"), Is.True, host.Status + " " + host.Error);
            Assert.That(File.ReadAllText(Path.Combine(folder, "NOTE")), Is.EqualTo("first"));
            Assert.That(File.ReadAllText(Path.Combine(folder, "NOTE-2")), Is.EqualTo("second"));
        }

        [AvaloniaTest]
        public void Edit_SavesTheFileThatWasOpened()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host);
            host.OpenBesideAFolder(disk);
            IList rows = (IList)host.Window.LeftPanel.ItemsSource!;
            host.Window.LeftPanel.SelectedItem = rows[rows.Count - 1];
            host.Run("ui.file.edit");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("ContentEditor")), Is.True, host.Status + " " + host.Error);
            host.Run("ui.dialog.set", "ContentEditor", "changed");
            host.Run("ui.dialog.answer", "Save");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "Saved: NOTE"), Is.True, host.Status + " " + host.Error);
            Assert.That(SameNameDisk.Read(disk), Is.EqualTo(new[] { "first", "changed" }));
        }

        private static string NewDisk(MainWindowTestHost host)
        {
            string disk = Path.Combine(host.Folder, "same.d64");
            SameNameDisk.Create(disk);
            return disk;
        }
    }
}
