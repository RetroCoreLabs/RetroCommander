//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// The animated pictures for the README: one short tour of the main window per filesystem - a Norsk
// Data SINTRAN disc, a TIKI-100 hard disk, PC-DOS disks, UNIX V7, Berkeley FFS, OS-9 and Commodore
// disks with their directory art. Each tour writes numbered frames to RC_SCREENSHOT_DIR/<tour>/;
// src/eng/make-showcase-pictures.ps1 turns each folder into one GIF.
//
// The disk images are real ones, from the showcase folder of the personal test-image collection
// (RETROIO_TEST_IMAGES/showcase, the same variable the CP/M tests read). They are copied to a
// temporary folder named "Retro Disks" first, because mounting can write; the collection is never
// changed. Explicit: run by name with both variables set.

using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroFrame.Avalonia.Themes;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    [Explicit("writes the showcase GIF frames; run by name with RC_SCREENSHOT_DIR and RETROIO_TEST_IMAGES set")]
    public class ShowcaseTours
    {
        private string _root = string.Empty;
        private string _disks = string.Empty;
        private string _out = string.Empty;
        private int _frame;
        private string _tour = string.Empty;
        private string _showcase = string.Empty;
        private readonly System.Collections.Generic.List<MainWindow> _windows = new System.Collections.Generic.List<MainWindow>();

        [SetUp]
        public void MakeFolder()
        {
            string? dir = Environment.GetEnvironmentVariable("RC_SCREENSHOT_DIR");
            string? images = Environment.GetEnvironmentVariable("RETROIO_TEST_IMAGES");
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(images))
            {
                Assert.Ignore("RC_SCREENSHOT_DIR and RETROIO_TEST_IMAGES must both be set");
            }
            string showcase = Path.Combine(images!, "showcase");
            _showcase = showcase;
            Assert.That(Directory.Exists(showcase), Is.True, showcase + " holds the showcase disk images");

            // Named for the picture: the right pane shows this path. Removed first when a stopped
            // run left it.
            // One folder per tour, so a disk one tour leaves open cannot stop the next.
            _root = Path.Combine(Path.GetTempPath(), "RetroCommander Tour " + TestContext.CurrentContext.Test.Name);
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
            _disks = Path.Combine(_root, "Retro Disks");
            Directory.CreateDirectory(_disks);
            string[] files = Directory.GetFiles(showcase);
            for (int i = 0; i < files.Length; i++)
                File.Copy(files[i], Path.Combine(_disks, Path.GetFileName(files[i])));
            _out = dir!;
            ThemeManager.Instance.Apply("RetroDark", persist: false);
        }

        [TearDown]
        public void RemoveFolder()
        {
            // Every window is closed, also after a failed step, so no disk file stays open.
            for (int i = 0; i < _windows.Count; i++)
                _windows[i].Close();
            _windows.Clear();
            Dispatcher.UIThread.RunJobs();
            // A disk that was still opening when its window closed lets go of its file a moment
            // later; retry briefly, then fail loudly.
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            while (_root.Length > 0 && Directory.Exists(_root))
            {
                try
                {
                    Directory.Delete(_root, recursive: true);
                }
                catch (IOException) when (clock.Elapsed < TimeSpan.FromSeconds(10))
                {
                    Dispatcher.UIThread.RunJobs();
                    System.Threading.Thread.Sleep(50);
                }
            }
        }

        [AvaloniaTest]
        public void Sintran()
        {
            MainWindow w = Start("sintran", "ND-100 SINTRAN disc.img");
            Frame(w);
            Select(w, "SYSTEM");
            Frame(w);
            Enter(w, "SYSTEM");
            Frame(w);
            ScrollTo(w, 0.35);
            Frame(w);
            ScrollTo(w, 0.7);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            Up(w);
            Select(w, "NOTIS");
            Frame(w);
            Enter(w, "NOTIS");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            w.Close();
        }

        [AvaloniaTest]
        public void Tiki()
        {
            // CP/M keeps up to 16 user areas on one disk; RetroCommander shows user 0's files at the
            // top and every other user area as a folder (USER1 ... USER15).
            MainWindow w = Start("tiki", "TIKI-100 hard disk.dsk");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            Enter(w, "USER1");
            Frame(w);
            Up(w);
            Enter(w, "USER6");
            Frame(w);
            Up(w);
            Enter(w, "USER9");
            Frame(w);
            OpenOnRight(w, "TIKI-100 floppy.dsk");
            Frame(w);
            w.Close();
        }

        [AvaloniaTest]
        public void PcDos()
        {
            // The PC-XT hard disk (PC-XT hard disk.vhd) is not in this tour: the window cannot open a
            // partitioned hard disk yet (BUGS.md), though retrocommander-cli opens it with --partition 0.
            MainWindow w = Start("pc", "IBM PC-DOS 3.30.img");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            OpenOnRight(w, "TIKI-100 floppy.dsk");
            Frame(w);
            w.Close();
        }

        [AvaloniaTest]
        public void UnixV7() => UnixTour("unix", "2.11BSD boot disk.img");

        [AvaloniaTest]
        public void BerkeleyFfs() => UnixTour("ffs", "SunOS 3.2 disk.img");

        private void UnixTour(string tour, string image)
        {
            MainWindow w = Start(tour, image);
            Frame(w);
            Enter(w, "bin");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            Up(w);
            Enter(w, "etc");
            Frame(w);
            Up(w);
            Enter(w, "dev");
            Frame(w);
            w.Close();
        }

        [AvaloniaTest]
        public void Os9()
        {
            MainWindow w = Start("os9", "NitrOS-9 CoCo 3.dsk");
            Frame(w);
            Enter(w, "CMDS");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            Up(w);
            Enter(w, "SYS");
            Frame(w);
            Up(w);
            Enter(w, "DEFS");
            Frame(w);
            w.Close();
        }

        [AvaloniaTest]
        public void Commodore()
        {
            string[] disks = { "DISK1592.d64", "DISK1694.d64", "ENERG2.d64", "lions_of_the_universe.d64", "aussiegames.d81", "clubhouse.d81" };
            _tour = "c64";
            _frame = 0;
            Directory.CreateDirectory(Path.Combine(_out, _tour));

            // The listing window draws names with the C64's own character ROM, which RetroCommander
            // does not ship; the showcase folder holds one (rom/characters.901225-01.bin). It is
            // set in memory only and put back after; the settings file is not written.
            string rom = Path.Combine(_showcase, "rom", "characters.901225-01.bin");
            Assert.That(File.Exists(rom), Is.True, rom);
            string? before = Themes.UiSettings.Instance.CharacterRomPath;
            Themes.UiSettings.Instance.CharacterRomPath = rom;
            try
            {
                for (int i = 0; i < disks.Length; i++)
                {
                    MainWindow w = Open(disks[i]);
                    Frame(w);
                    ListingFrame(w);
                    w.Close();
                }
            }
            finally
            {
                Themes.UiSettings.Instance.CharacterRomPath = before;
            }
        }

        // ---- the steps ----

        private MainWindow Start(string tour, string image)
        {
            _tour = tour;
            _frame = 0;
            Directory.CreateDirectory(Path.Combine(_out, tour));
            return Open(image);
        }

        private MainWindow Open(string image)
        {
            MainWindow w = new MainWindow(Path.Combine(_root, "test.log")) { StartupImagePath = Path.Combine(_disks, image) };
            _windows.Add(w);
            w.Width = 1280;
            w.Height = 760;
            w.Show();
            // A disc that shows its information first (NDFS) waits for Mount to be pressed.
            Assert.That(MainWindowTestHost.PollUntil(() => Answered(w) || Mounted(w, image) || HasError(w)), Is.True, image + ": " + w.Frame.StatusText + OpenWindows(w));
            Assert.That(MainWindowTestHost.PollUntil(() => Mounted(w, image) || HasError(w)), Is.True, image + ": " + w.Frame.StatusText + OpenWindows(w));
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, image + ": the error strip");
            MainWindowTestHost.PollUntil(() => w.LeftPanelFsType.Text != "Windows" && Rows(w, true) > 0);
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "right" });
            MainWindowTestHost.PollUntil(() => Rows(w, false) > 3);
            w.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            return w;
        }

        // The titles and texts of the windows open over the main window, for a failure message.
        private static string OpenWindows(MainWindow w)
        {
            string state = w.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty;
            int at = state.IndexOf("\"openWindows\"", StringComparison.Ordinal);
            return at < 0 ? string.Empty : " | " + state.Substring(at, Math.Min(1500, state.Length - at));
        }

        private static bool Mounted(MainWindow w, string image) => (w.Frame.StatusText ?? string.Empty).Contains("Mounted " + image);

        private static bool HasError(MainWindow w) => (w.Frame.ErrorMessage ?? string.Empty).Length > 0;

        // Presses Mount on the window that asks before mounting: the NDFS disk information, or the
        // Mount window with the detection results (shown when more than one filesystem matches).
        private static bool Answered(MainWindow w)
        {
            string state = w.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty;
            if (!state.Contains("NDFS Disk Information") && !state.Contains("Detection Results"))
                return false;
            w.Commands["ui.dialog.answer"].Invoke(new[] { "Mount" });
            return true;
        }

        private static void Select(MainWindow w, string name)
        {
            w.Commands["ui.pane.select"].Invoke(new[] { name, "left" });
            w.LeftPanel.ScrollIntoView(w.LeftPanel.SelectedItem, null);
            Settle();
        }

        private static void Enter(MainWindow w, string name)
        {
            string before = w.LeftPanelPath.Text ?? string.Empty;
            Select(w, name);
            w.Commands["ui.pane.enter"].Invoke(new[] { "left" });
            Assert.That(MainWindowTestHost.PollUntil(() => (w.LeftPanelPath.Text ?? string.Empty) != before && Rows(w, true) > 0), Is.True, "into " + name);
            Settle();
        }

        private static void Up(MainWindow w)
        {
            string before = w.LeftPanelPath.Text ?? string.Empty;
            w.Commands["ui.pane.up"].Invoke(new[] { "left" });
            Assert.That(MainWindowTestHost.PollUntil(() => (w.LeftPanelPath.Text ?? string.Empty) != before), Is.True, "up from " + before);
            Settle();
        }

        // Selects the row at that fraction of the list and scrolls it into view.
        private static void ScrollTo(MainWindow w, double fraction)
        {
            System.Collections.IList? rows = w.LeftPanel.ItemsSource as System.Collections.IList;
            Assert.That(rows, Is.Not.Null);
            int index = (int)Math.Round((rows!.Count - 1) * fraction);
            w.LeftPanel.SelectedItem = rows[index];
            w.LeftPanel.ScrollIntoView(rows[index], null);
            Settle();
        }

        // Opens a second image of the showcase in the right pane, from the folder listed there.
        private static void OpenOnRight(MainWindow w, string image)
        {
            w.Commands["ui.pane.select"].Invoke(new[] { image, "right" });
            w.Commands["ui.pane.enter"].Invoke(new[] { "right" });
            Assert.That(MainWindowTestHost.PollUntil(() => Answered(w) || w.RightPanelFsType.Text != "Windows" || HasError(w)), Is.True, image + " asks or opens: " + w.Frame.StatusText + OpenWindows(w));
            Assert.That(MainWindowTestHost.PollUntil(() => w.RightPanelFsType.Text != "Windows" || HasError(w)), Is.True, image + " in the right pane: " + w.Frame.StatusText + OpenWindows(w));
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, image + ": the error strip");
            MainWindowTestHost.PollUntil(() => Rows(w, false) > 0);
            Settle();
        }

        private void ListingFrame(MainWindow w)
        {
            w.Commands["ui.disk.listing"].Invoke(new[] { "left" });
            DirectoryListingWindow? listing = null;
            MainWindowTestHost.PollUntil(() => (listing = FindListing(w)) != null || HasError(w));
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, "the listing window");
            Assert.That(listing, Is.Not.Null, "the listing window opened");
            Settle();
            SaveDrawing(listing!);
            listing!.Close();
            Settle();
        }

        // The whole listing window, with the row that shows the character ROM's full path hidden: that
        // path names the user's own folders. Nothing else about the window changes.
        private void SaveDrawing(DirectoryListingWindow listing)
        {
            ((Control)listing.RomPathText.Parent!).IsVisible = false;
            Settle();
            Save(listing);
        }

        private static DirectoryListingWindow? FindListing(MainWindow w)
        {
            for (int i = 0; i < w.OwnedWindows.Count; i++)
            {
                if (w.OwnedWindows[i] is DirectoryListingWindow listing)
                    return listing;
            }
            return null;
        }

        private static int Rows(MainWindow w, bool left) => (left ? w.LeftPanel : w.RightPanel).ItemsSource is System.Collections.IList list ? list.Count : 0;

        private void Frame(Window w) => Save(w);

        private void Save(TopLevel top)
        {
            Settle();
            _frame++;
            using var picture = top.CaptureRenderedFrame();
            Assert.That(picture, Is.Not.Null);
            picture!.Save(Path.Combine(_out, _tour, _frame.ToString("00") + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }

        private static void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
