//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- a real MainWindow for headless tests, with a blank D64 image in a
// temporary folder whose name has spaces (as Explorer passes them). The window logs to a file in
// that folder, never to the user's real RetroCommander log, and everything is removed on Dispose.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroIO.Storage.Formats;

namespace RetroCommander.Desktop.Tests
{
    internal sealed class MainWindowTestHost : IDisposable
    {
        private static readonly TimeSpan s_deadline = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Condition polled on the UI thread.
        /// </summary>
        /// <returns>
        /// True once the awaited state is reached
        /// </returns>
        public delegate bool UiCondition();

        /// <summary>
        /// Creates the folder and the image, and the window (not shown yet).
        /// </summary>
        /// <param name="startupImage">
        /// True to give the window the image as its command-line startup image
        /// </param>
        public MainWindowTestHost(bool startupImage)
        {
            Folder = Path.Combine(Path.GetTempPath(), "RetroCommander StartupImageTests " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
            ImagePath = Path.Combine(Folder, ImageName);
            CbmImageFactory.CreateBlankFile(CbmDiskType.D64, ImagePath, "TEST", "01");

            Window = new MainWindow(Path.Combine(Folder, "test.log"));
            if (startupImage)
            {
                Window.StartupImagePath = ImagePath;
            }
        }

        /// <summary>
        /// Gets the file name of the test image.
        /// </summary>
        public static string ImageName => "Game Disk 1.d64";

        /// <summary>
        /// Gets the temporary folder holding the image.
        /// </summary>
        public string Folder { get; }

        /// <summary>
        /// Gets the full path of the test image.
        /// </summary>
        public string ImagePath { get; }

        /// <summary>
        /// Gets the window under test.
        /// </summary>
        public MainWindow Window { get; }

        /// <summary>
        /// Gets the status line text.
        /// </summary>
        public string Status => Window.Frame.StatusText ?? string.Empty;

        /// <summary>
        /// Gets the text of the red error strip, or an empty string when it is not shown.
        /// </summary>
        public string Error => Window.Frame.ErrorMessage ?? string.Empty;

        /// <summary>
        /// Runs the UI thread's queued work until the condition holds or 30 seconds pass. This is a
        /// poll on the asserted state, not a fixed sleep.
        /// </summary>
        /// <param name="condition">
        /// The state to wait for
        /// </param>
        /// <returns>
        /// True when the condition was reached
        /// </returns>
        public static bool PollUntil(UiCondition condition)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (clock.Elapsed < s_deadline)
            {
                Dispatcher.UIThread.RunJobs();
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(10);
            }

            return condition();
        }

        /// <summary>
        /// Waits until the status line shows <paramref name="expected"/>, or fails the test with the
        /// status or the error it shows instead.
        /// </summary>
        /// <param name="expected">
        /// The exact status text
        /// </param>
        public void WaitForStatus(string expected)
        {
            bool reached = PollUntil(() => Status == expected || Error.Length > 0);
            Assert.That(reached, Is.True, "timed out; status: " + Status);
            Assert.That(Error, Is.Empty, "the error strip");
            Assert.That(Status, Is.EqualTo(expected));
        }

        /// <summary>
        /// Runs one of the window's commands.
        /// </summary>
        /// <param name="command">
        /// The command's id.
        /// </param>
        /// <param name="values">
        /// Its values, in order.
        /// </param>
        public void Run(string command, params string[] values) => Window.Commands[command].Invoke(values);

        /// <summary>
        /// Gets what the window says about itself, open dialogs included.
        /// </summary>
        /// <returns>
        /// The answer of the command <c>ui.state</c>.
        /// </returns>
        public string State() => Window.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty;

        /// <summary>
        /// Shows the window with a disk on the left, active, and an empty folder on the right.
        /// </summary>
        /// <param name="disk">
        /// The disk image.
        /// </param>
        /// <returns>
        /// The folder.
        /// </returns>
        public string OpenBesideAFolder(string disk)
        {
            string folder = Path.Combine(Folder, "Out");
            Directory.CreateDirectory(folder);
            Window.StartupImagePath = disk;
            Window.Show();
            WaitForStatus("\u2713 Mounted " + Path.GetFileName(disk) + " on left panel");
            Run("ui.pane.goto", folder, "right");
            Assert.That(PollUntil(() => Window.RightPanelPath.Text == folder), Is.True);
            Run("ui.pane.activate", "left");
            return folder;
        }

