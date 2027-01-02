//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// The pictures of the README's front page, in a smaller window than the tours so that the text can be
// read at the width GitHub shows: several disks one after another, a file copied from one machine's
// disk straight onto another's, and Commodore directory art. They use the steps, the disk images and
// the temporary folders of ShowcaseTours. Each writes frames to RC_SCREENSHOT_DIR/front-<name>/;
// src/eng/make_front_page_pictures.py puts the window frame round them and makes the GIFs.

using System;
using System.IO;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Providers;

namespace RetroCommander.Desktop.Tests
{
    public partial class ShowcaseTours
    {
        // Disks of four machines, one after another in the same window, then a file copied out.
        [AvaloniaTest]
        public void FrontPageDemo()
        {
            WithCharacterRom(() =>
            {
                MainWindow w = FrontWindow("front-demo");
                OpenInPane(w, "DISK1592.d64", left: true);
                Frame(w);
                BackToFolder(w);
                OpenInPane(w, "ND-100 SINTRAN disc.img", left: true);
                Enter(w, "NOTIS");
                Frame(w);
                BackToFolder(w);
                OpenInPane(w, "SunOS 3.2 disk.img", left: true);
                Enter(w, "bin");
                Frame(w);
                BackToFolder(w);
                OpenInPane(w, "TIKI-100 hard disk.dsk", left: true);
                Frame(w);
                CopyOutAndIn(w, copyIn: false);
                w.Close();
            });
        }

        // A file from a TIKI-100 CP/M floppy copied straight onto a Norsk Data SINTRAN disc.
        [AvaloniaTest]
        public void FrontPageDiskToDisk()
        {
            MainWindow w = FrontWindow("front-copy");
            OpenInPane(w, "TIKI-100 floppy.dsk", left: true);
            OpenInPane(w, "ND-100 SINTRAN disc.img", left: false);
            w.Commands["ui.pane.select"].Invoke(new[] { "FLOPPY-USER", "right" });
            Settle();
            string before = w.RightPanelPath.Text ?? string.Empty;
            w.Commands["ui.pane.enter"].Invoke(new[] { "right" });
            Assert.That(MainWindowTestHost.PollUntil(() => (w.RightPanelPath.Text ?? string.Empty) != before), Is.True, "into FLOPPY-USER");
            Settle();
            w.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            Frame(w);
            string[] files = { "BJELKER.COM", "KOPI.COM" };
            for (int i = 0; i < files.Length; i++)
            {
                Select(w, files[i]);
                Frame(w);
                int rows = Rows(w, false);
                w.Commands["ui.file.copy"].Invoke(Array.Empty<string>());
                AnswerCopyWindow(w, () => Rows(w, false) > rows);
                Assert.That(MainWindowTestHost.PollUntil(() => Rows(w, false) > rows || HasError(w)), Is.True, files[i] + " copied: " + w.Frame.StatusText);
                Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, files[i] + ": the error strip");
                Frame(w);
            }
            w.Close();
        }

        // The directories of three Commodore disks as the machine itself draws them.
        [AvaloniaTest]
        public void FrontPageDirectoryArt()
        {
            WithCharacterRom(() =>
            {
                string[] disks = { "DISK1592.d64", "DISK1694.d64", "lions_of_the_universe.d64" };
                MainWindow w = FrontWindow("front-art");
                for (int i = 0; i < disks.Length; i++)
                {
                    if (i > 0)
                        BackToFolder(w);
                    OpenInPane(w, disks[i], left: true);
                    ListingFrame(w);
                }
                w.Close();
            });
        }

        // A window of 1120 by 630 with the side panel hidden and both panes in the folder of disks.
        private MainWindow FrontWindow(string tour)
        {
            _tour = tour;
            _frame = 0;
            Directory.CreateDirectory(Path.Combine(_out, tour));
            MainWindow w = new MainWindow(Path.Combine(_root, "test.log"));
            _windows.Add(w);
            w.Width = 1120;
            w.Height = 630;
            w.Show();
            w.Commands["ui.sidepanel.set"].Invoke(new[] { "hidden" });
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "left" });
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "right" });
            Assert.That(MainWindowTestHost.PollUntil(() => Rows(w, true) > 3 && Rows(w, false) > 3), Is.True, "both panes list the disks");
            w.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            Settle();
            return w;
        }

        private void BackToFolder(MainWindow w)
        {
            w.Commands["ui.pane.goto"].Invoke(new[] { _disks, "left" });
            Assert.That(MainWindowTestHost.PollUntil(() => w.LeftPanelFsType.Text == NativeFileSystemPanel.SystemName && Rows(w, true) > 3), Is.True, "back in the folder of disks");
            w.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            Settle();
        }

        // Commodore names are drawn with the machine's own character ROM, which RetroCommander does not
        // ship; the showcase folder holds one. Set in memory only, and put back after.
        private void WithCharacterRom(Action tour)
        {
            string rom = Path.Combine(_showcase, "rom", "characters.901225-01.bin");
            Assert.That(File.Exists(rom), Is.True, rom);
            string? before = Themes.UiSettings.Instance.CharacterRomPath;
            Themes.UiSettings.Instance.CharacterRomPath = rom;
            try
            {
                tour();
            }
            finally
            {
                Themes.UiSettings.Instance.CharacterRomPath = before;
            }
        }
    }
}
