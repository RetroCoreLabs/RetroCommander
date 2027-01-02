//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// The pictures for the README and the documentation: the main window with a Commodore 64 disk full
// of programs, a Norsk Data SINTRAN disc, the New image window and the Open window with saved
// server connections, each in a light and a dark theme. Explicit: run by name with
// RC_SCREENSHOT_DIR set. Everything it makes (disk images, saved connections) lives in a temporary
// folder of its own and is deleted at the end; the user's settings are never touched.
//
// It also writes numbered frames (gif-NN.png) of a short tour for the animated picture at the top
// of the README; src/eng/make-showcase-pictures.ps1 runs this test and turns them into one GIF with ffmpeg.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroFrame.Avalonia.Themes;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;
using RetroIO.Storage.Formats;
using RetroIO.Storage.Formats.Drivers;
using RetroIO.Storage.Ndfs.Creation;
using RetroIO.Storage.Ndfs.Drivers;
using RetroIO.Storage.Ndfs.FileSystems;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    [Explicit("writes the showcase PNG pictures; run by name with RC_SCREENSHOT_DIR set")]
    public class ShowcaseScreenshots
    {
        // Program names as they might be found on a real C64 games disk (made-up titles).
        private static readonly string[] s_c64Files =
        {
            "LOADER", "SPACE RAIDERS", "CAVE DIVER", "STAR FIGHTER", "MOON BUGGY 64", "PUZZLE BOX",
            "HIGHSCORES", "SID TUNES", "INTRO DEMO", "README",
        };

        private string _root = string.Empty;
        private string _disks = string.Empty;
        private int _gifFrame;

        [SetUp]
        public void MakeFolder()
        {
            // The folder the right pane shows is named for the picture, and so is its parent, because
            // the pane's path is in the picture. It is this test's own folder: one left by a run that
            // was stopped is removed first.
            _root = Path.Combine(Path.GetTempPath(), "RetroCommander Showcase");
            if (Directory.Exists(_root))
                SharedFileRetry.DeleteFolder(_root);
            _disks = Path.Combine(_root, "Retro Disks");
            Directory.CreateDirectory(_disks);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_root))
                SharedFileRetry.DeleteFolder(_root);
        }

        [AvaloniaTest]
        public void Capture()
        {
            string? dir = Environment.GetEnvironmentVariable("RC_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir))
            {
                Assert.Ignore("RC_SCREENSHOT_DIR is not set");
                return;
            }
            Directory.CreateDirectory(dir);

            string c64 = MakeC64Disk(Path.Combine(_disks, "Games 1.d64"));
            string nd = MakeNdfsDisc(Path.Combine(_disks, "SINTRAN Utilities.img"));
            CbmImageFactory.CreateBlankFile(CbmDiskType.D64, Path.Combine(_disks, "Blank.d64"), "BLANK", "00");
            File.WriteAllText(Path.Combine(_disks, "notes.txt"), "Disk images for RetroCommander.\r\n");

            ThemeMode mode = ThemeManager.Instance.Mode;
            string light = ThemeManager.Instance.LightThemeId;
            string dark = ThemeManager.Instance.DarkThemeId;
            try
            {
                string[] themes = { "RetroDark", "Light" };
                string[] names = { "dark", "light" };
                for (int t = 0; t < themes.Length; t++)
                {
                    ThemeManager.Instance.Apply(themes[t], persist: false);
                    bool gif = t == 0;
                    MainWindowShots(dir, names[t], c64, gif);
                    MainWindowShots(dir, names[t], nd, gif: false, ndfs: true);
                    NewImageShot(dir, names[t]);
                    OpenWindowShot(dir, names[t]);
                }
            }
            finally
            {
                // Tests never touch the user's settings: nothing here is saved.
                ThemeManager.Instance.SetTheme(light, persist: false);
                ThemeManager.Instance.SetTheme(dark, persist: false);
                ThemeManager.Instance.SetMode(mode, persist: false);
            }
        }

        private static string MakeC64Disk(string path)
        {
            CbmImageFactory.CreateBlankFile(CbmDiskType.D64, path, "GAMES 1", "64");
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
            CommodoreDiskDriver driver = new CommodoreDiskDriver();
            driver.Mount(stream, readOnly: false);
            for (int i = 0; i < s_c64Files.Length; i++)
            {
                // Sizes differ so the size column looks like a real disk.
                byte[] body = new byte[254 * (3 + (i * 7 % 23))];
                for (int b = 0; b < body.Length; b++)
                    body[b] = (byte)(b * 31 + i);
                driver.WriteFile(s_c64Files[i], body);
            }
            driver.Dispose();
            return path;
        }

        private static string MakeNdfsDisc(string path)
        {
            NdfsImageCreator.CreateImageFromTemplate(path, NdfsImageTemplate.Floppy360KB, directoryName: "UTILITIES", bootLoaderType: NdfsBootLoaderType.Floppy);
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
            NdfsDriver driver = new NdfsDriver();
            driver.Mount(stream, readOnly: false);
            INdfsFileSystem fs = driver.GetFileSystem()!;
            driver.CreateDirectory("/UTILITY");
            driver.CreateDirectory("/RONNY");
            string[] files = { "UTILITY/BACKUP-SYSTEM:PROG", "UTILITY/LOOK-FILE:PROG", "UTILITY/COPY-FILE:PROG", "UTILITY/README:SYMB", "RONNY/HELLO:PLNC", "RONNY/GREETER:PROG", "RONNY/MENU:PLNC", "RONNY/NOTES:SYMB" };
            for (int i = 0; i < files.Length; i++)
                fs.WriteFile(files[i], Encoding.ASCII.GetBytes(new string('*', 300 + i * 900) + "\r\n"));
            driver.Dispose();
            return path;
        }

        private void MainWindowShots(string dir, string theme, string image, bool gif, bool ndfs = false)
        {
            MainWindow window = new MainWindow(Path.Combine(_root, "test.log")) { StartupImagePath = image };
            window.Width = 1280;
            window.Height = 760;
            window.Show();
            // The image opens in the left pane at start (after the pane has first listed the home
            // folder); wait for the status line to name it, then for its rows.
            // An NDFS disc first shows its disk information and waits for Mount to be pressed.
            MainWindowTestHost.PollUntil(() => Answered(window) || (window.Frame.StatusText ?? string.Empty).Contains("Mounted " + Path.GetFileName(image)) || (window.Frame.ErrorMessage ?? string.Empty).Length > 0);
            MainWindowTestHost.PollUntil(() => (window.Frame.StatusText ?? string.Empty).Contains("Mounted " + Path.GetFileName(image)) || (window.Frame.ErrorMessage ?? string.Empty).Length > 0);
            MainWindowTestHost.PollUntil(() => window.LeftPanelFsType.Text != NativeFileSystemPanel.SystemName && LeftRows(window) >= 2);

            // A picture must show the made-up disk, never one of the user's real folders, which is
            // what the left pane falls back to when the image does not open.
            Assert.That(window.Frame.ErrorMessage ?? string.Empty, Is.Empty, "the error strip");
            Assert.That(window.Frame.StatusText, Does.Contain(Path.GetFileName(image)), "the status line");
            window.Commands["ui.pane.goto"].Invoke(new[] { _disks, "right" });
            MainWindowTestHost.PollUntil(() => RightRows(window) >= 4);
            string prefix = ndfs ? "ndfs" : "c64";

            if (ndfs)
            {
                // Into the RONNY user's files.
                window.Commands["ui.pane.select"].Invoke(new[] { "RONNY", "left" });
                Settle();
                Save(window, Path.Combine(dir, prefix + "-users-" + theme + ".png"));
                window.Commands["ui.pane.enter"].Invoke(new[] { "left" });
                MainWindowTestHost.PollUntil(() => LeftRows(window) >= 3);
                Save(window, Path.Combine(dir, prefix + "-" + theme + ".png"));
                window.Close();
                return;
            }

            window.Commands["ui.pane.select"].Invoke(new[] { "SPACE RAIDERS\nCAVE DIVER\nSID TUNES", "left" });
            Settle();
            Save(window, Path.Combine(dir, prefix + "-" + theme + ".png"));

            if (gif)
            {
                // The tour: the disk, three programs chosen, copied to the folder, then the folder.
                window.Commands["ui.pane.select"].Invoke(new[] { "LOADER", "left" });
                Settle();
                GifFrame(dir, window);
                window.Commands["ui.pane.select"].Invoke(new[] { "SPACE RAIDERS", "left" });
                Settle();
                GifFrame(dir, window);
                window.Commands["ui.pane.select"].Invoke(new[] { "SPACE RAIDERS\nCAVE DIVER", "left" });
                Settle();
                GifFrame(dir, window);
                window.Commands["ui.pane.select"].Invoke(new[] { "SPACE RAIDERS\nCAVE DIVER\nSID TUNES", "left" });
                Settle();
                GifFrame(dir, window);
                window.RunCommand("ui.file.copy");
                MainWindowTestHost.PollUntil(() => RightRows(window) >= 8);
                GifFrame(dir, window);
                // The copies are named by the copy itself; pick them from what the pane lists.
                window.Commands["ui.pane.select"].Invoke(new[] { CopiedNames(window), "right" });
                Settle();
                GifFrame(dir, window);
            }

            window.Close();
        }

        private void GifFrame(string dir, Window window)
        {
            _gifFrame++;
            Save(window, Path.Combine(dir, "gif-" + _gifFrame.ToString("00") + ".png"));
        }

        private static void NewImageShot(string dir, string theme)
        {
            NewImageDialog dialog = new NewImageDialog();
            dialog.Show();
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Layout.Id != "ndfs-sintran-disc-75mb")
                    continue;
                dialog.SelectMachine(all[i].Layout.Machine);
                Dispatcher.UIThread.RunJobs();
                dialog.SelectDisk(all[i].Layout.Id);
                dialog.OutputPath.Text = Path.Combine("Retro Disks", "SINTRAN" + all[i].Layout.Extension);
            }
            Settle();
            Save(dialog, Path.Combine(dir, "new-image-" + theme + ".png"));
            dialog.Close();
        }

        private void OpenWindowShot(string dir, string theme)
        {
            string store = Path.Combine(_root, "saved-" + theme);
            Directory.CreateDirectory(store);
            FileSourceConnections kinds = new FileSourceConnections();
            SavedConnectionStore saved = new SavedConnectionStore(Path.Combine(store, "connections.json"));
            Keep(saved, kinds, "sftp", "Linux box (SFTP)", "retro.example.org", "commodore");
            Keep(saved, kinds, "ftp", "Amiga archive (FTP)", "ftp.example.org", "anonymous");
            Keep(saved, kinds, "tnfs", "Atari TNFS server", "tnfs.example.org", null);
            Keep(saved, kinds, "cosmos", "ND-100 D100 (COSMOS)", "D100", null);

            MountDialog dialog = new MountDialog(kinds, new SharedSettingsStore(Path.Combine(store, "shared-settings.json")), saved);
            dialog.Show();
            dialog.SelectSaved("Linux box (SFTP)");
            Settle();
            Save(dialog, Path.Combine(dir, "open-" + theme + ".png"));
            dialog.Close();
        }

        // Saves a connection with the kind's own settings filled where their id names a host,
        // machine or user; the ids come from RetroIO, so nothing about a kind is assumed here.
        private static void Keep(SavedConnectionStore saved, FileSourceConnections kinds, string kindId, string name, string host, string? user)
        {
            IFileSourceKind kind = kinds.Find(kindId) ?? throw new AssertionException("RetroIO has no kind " + kindId);
            Dictionary<string, string> values = new Dictionary<string, string>();
            for (int i = 0; i < kind.ConnectionOptions.Count; i++)
            {
                OptionDescription d = kind.ConnectionOptions[i];
                string id = d.Id.ToLowerInvariant();
                if (d.Secret)
                    continue;
                if (id == "host" || id == "machine" || id == "server")
                    values[d.Id] = host;
                else if (user != null && id == "user")
                    values[d.Id] = user;
            }
            saved.Save(kind, name, values, keepSecrets: false);
        }

        // Presses Mount on the NDFS disk information window when it is the one open.
        private static bool Answered(MainWindow window)
        {
            string state = window.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty;
            if (!state.Contains("NDFS Disk Information"))
                return false;
            window.Commands["ui.dialog.answer"].Invoke(new[] { "Mount" });
            return true;
        }

        private static int LeftRows(MainWindow window) => Count(window.Commands["ui.pane.read"].Invoke(new[] { "left" }));

        private static int RightRows(MainWindow window) => Count(window.Commands["ui.pane.read"].Invoke(new[] { "right" }));

        private static string CopiedNames(MainWindow window)
        {
            System.Text.Json.Nodes.JsonArray rows = (System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(window.Commands["ui.pane.read"].Invoke(new[] { "right" })!)!;
            StringBuilder names = new StringBuilder();
            for (int i = 0; i < rows.Count; i++)
            {
                string name = (string)rows[i]!["name"]!;
                if (name.StartsWith("SPACE", StringComparison.OrdinalIgnoreCase) || name.StartsWith("CAVE", StringComparison.OrdinalIgnoreCase) || name.StartsWith("SID", StringComparison.OrdinalIgnoreCase))
                    names.Append(names.Length > 0 ? "\n" : string.Empty).Append(name);
            }
            return names.ToString();
        }

        private static int Count(string? rows)
        {
            if (string.IsNullOrEmpty(rows))
                return 0;
            int n = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == '{')
                    n++;
            }
            return n;
        }

        private static void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        private static void Save(TopLevel top, string file)
        {
            Settle();
            using var frame = top.CaptureRenderedFrame();
            Assert.That(frame, Is.Not.Null);
            frame!.Save(file, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }
    }
}
