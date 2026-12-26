//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// The window offers what the open disk says it can do, and follows the active pane.
    /// </summary>
    [TestFixture]
    public class AvailableCommandTests
    {
        [AvaloniaTest]
        public void ADiskWithoutFolders_GreysOutNewFolder_AndTheOtherPaneDoesNot()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.OpenBesideAFolder(host.ImagePath);
            Assert.That(host.Window.KeyF7.IsEffectivelyEnabled, Is.False, "a D64 has no folders");
            Assert.That(host.Window.KeyF8.IsEffectivelyEnabled, Is.True);
            Assert.Throws<ArgumentException>(() => host.Run("ui.folder.new"));
            Assert.That(host.Error, Does.StartWith("Cannot make a folder here"), "the key says why");

            host.Run("ui.pane.activate", "right");
            Assert.That(host.Window.KeyF7.IsEffectivelyEnabled, Is.True, "a folder on this computer");
        }

        [AvaloniaTest]
        public void ADiskOpenForReadingOnly_GreysOutEveryChange()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            string folder = Path.GetDirectoryName(host.ImagePath)!;
            host.Run("ui.pane.goto", folder, "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", MainWindowTestHost.ImageName)), Is.True);
            host.Run("ui.pane.select", MainWindowTestHost.ImageName, "left");
            host.Run("ui.image.open.readonly", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => !host.Window.KeyF8.IsEffectivelyEnabled), Is.True, host.Status + " " + host.Error);
            Assert.That(host.Window.KeyF6.IsEffectivelyEnabled, Is.False, "a move deletes the original");
            Assert.That(host.Window.KeyF5.IsEffectivelyEnabled, Is.True, "copying out only reads");

            host.Run("ui.pane.goto", folder, "right");
            host.Run("ui.pane.activate", "right");
            Assert.That(host.Window.KeyF5.IsEffectivelyEnabled, Is.False, "nothing can be copied onto it");
        }
    }
}
