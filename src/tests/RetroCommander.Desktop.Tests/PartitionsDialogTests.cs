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
using RetroIO.Storage.Formats.Drivers;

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

        private static PartitionsDialog Open(MainWindowTestHost host, string? disk = null)
        {
            host.OpenBesideAFolder(disk ?? NewDisk(host));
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
        public void A1581Floppy_ShowsItsFilesAsTaken_AndTakesAPartitionBesideThem()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = Path.Combine(host.Folder, "Work.d81");
            File.WriteAllBytes(disk, new CommodoreDiskDriverProvider().CreateBlank("cbm-d81", new Dictionary<string, string>()));
            PartitionsDialog dialog = Open(host, disk);

            // A new 1581 disk has only its directory, on the track in the middle.
            Assert.That(dialog.PieceList.Items, Has.Count.EqualTo(3));
            dialog.PieceList.SelectedIndex = 1;
            Assert.That(dialog.PieceList.Items[1], Does.StartWith("Files that are in no partition"));
            Assert.That(dialog.AddButton.IsVisible, Is.False);

            dialog.PieceList.SelectedIndex = 0;
            Assert.That(dialog.AddButton.IsVisible, Is.True);
            host.Run("ui.dialog.set", "SizeBox", "120");
            host.Run("ui.dialog.answer", "Add partition");
            host.Run("ui.dialog.set", "name", "WORK");
            Assert.That(MainWindowTestHost.PollUntil(() => dialog.PieceList.Items[0] is string row && row.StartsWith("WORK - 120 KB")), Is.True);
            host.Run("ui.dialog.answer", "Write");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "WORK")), Is.True, "nothing is lost, so nothing is asked: " + dialog.ProblemText.Text);
        }

        // Its partitions have letters and no names, and a letter goes to the next partition when one is deleted.
        [AvaloniaTest]
        public void AnAtariHardDisk_IsDivided_AndChangedLettersAreSaidFirst()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = Path.Combine(host.Folder, "Work.img");
            using (FileStream file = File.Create(disk))
            {
                new AtariHardDiskDriverProvider().CreateBlank("atari-hd-20m", new Dictionary<string, string>(), file);
            }

            PartitionsDialog dialog = Open(host, disk);
            Assert.That(dialog.PieceList.Items[0], Does.StartWith("C - "));
            host.Run("ui.dialog.set", "SizeBox", "8");
            Assert.That(MainWindowTestHost.PollUntil(() => dialog.PieceList.Items.Count == 2), Is.True, "the rest is free");
            dialog.PieceList.SelectedIndex = 1;
            host.Run("ui.dialog.answer", "Add partition");
            Assert.That(dialog.PieceList.Items[1], Does.StartWith("New partition - "));
            Assert.That(dialog.RenamedText.IsVisible, Is.False);
            Assert.That(dialog.WriteButton.IsEnabled, Is.True, dialog.ProblemText.Text);
            host.Run("ui.dialog.answer", "Write");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("Write and lose the files")), Is.True, "asks first");
            host.Run("ui.dialog.answer", "Write and lose the files");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "D")), Is.True, host.Status + " " + host.Error);
            Assert.That(host.Has("left", "C"), Is.True);

            host.Run("ui.disk.partitions", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => Dialog(host) != null && Dialog(host) != dialog), Is.True, host.Error);
            dialog = Dialog(host)!;
            host.Run("ui.dialog.answer", "Delete partition");
            Assert.That(MainWindowTestHost.PollUntil(() => dialog.RenamedText.IsVisible), Is.True);
            Assert.That(dialog.RenamedText.Text, Does.StartWith("D will get another name"));
            Assert.That(dialog.LostText.Text, Is.EqualTo("Everything in C will be lost."));
        }

        [AvaloniaTest]
        public void ACmdHardDisk_TheSizeFollowsTheType_AndMovingIsSaidFirst()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = Path.Combine(host.Folder, "Work.dhd");
            using (FileStream file = File.Create(disk))
            {
                new CmdHdDriverProvider().CreateBlank("cmd-hd", new Dictionary<string, string>(), file);
            }

            PartitionsDialog dialog = Open(host, disk);
            dialog.PieceList.SelectedIndex = 1;
            host.Run("ui.dialog.answer", "Add partition");
            string list = ((Avalonia.Controls.ComboBoxItem)((Avalonia.Controls.ComboBox)dialog.FieldGrid.Children.First(static c => c.Name == "type")).Items[1]!).Content!.ToString()!;
            host.Run("ui.dialog.set", "type", list);
            Avalonia.Controls.TextBox size = (Avalonia.Controls.TextBox)dialog.FieldGrid.Children.First(static c => c.Name == "SizeBox");
            Assert.That(MainWindowTestHost.PollUntil(() => size.Text == "171"), Is.True, list + ": " + size.Text);
            Assert.That(size.IsEnabled, Is.False, "a 1541 partition has one size");
            host.Run("ui.dialog.answer", "Write");
            Assert.That(MainWindowTestHost.PollUntil(() => Dialog(host) == null), Is.True, dialog.ProblemText.Text);

            host.Run("ui.disk.partitions", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => Dialog(host) != null), Is.True);
            dialog = Dialog(host)!;
            host.Run("ui.dialog.answer", "Delete partition");
            Assert.That(dialog.MovedText.IsVisible, Is.True, "the partition behind it is moved");
            host.Run("ui.dialog.answer", "Cancel");
            Assert.That(MainWindowTestHost.PollUntil(() => Dialog(host) == null), Is.True);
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
