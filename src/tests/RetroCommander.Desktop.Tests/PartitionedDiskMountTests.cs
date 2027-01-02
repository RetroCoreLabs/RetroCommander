//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// A PC hard disk has a partition table (MBR) in front of its FAT. Opened from a pane, the
    /// window asks which partition (the Mount window), and opens the first one by default; opened
    /// whole, the disk reads as a floppy-sized FAT and fails.
    /// </summary>
    [TestFixture]
    public class PartitionedDiskMountTests
    {
        [AvaloniaTest]
        public void APcAtHardDisk_OpensFromThePane_InItsFirstPartition() => OpenTheDisk(waitForThePartition: true);

        // Mount pressed the moment the Mount window shows, before its partition search has finished:
        // Mount waits for the search, so the first partition is still the one opened.
        [AvaloniaTest]
        public void MountPressedAtOnce_StillOpensTheFirstPartition() => OpenTheDisk(waitForThePartition: false);

        // The badge over a pane names the system the program runs on, not Windows on every computer; the side panel lists each
        // disk of this computer once, with a name of its own.
        [AvaloniaTest]
        public void AFolderOnThisComputer_ShowsItsSystem_AndEachDiskIsListedOnce()
        {
            string folder = Path.Combine(Path.GetTempPath(), "RetroCommander HostTests " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            MainWindow? w = null;
            try
            {
                File.WriteAllText(Path.Combine(folder, "a.txt"), "a");
                w = new MainWindow(Path.Combine(folder, "test.log"));
                w.Show();
                w.Commands["ui.pane.goto"].Invoke(new[] { folder, "left" });
                Assert.That(MainWindowTestHost.PollUntil(() => Rows(w) > 0), Is.True, "the folder is listed");

                string system = OperatingSystem.IsLinux() ? "Linux" : OperatingSystem.IsMacOS() ? "macOS" : "Windows";
                Assert.That(w.LeftPanelFsType.Text, Is.EqualTo(system));

                List<string> names = new List<string>();
                foreach (ViewModels.SidebarItemViewModel disk in w.NavigationSidebar.ViewModel.ThisPcSection.Items)
                    names.Add(disk.Name);
                Assert.That(names, Is.Not.Empty);
                Assert.That(names, Is.Unique);
                if (OperatingSystem.IsLinux())
                    Assert.That(names, Does.Contain("/"));
            }
            finally
            {
                w?.Close();
                Dispatcher.UIThread.RunJobs();
                MainWindowTestHost.PollUntil(() =>
                {
                    try { Directory.Delete(folder, true); return true; }
                    catch (IOException) { return false; }
                });
            }
        }

        private static void OpenTheDisk(bool waitForThePartition)
        {
            string folder = Path.Combine(Path.GetTempPath(), "RetroCommander PartitionTests " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            MainWindow? w = null;
            try
            {
                BlankImageChoice at = Find("pc-hd-at-20m");
                File.WriteAllBytes(Path.Combine(folder, "at.img"), at.Provider.CreateBlank(at.Layout.Id, new Dictionary<string, string>()));

                w = new MainWindow(Path.Combine(folder, "test.log"));
                w.Show();
                w.Commands["ui.pane.goto"].Invoke(new[] { folder, "left" });
                Assert.That(MainWindowTestHost.PollUntil(() => Rows(w) > 0), Is.True, "the folder is listed");
                w.Commands["ui.pane.select"].Invoke(new[] { "at.img", "left" });
                w.Commands["ui.pane.enter"].Invoke(new[] { "left" });

                string state = string.Empty;
                Assert.That(MainWindowTestHost.PollUntil(() => (state = w.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty).Contains("Detection Results")),
                    Is.True, "the Mount window asks first: " + w.Frame.StatusText + " " + w.Frame.ErrorMessage);
                if (waitForThePartition)
                {
                    Assert.That(MainWindowTestHost.PollUntil(() => (w.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty).Contains("at.img#0")),
                        Is.True, "the address it will open is the first partition (#0)");
                }
                w.Commands["ui.dialog.answer"].Invoke(new[] { "Mount" });

                Assert.That(MainWindowTestHost.PollUntil(() => w.LeftPanelFsType.Text != NativeFileSystemPanel.SystemName || (w.Frame.ErrorMessage ?? string.Empty).Length > 0), Is.True);
                Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, "the error strip");
                Assert.That(w.LeftPanelFsType.Text, Is.Not.EqualTo(NativeFileSystemPanel.SystemName), "the disk is open in the left pane");
            }
            finally
            {
                w?.Close();
                Dispatcher.UIThread.RunJobs();
                MainWindowTestHost.PollUntil(() =>
                {
                    try { Directory.Delete(folder, true); return true; }
                    catch (IOException) { return false; }
                });
            }
        }

        private static BlankImageChoice Find(string id)
        {
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Layout.Id == id)
                    return all[i];
            }
            Assert.Fail("no blank disk " + id);
            return null!;
        }

        private static int Rows(MainWindow w) => w.LeftPanel.ItemsSource is System.Collections.IList list ? list.Count : 0;
    }
}
