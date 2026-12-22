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

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// A UNIX disk in a pane gets a Mode column, a device's major and minor number in the size column and a link's
    /// target after its name, because RetroIO's UNIX drivers declare them; a Windows folder gets none of that.
    /// </summary>
    /// <remarks>
    /// The disk is RetroIO's 2.11BSD root disk from the collection RETROIO_TEST_IMAGES names (copied first; without
    /// it the test is skipped). Its /dev/MAKEDEV says "mknod null c 1 2; chmod 666 null".
    /// </remarks>
    [TestFixture]
    public class PaneUnixModeTests
    {
        [AvaloniaTest]
        public void A211BsdDisk_ShowsModeDevicesAndLinks_InThePane()
        {
            string? images = Environment.GetEnvironmentVariable("RETROIO_TEST_IMAGES");
            string disk = Path.Combine(images ?? string.Empty, "bsd", "211bsd-rl02-boot.img");
            if (string.IsNullOrEmpty(images) || !File.Exists(disk))
            {
                Assert.Ignore("RETROIO_TEST_IMAGES does not hold bsd/211bsd-rl02-boot.img");
            }

            string folder = Path.Combine(Path.GetTempPath(), "RetroCommander PaneUnixMode " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            MainWindow? w = null;
            try
            {
                File.Copy(disk, Path.Combine(folder, "211bsd.img"));
                w = new MainWindow(Path.Combine(folder, "test.log"));
                w.Show();
                w.Commands["ui.pane.goto"].Invoke(new[] { folder, "left" });
                Assert.That(MainWindowTestHost.PollUntil(() => Find(w, "211bsd.img") != null), Is.True, "the folder is listed");
                Assert.That(Headers(w), Does.Not.Contain("Mode"), "a Windows folder has no Mode column");

                w.Commands["ui.pane.select"].Invoke(new[] { "211bsd.img", "left" });
                w.Commands["ui.pane.enter"].Invoke(new[] { "left" });
                Assert.That(MainWindowTestHost.PollUntil(() => (w.Commands["ui.state"].Invoke(Array.Empty<string>()) ?? string.Empty).Contains("Detection Results")),
                    Is.True, "the Mount window asks first: " + w.Frame.StatusText + " " + w.Frame.ErrorMessage);
                w.Commands["ui.dialog.answer"].Invoke(new[] { "Mount" });
                Assert.That(MainWindowTestHost.PollUntil(() => Find(w, "sys") != null), Is.True, "the disk's root is listed: " + w.Frame.ErrorMessage);

                Assert.That(Headers(w), Does.Contain("Mode"), "the UNIX disk has a Mode column");
                FileEntryViewModel sys = Find(w, "sys")!;
                Assert.That(sys.ExtraTexts[0], Is.EqualTo("lrwxrwxrwx"));
                Assert.That(sys.NameSuffix, Is.EqualTo(" -> /usr/src/sys"));
                Assert.That(Find(w, "bin")!.ExtraTexts[0], Is.EqualTo("drwxr-xr-x"));

                w.Commands["ui.pane.select"].Invoke(new[] { "dev", "left" });
                w.Commands["ui.pane.enter"].Invoke(new[] { "left" });
                Assert.That(MainWindowTestHost.PollUntil(() => Find(w, "null") != null), Is.True, "/dev is listed");
                FileEntryViewModel devNull = Find(w, "null")!;
                Assert.That(devNull.ExtraTexts[0], Is.EqualTo("crw-rw-rw-"));
                Assert.That(devNull.SizeFormatted, Is.EqualTo("1, 2"), "major, minor in place of the size");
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

        private static string Headers(MainWindow w)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            for (int i = 0; i < w.LeftPanel.Columns.Count; i++)
            {
                text.Append(w.LeftPanel.Columns[i].Header).Append('|');
            }

            return text.ToString();
        }

        private static FileEntryViewModel? Find(MainWindow w, string name)
        {
            if (w.LeftPanel.ItemsSource is not System.Collections.IList rows)
            {
                return null;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is FileEntryViewModel vm && vm.Entry != null && vm.Entry.Name == name)
                {
                    return vm;
                }
            }

            return null;
        }
    }
}
