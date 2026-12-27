//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.IO;
using System.Linq;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Tests;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// The files of an Amiga Unix install tape have no extension, so the window has to look at what is in them.
    /// </summary>
    [TestFixture]
    public class TapeFileTests
    {
        [AvaloniaTest]
        public void Enter_OpensATapeFileWithoutAnExtension_AndLeavesATextFileAlone()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string tape = Path.Combine(host.Folder, "tape");
            Directory.CreateDirectory(tape);
            File.WriteAllBytes(Path.Combine(tape, "03"), CpioSample.Make("Version", "2.1"));
            File.WriteAllText(Path.Combine(tape, "index"), "just text");
            host.Window.Show();
            host.Run("ui.pane.goto", tape, "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "03")), Is.True, "the folder is listed");

            host.Run("ui.pane.select", "index", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(host.Has("left", "03"), Is.True, "a text file is not opened");

            host.Run("ui.pane.select", "03", "left");
            host.Run("ui.pane.enter", "left");

            // Had the archive been read on the window's own thread, the pane would show it already; the window would have
            // stood still for as long as that took (1.2 seconds for the largest file of the real tape).
            Assert.That(host.Has("left", "03"), Is.True, "the window goes on while the archive is read");
            Assert.That(host.Error, Is.Null.Or.Empty);
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Version")), Is.True, "the archive is listed: " + host.Error);
        }

        [AvaloniaTest]
        public void Enter_OnIndexTape_ShowsTheTapeFilesBesideIt_InTheOrderOfTheTape()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string tape = Path.Combine(host.Folder, "tape");
            Directory.CreateDirectory(tape);
            File.WriteAllBytes(Path.Combine(tape, "zfirst"), CpioSample.Make("Version", "2.1"));
            File.WriteAllBytes(Path.Combine(tape, "asecond"), CpioSample.Make("Other", "x"));
            File.WriteAllText(Path.Combine(tape, "index.tape"), "zfirst\nasecond\n");
            host.Window.Show();
            host.Run("ui.pane.goto", tape, "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "index.tape")), Is.True, "the folder is listed");

            host.Run("ui.pane.select", "index.tape", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => !host.Has("left", "index.tape") && host.Has("left", "zfirst")), Is.True, "the tape is listed: " + host.Error);
            string[] names = host.Window.LeftPanel.ItemsSource!.Cast<FileEntryViewModel>().Where(static r => !r.IsParentDirectory).Select(static r => r.Entry!.Name).ToArray();
            Assert.That(names, Is.EqualTo(new[] { "zfirst", "asecond" }));

            host.Run("ui.pane.select", "zfirst", "left");
            host.Run("ui.pane.enter", "left");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Has("left", "Version")), Is.True, "a tape file is a folder: " + host.Error);
        }
    }
}