        /// <summary>
        /// Tells whether a pane lists a name.
        /// </summary>
        /// <param name="side">
        /// <c>left</c> or <c>right</c>.
        /// </param>
        /// <param name="name">
        /// The name, as it is on the disk.
        /// </param>
        /// <returns>
        /// <c>true</c> when it is in the list.
        /// </returns>
        public bool Has(string side, string name)
        {
            System.Collections.IEnumerable? rows = (side == "left" ? Window.LeftPanel : Window.RightPanel).ItemsSource;
            if (rows == null)
            {
                return false;
            }

            foreach (object row in rows)
            {
                if (row is FileEntryViewModel { Entry: IFileSystemEntry entry } && entry.Name == name)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Opens a folder of the disk on the left, copies a file into it, renames it there and copies it back.
        /// </summary>
        /// <param name="diskFolder">
        /// The folder's name in the top folder of the disk.
        /// </param>
        /// <param name="hostFolder">
        /// The folder on the right.
        /// </param>
        /// <param name="content">
        /// What the file holds.
        /// </param>
        public void CopyRenameAndCopyBackInAFolder(string diskFolder, string hostFolder, byte[] content)
        {
            File.WriteAllBytes(Path.Combine(hostFolder, "DATA"), content);
            Run("ui.pane.refresh", "right");
            Assert.That(PollUntil(() => Has("right", "DATA")), Is.True, "the host file is listed");
            Run("ui.pane.select", diskFolder, "left");
            Run("ui.pane.enter", "left");
            Assert.That(PollUntil(() => Window.LeftPanelPath.Text == "/" + diskFolder), Is.True, "opened: " + Status + " " + Error);

            Run("ui.pane.activate", "right");
            Run("ui.pane.select", "DATA", "right");
            Run("ui.file.copy");
            Assert.That(PollUntil(() => Has("left", "DATA")), Is.True, "copied in: " + Status + " " + Error);

            Run("ui.pane.activate", "left");
            Run("ui.pane.select", "DATA", "left");
            Run("ui.file.rename");
            Assert.That(PollUntil(() => State().Contains("DialogInput")), Is.True, "asks for the new name");
            Run("ui.dialog.set", "DialogInput", "MOVED");
            Run("ui.dialog.answer", "Rename");
            Assert.That(PollUntil(() => Has("left", "MOVED")), Is.True, "renamed in the same folder: " + Status + " " + Error);

            Run("ui.pane.select", "MOVED", "left");
            Run("ui.file.copy");
            Assert.That(PollUntil(() => Status == "\u2713 Copied MOVED" || Error.Length > 0), Is.True, Status);
            Assert.That(Error, Is.Empty);
            Assert.That(File.ReadAllBytes(Path.Combine(hostFolder, "MOVED")), Is.EqualTo(content));
        }

        /// <summary>
        /// Opens a disk that is only read, and copies two files out: one with a sector that cannot be read, which must say why
        /// and leave nothing behind, and then a good one.
        /// </summary>
        /// <param name="disk">
        /// The disk image.
        /// </param>
        /// <param name="badName">
        /// The file with the bad sector.
        /// </param>
        /// <param name="reason">
        /// What the window must say about it.
        /// </param>
        /// <param name="goodName">
        /// The good file.
        /// </param>
        /// <param name="content">
        /// What the good file holds.
        /// </param>
        public void CopyOutABadAndAGoodFile(string disk, string badName, string reason, string goodName, byte[] content)
        {
            string folder = OpenBesideAFolder(disk);
            Run("ui.pane.select", badName, "left");
            Run("ui.file.copy");
            Assert.That(PollUntil(() => Error.Length > 0), Is.True, Status);
            Assert.That(Error, Does.Contain("1 failed: " + badName).And.Contain(reason));
            Assert.That(File.Exists(Path.Combine(folder, badName)), Is.False, "no half file is left");

            Run("ui.pane.select", goodName, "left");
            Run("ui.file.copy");
            Assert.That(PollUntil(() => Status == "\u2713 Copied " + goodName), Is.True, Status + " " + Error);
            Assert.That(File.ReadAllBytes(Path.Combine(folder, goodName)), Is.EqualTo(content));
        }

        /// <summary>
        /// Opens a disk that is only read, and tries to copy a file onto it: the window must refuse and the image must not change.
        /// </summary>
        /// <param name="disk">
        /// The disk image.
        /// </param>
        public void CopyInIsRefused(string disk)
        {
            byte[] before = File.ReadAllBytes(disk);
            string folder = OpenBesideAFolder(disk);
            File.WriteAllText(Path.Combine(folder, "NEW.TXT"), "new");
            Run("ui.pane.refresh", "right");
            Assert.That(PollUntil(() => Has("right", "NEW.TXT")), Is.True);

            Run("ui.pane.activate", "right");
            Run("ui.pane.select", "NEW.TXT", "right");
            Assert.That(() => Run("ui.file.copy"), Throws.ArgumentException.With.Message.Contains("filesystem is read-only"));
            Assert.That(Has("left", "NEW.TXT"), Is.False);

            // The image is still open. Windows lets it be read then only when writing is allowed too (FileShare.ReadWrite).
            using FileStream image = new FileStream(disk, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            byte[] after = new byte[image.Length];
            image.ReadExactly(after);
            Assert.That(after, Is.EqualTo(before));
        }

        /// <summary>
        /// Closes the window (which unmounts the image and closes its file) and deletes the folder.
        /// </summary>
        public void Dispose()
        {
            Window.Close();
            Dispatcher.UIThread.RunJobs();

            // The log file can still be closing; retry briefly, then fail loudly rather than leave
            // the folder behind silently.
            Stopwatch clock = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    Directory.Delete(Folder, recursive: true);
                    return;
                }
                catch (IOException) when (clock.Elapsed < TimeSpan.FromSeconds(5))
                {
                    Thread.Sleep(50);
                }
                catch (UnauthorizedAccessException) when (clock.Elapsed < TimeSpan.FromSeconds(5))
                {
                    Thread.Sleep(50);
                }
            }
        }
    }
}
