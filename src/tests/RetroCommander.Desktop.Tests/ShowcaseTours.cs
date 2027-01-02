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
// The disk images are real ones, from the showcase folder of a collection that does not come with the code
// (RETROIO_TEST_IMAGES/showcase, the same variable the CP/M tests read). They are copied to a
// temporary folder named "Retro Disks" first, because mounting can write; the collection is never
// changed. Explicit: run by name with both variables set.

using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroFrame.Avalonia.Themes;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    [Explicit("writes the showcase GIF frames; run by name with RC_SCREENSHOT_DIR and RETROIO_TEST_IMAGES set")]
    public partial class ShowcaseTours
    {
        private string _root = string.Empty;
        private string _disks = string.Empty;
        private string _copies = string.Empty;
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
                SharedFileRetry.DeleteFolder(_root);
            _disks = Path.Combine(_root, "Retro Disks");
            Directory.CreateDirectory(_disks);
            string[] files = Directory.GetFiles(showcase);
            for (int i = 0; i < files.Length; i++)
                File.Copy(files[i], Path.Combine(_disks, Path.GetFileName(files[i])));
            // The folder on the PC that the tours copy into and out of: empty but for one small text
            // file to copy onto a disk. It lives in this tour's own temporary folder, which the
            // tear-down deletes, so nothing a tour copies is left behind.
            _copies = Path.Combine(_disks, "Copied files");
            Directory.CreateDirectory(_copies);
            File.WriteAllText(Path.Combine(_copies, "HELLO.TXT"), "HELLO FROM THE PC\r\n");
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
                    SharedFileRetry.DeleteFolder(_root);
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
            CopyOutAndIn(w, copyIn: true);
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
            CopyOutAndIn(w, copyIn: true);
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "right" });
            MainWindowTestHost.PollUntil(() => Rows(w, false) > 3);
            OpenOnRight(w, "TIKI-100 floppy.dsk");
            Frame(w);
            w.Close();
        }

        [AvaloniaTest]
        public void PcAtHardDisk()
        {
            // A PC/AT hard disk with MS-DOS 6.22 and Windows 3.11 (FAT16 in the first partition),
            // from RetroCore's PC/AT machine; the Mount window's partition choice is in the GIF.
            MainWindow w = Start("pc-at", "PC-AT hard disk.img");
            Frame(w);
            Enter(w, "DOS");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            Up(w);
            Enter(w, "WINDOWS");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            Up(w);
            Frame(w);
            CopyOutAndIn(w, copyIn: true);
            w.Close();
        }

        [AvaloniaTest]
        public void PcHardDisk()
        {
            // A PC hard disk has a partition table in front of its FAT: the Mount window shows the
            // partition choice (its frame is saved), and the first partition is opened.
            MainWindow w = Start("pc-xt", "PC-XT hard disk.vhd");
            Frame(w);
            Enter(w, "TEMPO~10");
            Frame(w);
            Up(w);
            Enter(w, "FSEVEN~9");
            Frame(w);
            Up(w);
            Frame(w);
            CopyOutAndIn(w, copyIn: true);
            w.Close();
        }

        [AvaloniaTest]
        public void PcDos()
        {
            MainWindow w = Start("pc", "IBM PC-DOS 3.30.img");
            Frame(w);
            ScrollTo(w, 0.5);
            Frame(w);
            ScrollTo(w, 1.0);
            Frame(w);
            CopyOutAndIn(w, copyIn: true);
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "right" });
            MainWindowTestHost.PollUntil(() => Rows(w, false) > 3);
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
            Up(w);
            Enter(w, "bin");
            // These disks are read here, not written: a file is copied out only.
            CopyOutAndIn(w, copyIn: false);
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
            CopyOutAndIn(w, copyIn: true);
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
                // One window: each disk is opened from the folder in turn, shown in the pane (the
                // names drawn from the ROM there too) and then in the listing window.
                MainWindow w = Open(disks[0]);
                Frame(w);
                ListingFrame(w);
                CopyOutAndIn(w, copyIn: true);
                w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "right" });
                for (int i = 1; i < disks.Length; i++)
                {
                    w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "left" });
                    MainWindowTestHost.PollUntil(() => w.LeftPanelFsType.Text == NativeFileSystemPanel.SystemName && Rows(w, true) > 3);
                    OpenInPane(w, disks[i], left: true);
                    Frame(w);
                    ListingFrame(w);
                }
                w.Close();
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

        // Starts the way a user does: both panes in the folder of disk images, the image picked in
        // the left pane and opened there (with the window that asks first, if the disk has one).
        // Each step is a frame, so the GIF shows the opening before the walk through the disk.
        private MainWindow Open(string image)
        {
            MainWindow w = new MainWindow(Path.Combine(_root, "test.log"));
            _windows.Add(w);
            w.Width = 1280;
            w.Height = 760;
            w.Show();
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "left" });
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "right" });
            MainWindowTestHost.PollUntil(() => Rows(w, true) > 3 && Rows(w, false) > 3);
            w.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            Frame(w);
            OpenInPane(w, image, left: true);
            return w;
        }

        // Picks the image in a pane (a frame), opens it with Enter, and saves a frame of the window
        // that asks before mounting (NDFS disk information, or the detection results) before pressing
        // its Mount.
        private void OpenInPane(MainWindow w, string image, bool left)
        {
            string side = left ? "left" : "right";
            w.Commands["ui.pane.select"].Invoke(new[] { image, side });
            Frame(w);
            w.Commands["ui.pane.enter"].Invoke(new[] { side });
            TextBlock fs = left ? w.LeftPanelFsType : w.RightPanelFsType;
            Assert.That(MainWindowTestHost.PollUntil(() => Asks(w) || fs.Text != NativeFileSystemPanel.SystemName || HasError(w)), Is.True, image + " asks or opens: " + w.Frame.StatusText + OpenWindows(w));
            if (Asks(w))
            {
                Window? asking = AskingWindow(w);
                if (asking != null)
                {
                    // The partition search starts 100 ms after the window opens; give it up to two
                    // seconds so a partitioned disk's frame shows its partition picked.
                    TextBlock? address = asking.FindControl<TextBlock>("UrnPreviewText");
                    WaitBriefly(() => address == null || (address.Text ?? string.Empty).Contains('#'), 20000);
                    Save(asking);
                }
                Assert.That(Answered(w), Is.True, image + ": Mount pressed");
            }
            Assert.That(MainWindowTestHost.PollUntil(() => fs.Text != NativeFileSystemPanel.SystemName || HasError(w)), Is.True, image + " in the " + side + " pane: " + w.Frame.StatusText + OpenWindows(w));
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, image + ": the error strip");
            MainWindowTestHost.PollUntil(() => Rows(w, left) > 0);
            Settle();
        }

        private static void WaitBriefly(MainWindowTestHost.UiCondition condition, int milliseconds)
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < milliseconds)
            {
                Dispatcher.UIThread.RunJobs();
                if (condition())
                    return;
                System.Threading.Thread.Sleep(10);
            }
        }

        private static bool Asks(MainWindow w)
        {
            string state = w.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty;
            return state.Contains("NDFS Disk Information") || state.Contains("Detection Results");
        }

        // The window open over the main window that asks before mounting.
        private static Window? AskingWindow(MainWindow w)
        {
            for (int i = w.OwnedWindows.Count - 1; i >= 0; i--)
            {
                if (w.OwnedWindows[i] is not DirectoryListingWindow)
                    return w.OwnedWindows[i];
            }
            return null;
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
        private void OpenOnRight(MainWindow w, string image) => OpenInPane(w, image, left: false);

        // Shows copying both ways. The right pane goes into "Copied files" (a folder on the PC); the
        // first file of the left pane is picked and copied there with F5. With copyIn, HELLO.TXT is
        // then picked on the right and copied onto the disk. A frame at every step.
        private void CopyOutAndIn(MainWindow w, bool copyIn)
        {
            w.Commands["ui.pane.select"].Invoke(new[] { "Copied files", "right" });
            w.Commands["ui.pane.enter"].Invoke(new[] { "right" });
            Assert.That(MainWindowTestHost.PollUntil(() => Rows(w, false) == 2), Is.True, "the right pane shows Copied files (the up row and HELLO.TXT)");

            string name = FirstFile(w);
            int rightBefore = Rows(w, false);
            w.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            w.Commands["ui.pane.select"].Invoke(new[] { name, "left" });
            Frame(w);
            w.Commands["ui.file.copy"].Invoke(Array.Empty<string>());
            // The name may change on the way (ND's NAME:TYPE becomes NAME.TYPE, a name the PC does
            // not allow is asked for), so the copy is found by the new rows it brings.
            AnswerCopyWindow(w, () => Rows(w, false) > rightBefore);
            Assert.That(MainWindowTestHost.PollUntil(() => Rows(w, false) > rightBefore || HasError(w)), Is.True, name + " copied out: " + w.Frame.StatusText
                + " | right pane: " + w.RightPanelPath.Text + " | in Copied files: " + string.Join(", ", Directory.GetFileSystemEntries(_copies))
                + " | in Retro Disks: " + string.Join(", ", Directory.GetFileSystemEntries(_disks)));
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, name + " copied out: the error strip");
            Frame(w);

            if (!copyIn)
                return;

            int before = Rows(w, true);
            w.Commands["ui.pane.activate"].Invoke(new[] { "right" });
            w.Commands["ui.pane.select"].Invoke(new[] { "HELLO.TXT", "right" });
            Frame(w);
            w.Commands["ui.file.copy"].Invoke(Array.Empty<string>());
            AnswerCopyWindow(w, () => Rows(w, true) == before + 1);
            Assert.That(MainWindowTestHost.PollUntil(() => Rows(w, true) == before + 1 || HasError(w)), Is.True, "HELLO.TXT copied onto the disk: " + w.Frame.StatusText);
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, "HELLO.TXT copied onto the disk: the error strip");
            Frame(w);
        }

        // A copy may ask first: out of a disk that keeps text with parity (ND) whether to strip it,
        // and for a name this computer does not allow, a new name (the suggestion is kept). Each
        // question's frame is saved and it is answered with Copy, the parity box left as it was so
        // the settings are not changed. Waits until a question is there or the copy is done.
        private void AnswerCopyWindow(MainWindow w, MainWindowTestHost.UiCondition done)
        {
            for (int round = 0; round < 4; round++)
            {
                MainWindowTestHost.PollUntil(() => AskingWindow(w) != null || done() || HasError(w));
                Window? asking = AskingWindow(w);
                if (asking == null)
                    return;
                Save(asking);
                w.Commands["ui.dialog.answer"].Invoke(new[] { "Copy" });
                Settle();
            }
        }

        // Whether a pane lists a row of that name. A file copied off a disk also brings its .xat
        // side file, so the copy is found by name, not by a row count.
        private static bool Lists(MainWindow w, bool left, string name)
        {
            if ((left ? w.LeftPanel : w.RightPanel).ItemsSource is not System.Collections.IList rows)
                return false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is FileEntryViewModel vm && vm.Entry != null && vm.Entry.Name == name)
                    return true;
            }
            return false;
        }

        // The name of the first file (not a folder, not the up row) in the left pane.
        private static string FirstFile(MainWindow w)
        {
            System.Collections.IList rows = (System.Collections.IList)w.LeftPanel.ItemsSource!;
            for (int i = 0; i < rows.Count; i++)
            {
                FileEntryViewModel vm = (FileEntryViewModel)rows[i]!;
                if (vm.IsFile && vm.Entry!.Size > 0)
                    return vm.Entry.Name;
            }
            Assert.Fail("the left pane has no file to copy");
            return string.Empty;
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
            List<(TextBlock Block, string Text)> changed = HideTempFolder(top);
            // A pane's path is a text box: the same shortening, for this one picture.
            MainWindow? main = top as MainWindow;
            string left = main?.LeftPanelPath.Text ?? string.Empty;
            string right = main?.RightPanelPath.Text ?? string.Empty;
            if (main != null)
            {
                string root = _root.TrimEnd('\\');
                main.LeftPanelPath.Text = Shortened(left, new[] { root });
                main.RightPanelPath.Text = Shortened(right, new[] { root });
            }
            Settle();
            _frame++;
            using var picture = top.CaptureRenderedFrame();
            Assert.That(picture, Is.Not.Null);
            picture!.Save(Path.Combine(_out, _tour, _frame.ToString("00") + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);

            // Put every text back: the Mount window reads its address from the text it shows.
            for (int i = 0; i < changed.Count; i++)
                changed[i].Block.Text = changed[i].Text;
            if (main != null)
            {
                main.LeftPanelPath.Text = left;
                main.RightPanelPath.Text = right;
            }
            Settle();
        }

        // The tours run in a folder under the user's temporary folder, whose path holds the user's
        // name. In the pictures (made for the public README) that part of any path a window shows is
        // replaced by "…", so "…\Retro Disks\PC-AT hard disk.img" is shown, for that one picture.
        // Returns the texts changed and what they were, to put back.
        private List<(TextBlock Block, string Text)> HideTempFolder(TopLevel top)
        {
            string[] prefixes =
            {
                _root.TrimEnd('\\'),
                _root.Replace('\\', '/').TrimEnd('/'),
            };
            List<(TextBlock Block, string Text)> changed = new List<(TextBlock Block, string Text)>();
            List<Avalonia.Visual> all = new List<Avalonia.Visual>(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(top));
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] is TextBlock t && t.Text != null)
                {
                    string shorter = Shortened(t.Text, prefixes);
                    if (shorter != t.Text)
                    {
                        changed.Add((t, t.Text));
                        t.Text = shorter;
                    }
                }
            }
            return changed;
        }

        private static string Shortened(string text, string[] prefixes)
        {
            for (int i = 0; i < prefixes.Length; i++)
            {
                int at = text.IndexOf(prefixes[i], StringComparison.OrdinalIgnoreCase);
                if (at >= 0)
                    text = text.Substring(0, at) + "…" + text.Substring(at + prefixes[i].Length);
            }
            // A URN puts three slashes before the drive: file:///…/Retro Disks/...
            return text;
        }

        private static void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
