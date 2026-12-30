//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Avalonia.Headless.NUnit;
using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// .zip archives in the real window: opened like a disk, files viewed in place and copied out. They are only read.
    /// </summary>
    [TestFixture]
    public class ZipArchiveTests
    {
        private static readonly byte[] s_data = MakeData();

        [AvaloniaTest]
        public void Enter_OpensAnArchive_AndAFileInAFolderIsViewed()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            NewArchive(host);
            host.Window.Show();
            host.Run("ui.pane.goto", host.Folder, "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Games.zip")), Is.True, "the folder is listed");
            host.Run("ui.pane.select", "Games.zip", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Elite")), Is.True, "the archive is listed: " + host.Error);

            host.Run("ui.pane.activate", "left");
            host.Run("ui.pane.select", "Elite", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "readme.txt")), Is.True, "the folder in it is listed: " + host.Error);

            host.Run("ui.pane.select", "readme.txt", "left");
            host.Run("ui.file.view");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.OwnedWindows.Count == 1), Is.True, "the viewer opens: " + host.Error);
            FileViewerDialog viewer = (FileViewerDialog)host.Window.OwnedWindows[0];
            Assert.That(viewer.ContentViewer.Text, Does.Contain("Right on, Commander!"));
            viewer.Close();
        }

        [AvaloniaTest]
        public void AFile_AndSeveralInAFolder_AreCopiedOut()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string folder = host.OpenBesideAFolder(NewArchive(host));
            host.Run("ui.pane.select", "data.bin", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "\u2713 Copied data.bin"), Is.True, host.Status + " " + host.Error);
            Assert.That(File.ReadAllBytes(Path.Combine(folder, "data.bin")), Is.EqualTo(s_data));

            host.Run("ui.pane.select", "Elite", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "readme.txt")), Is.True, "the folder in it is listed: " + host.Error);
            host.Run("ui.pane.select", "readme.txt\none.sav", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("right", "one.sav") || host.Error.Length > 0), Is.True, host.Status);
            Assert.That(host.Error, Is.Empty);
            Assert.That(File.ReadAllBytes(Path.Combine(folder, "one.sav")), Is.EqualTo(s_data));
            Assert.That(File.ReadAllText(Path.Combine(folder, "readme.txt")), Is.EqualTo("Right on, Commander!"));
        }

        [AvaloniaTest]
        public void AFolder_IsCopiedOutWithAllInIt_AndAsksBeforeItOverwrites()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string path = Path.Combine(host.Folder, "Deep.zip");
            using (ZipArchive zip = new ZipArchive(new FileStream(path, FileMode.Create), ZipArchiveMode.Create))
            {
                Add(zip, "Top/Elite/readme.txt", Encoding.ASCII.GetBytes("Right on, Commander!"));
                Add(zip, "Top/Elite/Saves/Old/one.sav", s_data);
                zip.CreateEntry("Top/Elite/Empty/");
            }

            string folder = host.OpenBesideAFolder(path);
            host.Run("ui.pane.select", "Top", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Elite")), Is.True, host.Error);
            host.Run("ui.pane.select", "Elite", "left");
            host.Run("ui.file.copy");
            host.WaitForStatus("\u2713 Copied Elite (2 files)");
            string readme = Path.Combine(folder, "Elite", "readme.txt");
            Assert.That(File.ReadAllText(readme), Is.EqualTo("Right on, Commander!"));
            Assert.That(File.ReadAllBytes(Path.Combine(folder, "Elite", "Saves", "Old", "one.sav")), Is.EqualTo(s_data));
            Assert.That(Directory.Exists(Path.Combine(folder, "Elite", "Empty")), Is.True);
            Assert.That(host.Window.LeftPanelPath.Text, Is.EqualTo("/Top"), "the pane stays where it was");
            host.Run("ui.pane.refresh", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Elite")), Is.True);

            File.WriteAllText(readme, "mine");
            string own = Path.Combine(folder, "Elite", "own.txt");
            File.WriteAllText(own, "stays");
            host.Run("ui.pane.select", "Elite", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("Copy into the folder")), Is.True, host.State());
            Assert.That(File.ReadAllText(readme), Is.EqualTo("mine"), "nothing is written before the answer");
            host.Run("ui.dialog.answer", "Overwrite");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "\u2713 Copied Elite (2 files)" || host.Error.Length > 0), Is.True, host.Status);
            Assert.That(host.Error, Is.Empty);
            Assert.That(File.ReadAllText(readme), Is.EqualTo("Right on, Commander!"));
            Assert.That(File.ReadAllText(own), Is.EqualTo("stays"));
        }

        [AvaloniaTest]
        [Platform("Win", Reason = "The names are only a problem on Windows")]
        public void NamesInAFolderThatWindowsCannotHold_AreSaid_AndTheOthersAreCopied()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string path = Path.Combine(host.Folder, "Names.zip");
            using (ZipArchive zip = new ZipArchive(new FileStream(path, FileMode.Create), ZipArchiveMode.Create))
            {
                Add(zip, "Unix/README", Encoding.ASCII.GetBytes("first"));
                Add(zip, "Unix/readme", Encoding.ASCII.GetBytes("second"));
                Add(zip, "Unix/what?", Encoding.ASCII.GetBytes("third"));
                Add(zip, "Unix/good", Encoding.ASCII.GetBytes("fourth"));
            }

            string folder = Path.Combine(host.OpenBesideAFolder(path), "Unix");
            host.Run("ui.pane.select", "Unix", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, host.Status);
            Assert.That(host.Error, Does.Contain("Copied 2 of 4 (2 failed: /Unix/readme, /Unix/what?)").And.Contain("has the same name here"));
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(2));
            Assert.That(File.ReadAllText(Path.Combine(folder, "README")), Is.EqualTo("first"));
            Assert.That(File.ReadAllText(Path.Combine(folder, "good")), Is.EqualTo("fourth"));
        }

        [AvaloniaTest]
        public void AFolder_IsNotCopiedOntoADisk_AndTheWindowSaysWhy()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            string folder = Path.Combine(host.Folder, "Out");
            Directory.CreateDirectory(Path.Combine(folder, "Games"));
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.Contains("Mounted")), Is.True, host.Error);
            host.Run("ui.pane.goto", folder, "right");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("right", "Games")), Is.True);
            host.Run("ui.pane.activate", "right");
            host.Run("ui.pane.select", "Games", "right");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, host.Status);
            Assert.That(host.Error, Does.Contain("Games: a folder can only be copied to a folder on this computer"));
        }

        [AvaloniaTest]
        public void NothingIsCopiedIn_AndTheArchiveStaysTheSame()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.CopyInIsRefused(NewArchive(host));
        }

        private static string NewArchive(MainWindowTestHost host)
        {
            string path = Path.Combine(host.Folder, "Games.zip");
            using ZipArchive zip = new ZipArchive(new FileStream(path, FileMode.Create), ZipArchiveMode.Create);
            Add(zip, "Elite/readme.txt", Encoding.ASCII.GetBytes("Right on, Commander!"));
            Add(zip, "Elite/one.sav", s_data);
            Add(zip, "data.bin", s_data);
            return path;
        }

        private static void Add(ZipArchive zip, string name, byte[] content)
        {
            using Stream entry = zip.CreateEntry(name).Open();
            entry.Write(content);
        }

        private static byte[] MakeData()
        {
            byte[] data = new byte[100_000];
            new Random(7).NextBytes(data);
            return data;
        }
    }
}
