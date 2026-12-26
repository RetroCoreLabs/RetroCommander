//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroIO.Storage.Local.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// The partition window, driven by its commands on a new Amiga hard disk of 20 MB.
    /// </summary>
    [TestFixture]
    public class PartitionsDialogTests
    {
        private static string NewDisk(MainWindowTestHost host)
        {
            string disk = Path.Combine(host.Folder, "Work.hdf");
            using FileStream file = File.Create(disk);
            new AmigaHardDiskDriverProvider().CreateBlank("amiga-hd-rdb-20m", new Dictionary<string, string>(), file);
            return disk;
        }

        private static PartitionsDialog? Dialog(MainWindowTestHost host) => host.Window.OwnedWindows.OfType<PartitionsDialog>().FirstOrDefault();

        private static PartitionsDialog Open(MainWindowTestHost host)
        {
            host.OpenBesideAFolder(NewDisk(host));
            Assert.That(host.Window.PartitionsMenuItem.IsVisible, Is.True);
            host.Run("ui.disk.partitions", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => Dialog(host) != null), Is.True, host.Error);
            return Dialog(host)!;
        }

        [AvaloniaTest]
        public void ADiskIsDividedInTwo_AfterAQuestion()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            PartitionsDialog dialog = Open(host);
            Assert.That(dialog.PieceList.Items[0], Does.StartWith("DH0 - "));
            Assert.That(dialog.WriteButton.IsEnabled, Is.False, "nothing is changed");

            host.Run("ui.dialog.set", "SizeBox", "8");
            Assert.That(MainWindowTestHost.PollUntil(() => dialog.PieceList.Items.Count == 2), Is.True, "the rest is free");
            Assert.That(dialog.LostText.IsVisible, Is.True, "DH0 loses its files");
            Assert.That(Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Avalonia.Controls.ScrollViewer>(dialog.LostText), Is.Null, "the warning cannot be scrolled out of sight");
            Assert.That(dialog.WriteButton.IsEnabled, Is.True);

            dialog.PieceList.SelectedIndex = 1;
            host.Run("ui.dialog.answer", "Add partition");
            Assert.That(dialog.PieceList.Items[1], Does.StartWith("DH1 - "));
            Assert.That(dialog.Bar.Children, Has.Count.EqualTo(dialog.PieceList.Items.Count));

            host.Run("ui.dialog.answer", "Write");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("Write and lose the files")), Is.True, "asks first");
            host.Run("ui.dialog.answer", "Write and lose the files");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "DH1")), Is.True, host.Status + " " + host.Error);
            Assert.That(host.Has("left", "DH0"), Is.True);
        }

        [AvaloniaTest]
        public void AWrongName_IsShown_AndCannotBeWritten_AndCancelChangesNothing()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            PartitionsDialog dialog = Open(host);
            host.Run("ui.dialog.set", "deviceName", "SYS");
            Assert.That(MainWindowTestHost.PollUntil(() => dialog.PieceList.Items[0] is string row && row.StartsWith("SYS - ")), Is.True);
            Assert.That(dialog.LostText.IsVisible, Is.False, "another name keeps the files");
            host.Run("ui.dialog.set", "deviceName", "A:B");
            Assert.That(MainWindowTestHost.PollUntil(() => dialog.ProblemText.IsVisible), Is.True);
            Assert.That(dialog.WriteButton.IsEnabled, Is.False);

            host.Run("ui.dialog.answer", "Cancel");
            Assert.That(MainWindowTestHost.PollUntil(() => Dialog(host) == null), Is.True);
            Assert.That(host.Has("left", "DH0"), Is.True);
        }

        [AvaloniaTest]
        public void AFloppy_HasNoPartitionsMenu_AndTheCommandSaysWhy()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.OpenBesideAFolder(host.ImagePath);
            Assert.That(host.Window.PartitionsMenuItem.IsVisible, Is.False);
            host.Run("ui.disk.partitions", "left");
            Assert.That(host.Error, Does.StartWith("Cannot change partitions"));
        }

        [AvaloniaTest]
        [Explicit("writes a PNG picture of the window; run by name with RC_SCREENSHOT_DIR set")]
        public void Capture()
        {
            string? dir = System.Environment.GetEnvironmentVariable("RC_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir))
            {
                Assert.Ignore("RC_SCREENSHOT_DIR is not set");
                return;
            }

            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            PartitionsDialog dialog = Open(host);
            host.Run("ui.dialog.set", "SizeBox", "8");
            Assert.That(MainWindowTestHost.PollUntil(() => dialog.PieceList.Items.Count == 2), Is.True);
            dialog.PieceList.SelectedIndex = 1;
            host.Run("ui.dialog.set", "SizeBox", "5");
            host.Run("ui.dialog.answer", "Add partition");
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            using Avalonia.Media.Imaging.Bitmap? frame = Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(dialog);
            frame!.Save(Path.Combine(dir, "partitions.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }
    }
}
