//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Desktop.Controls;
using RetroFrame.Avalonia.Controls;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// The side panel builds its rows once for a group of changes, since building them holds the window.
    /// </summary>
    [TestFixture]
    public class SidebarRowsTests
    {
        [AvaloniaTest]
        public void SeveralChangesTogether_BuildTheRowsOnce()
        {
            NavigationSidebar sidebar = new NavigationSidebar();
            Dispatcher.UIThread.RunJobs();
            int built = 0;
            sidebar.Menu.PropertyChanged += (_, e) => built += e.Property == SideMenu.RowsProperty ? 1 : 0;

            sidebar.ViewModel.AddMount("one.d64", "file:///disks/one.d64", "D64");
            sidebar.ViewModel.AddMount("two.d64", "file:///disks/two.d64", "D64");
            sidebar.ViewModel.AddMount("two.d64", "file:///disks/two.d64", "D64");
            Dispatcher.UIThread.RunJobs();
            Assert.That(built, Is.EqualTo(1));

            sidebar.ViewModel.RemoveMount("file:///disks/one.d64");
            Dispatcher.UIThread.RunJobs();
            Assert.That(built, Is.EqualTo(2), "a later change is shown too");
        }
    }
}
