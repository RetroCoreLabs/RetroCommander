//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Providers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// The properties of a file on this computer, read and changed in the properties window through
    /// RetroIO's local folder source, the way the main window opens it for a file in a host pane.
    /// </summary>
    [TestFixture]
    public class HostPropertiesUiTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc_hostprops_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            string file = Path.Combine(_dir, "note.txt");
            if (File.Exists(file))
                File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_dir, true);
        }

        // The window shows RetroIO's host properties for the file, and ticking read-only makes the
        // file read-only on the disk.
        [AvaloniaTest]
        public void ReadOnly_SetInThePropertiesWindow_IsSetOnTheFile()
        {
            string file = Path.Combine(_dir, "note.txt");
            File.WriteAllText(file, "hello");
            NativeFileSystemEntry entry = new NativeFileSystemEntry(new FileInfo(file));

            // Opened exactly as the main window opens it for a file in a pane on this computer.
            NativeFileSystemPanel pane = new NativeFileSystemPanel("left", _dir);
            (PropertiesDialog dialog, IDisposable? owned) = MainWindow.OpenPropertiesAsync(pane, entry).GetAwaiter().GetResult();
            using IDisposable? source = owned;
            Dispatcher.UIThread.RunJobs();
            Assert.That(owned, Is.Not.Null, "a file on this computer must be opened through RetroIO's folder source");

            CheckBox? readOnly = dialog.EditorFor("host.read_only") as CheckBox;
            Assert.That(readOnly, Is.Not.Null, "no editor for read-only; " + dialog.StatusText.Text);
            Assert.That(readOnly!.IsChecked, Is.False);

            readOnly.IsChecked = true;
            dialog.ApplyAsync().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();

            Assert.That(dialog.Changed, Is.True, dialog.StatusText.Text);
            Assert.That(File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly), Is.True);
        }
    }
}
