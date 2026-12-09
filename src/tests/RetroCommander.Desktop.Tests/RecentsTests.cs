//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Desktop.ViewModels;

namespace RetroCommander.Desktop.Tests
{
    // The side panel's Recents lists the disk images mounted lately - never visited folders, and each image once.
    [TestFixture]
    public class RecentsTests
    {
        // Clicking a folder of the side panel again and again (Desktop, in the report) added a row each time.
        [AvaloniaTest]
        public void VisitedFolders_AreNotRecents()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready - Left:")), Is.True, host.Status);
            NavigationSidebarViewModel places = host.Window.NavigationSidebar.ViewModel;
            Assert.That(places.UserFoldersSection.Items.Count, Is.GreaterThan(0), "a user folder to click");
            string folder = places.UserFoldersSection.Items[0].Name;

            for (int i = 0; i < 3; i++)
            {
                Assert.That(host.Window.RunCommand("ui.place.open", folder), Is.True);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            }

            Assert.That(places.RecentsSection.Items.Count, Is.EqualTo(0));
            Assert.That(places.RecentItems.Count, Is.EqualTo(0));
        }

        // A mounted image is a recent, by its file; mounted again it moves to the top instead of adding a row.
        [AvaloniaTest]
        public void MountedImage_IsOneRecent_ByItsFile()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready - Left:")), Is.True, host.Status);
            NavigationSidebarViewModel places = host.Window.NavigationSidebar.ViewModel;
            string image = Path.Combine(host.Folder, MainWindowTestHost.ImageName);

            for (int i = 0; i < 2; i++)
            {
                host.Window.RunCommand("ui.pane.goto", host.Folder);
                Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready") || host.Status.Contains(host.Folder) || host.Error.Length > 0), Is.True, host.Status);
                Assert.That(host.Window.RunCommand("ui.pane.select", MainWindowTestHost.ImageName), Is.True);
                Assert.That(host.Window.RunCommand("ui.pane.enter"), Is.True);
                Assert.That(MainWindowTestHost.PollUntil(() => places.MountsSection.Items.Count == 1 || host.Error.Length > 0), Is.True, "mounted");
                Assert.That(host.Error, Is.Empty);
                Assert.That(host.Window.RunCommand("ui.place.unmount", places.MountsSection.Items[0].Name), Is.True);
                Assert.That(MainWindowTestHost.PollUntil(() => places.MountsSection.Items.Count == 0), Is.True, "unmounted");
            }

            Assert.That(places.RecentsSection.Items.Count, Is.EqualTo(1));
            Assert.That(places.RecentItems.Count, Is.EqualTo(1));
            Assert.That(places.RecentsSection.Items[0].Path, Is.EqualTo(Path.GetFullPath(image)));
        }

        // The same path added again leaves one row in the section, not one per time. Run in the test app, whose own
        // folders the side panel reads its favourites from, never the user's.
        [AvaloniaTest]
        public void SamePath_IsOneRow()
        {
            NavigationSidebarViewModel places = new NavigationSidebarViewModel();
            for (int i = 0; i < 3; i++)
                places.AddRecentItem(@"C:\Images\Game.d64", "D64");
            places.AddRecentItem(@"c:\images\GAME.D64", "D64");

            Assert.That(places.RecentsSection.Items.Count, Is.EqualTo(1));
            Assert.That(places.RecentItems.Count, Is.EqualTo(1));
        }
    }
}
