//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Tests;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// An Amiga floppy (.adf) in the real window.
    /// </summary>
    [TestFixture]
    public class AmigaDiskTests
    {
        [AvaloniaTest]
        public void AFile_IsCopiedIn_Renamed_AndCopiedOut_InAFolder()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = Path.Combine(host.Folder, "Work.adf");
            AmigaFloppyDriverProvider provider = new AmigaFloppyDriverProvider();
            File.WriteAllBytes(disk, provider.CreateBlank("amiga-880k", new Dictionary<string, string>()));
            using (FileStream stream = new FileStream(disk, FileMode.Open, FileAccess.ReadWrite))
            using (AmigaFloppyDriver driver = new AmigaFloppyDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.CreateDirectory("/Letters");
            }

            string folder = host.OpenBesideAFolder(disk);
            byte[] content = new byte[5000];
            for (int i = 0; i < content.Length; i++)
            {
                content[i] = (byte)(i * 7);
            }

            host.CopyRenameAndCopyBackInAFolder("Letters", folder, content);
        }

        [AvaloniaTest]
        public void AFolderWithMissingFiles_SaysSo_WhileItIsOpen()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = Path.Combine(host.Folder, "Old.adf");
            DamagedAmigaDisk.Create(disk);
            host.OpenBesideAFolder(disk);
            Assert.That(host.Window.LeftDamageStrip.IsVisible, Is.False, "the top folder is whole");

            host.Run("ui.pane.select", "Bad", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "one")), Is.True, host.Status + " " + host.Error);
            Assert.That(host.Window.LeftDamageStrip.IsVisible, Is.True);
            Assert.That(host.Window.LeftDamageText.Text, Is.Not.Empty);
            Assert.That(host.Window.LeftPanel.Bounds.Top, Is.GreaterThanOrEqualTo(host.Window.LeftDamageStrip.Bounds.Bottom), "above the list");
            Assert.That(host.Window.RightDamageStrip.IsVisible, Is.False);
            Assert.That(host.State(), Does.Contain("\"damage\""));

            host.Run("ui.pane.up", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Good")), Is.True, host.Status + " " + host.Error);
            Assert.That(host.Window.LeftDamageStrip.IsVisible, Is.False);
        }

        [AvaloniaTest]
        public void AFolder_IsMadeAndDeleted()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = Path.Combine(host.Folder, "Work.adf");
            File.WriteAllBytes(disk, new AmigaFloppyDriverProvider().CreateBlank("amiga-880k", new Dictionary<string, string>()));
            host.OpenBesideAFolder(disk);

            Assert.That(host.Window.KeyF7.IsEffectivelyEnabled, Is.True);
            host.Run("ui.folder.new");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("DialogInput")), Is.True, "asks for the name");
            host.Run("ui.dialog.set", "DialogInput", "Letters");
            // Create is greyed out until the window has seen the name.
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("Letters")), Is.True);
            host.Run("ui.dialog.answer", "Create");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Letters")), Is.True, host.Status + " " + host.Error);

            host.Run("ui.pane.select", "Letters", "left");
            host.Run("ui.file.delete");
            Assert.That(MainWindowTestHost.PollUntil(() => host.State().Contains("This cannot be undone.")), Is.True, "asks first");
            host.Run("ui.dialog.answer", "Delete");
            Assert.That(MainWindowTestHost.PollUntil(() => !host.Has("left", "Letters")), Is.True, host.Status + " " + host.Error);
        }
    }
}
