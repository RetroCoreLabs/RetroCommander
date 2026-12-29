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
