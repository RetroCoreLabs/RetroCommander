//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// A file whose name cannot be used in a folder on this computer (here a Commodore name with a
    /// PETSCII graphics character, which reads as '?', or on Linux and macOS a '/') is not renamed behind the user's back: the
    /// copy says the name is not allowed and asks for a new one. Cancel skips the file.
    /// </summary>
    [TestFixture]
    public class CopyNameNotAllowedTests
    {
        // The character that cannot be in a file name here. Linux and macOS allow a '?'.
        private static readonly char NotAllowed = OperatingSystem.IsWindows() ? '?' : '/';

        [AvaloniaTest]
        public void APetsciiName_AsksForANewName_AndTheCopyGetsIt()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            string name = WriteGraphicsName(host);
            string folder = Start(host, name);

            host.Window.Commands["ui.dialog.set"].Invoke(new[] { "DialogInput", "ART LINE.PRG" });
            host.Window.Commands["ui.dialog.answer"].Invoke(new[] { "Copy" });

            string copied = Path.Combine(folder, "ART LINE.PRG");
            Assert.That(MainWindowTestHost.PollUntil(() => File.Exists(copied)), Is.True, "copied under the name typed: " + host.Status + " " + host.Error);
            Assert.That(File.Exists(Path.Combine(folder, NameWithUnderscore(name))), Is.False, "not also under a changed name");
        }

        [AvaloniaTest]
        public void Cancel_SkipsTheFile()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            string name = WriteGraphicsName(host);
            string folder = Start(host, name);

            host.Window.Commands["ui.dialog.answer"].Invoke(new[] { "Cancel" });
            Assert.That(MainWindowTestHost.PollUntil(() => !State(host).Contains("Name not allowed")), Is.True, "the question is gone");
            MainWindowTestHost.PollUntil(() => host.Status.Length > 0 && !host.Status.StartsWith("Copying", StringComparison.Ordinal));
            Assert.That(Directory.GetFiles(folder, "*", SearchOption.TopDirectoryOnly).Length, Is.EqualTo(0), "nothing copied");
        }

        // Opens the disk on the left and an empty folder on the right, picks the file and presses
        // F5; returns once the copy asks for a new name.
        private static string Start(MainWindowTestHost host, string name)
        {
            string folder = Path.Combine(host.Folder, "Out");
            Directory.CreateDirectory(folder);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            host.Window.Commands["ui.pane.goto"].Invoke(new[] { folder, "right" });
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.RightPanelPath.Text == folder), Is.True);
            host.Window.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            host.Window.Commands["ui.pane.select"].Invoke(new[] { name, "left" });
            host.Window.Commands["ui.file.copy"].Invoke(Array.Empty<string>());
            Assert.That(MainWindowTestHost.PollUntil(() => State(host).Contains("Name not allowed")), Is.True,
                "the copy asks for a new name: " + host.Status + " " + host.Error);
            Assert.That(State(host), Does.Contain("is not allowed in a file name here"), "and says why");
            return folder;
        }

        // Writes "ART" onto the disk and makes its name's second byte a PETSCII graphics character
        // (B1h, which the text name shows as '?'), or a '/' where a '?' is allowed. Returns the name as the pane shows it.
        private static string WriteGraphicsName(MainWindowTestHost host)
        {
            using FileStream stream = new FileStream(host.ImagePath, FileMode.Open, FileAccess.ReadWrite);
            using CommodoreDiskDriver driver = new CommodoreDiskDriver();
            driver.Mount(stream, readOnly: false);
            driver.WriteFile("ART", new byte[254]);
            IRawDirectoryNames raw = driver;
            RawDirectoryEntry[] entries = raw.ReadRawDirectory();
            byte[] bytes = entries[entries.Length - 1].Name;
            bytes[1] = NotAllowed == '?' ? (byte)0xB1 : (byte)'/';
            raw.WriteRawName(entries[entries.Length - 1].Index, bytes);
            DirectoryEntry[] listed = driver.ListDirectory("/");
            string name = listed[listed.Length - 1].Name;
            Assert.That(name, Does.Contain(NotAllowed.ToString()), "the name holds the character: " + name);
            return name;
        }

        private static string NameWithUnderscore(string name) => name.Replace(NotAllowed, '_');

        private static string State(MainWindowTestHost host) => host.Window.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty;
    }
}
