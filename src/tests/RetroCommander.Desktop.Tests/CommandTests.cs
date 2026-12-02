//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- the main window's named commands (UI style guide section 13): the menu, the F-key
// row and the keyboard run the same command.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class CommandTests
    {
        // An error is shown in the red strip, not in the bottom row, and the named command takes it away.
        [AvaloniaTest]
        public void AnError_IsInTheStrip_UntilDismissed()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready")), Is.True, host.Status);

            host.Window.LeftPanelPath.Focus();
            host.Window.LeftPanelPath.Text = host.Folder + "\\no such folder";
            host.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.That(MainWindowTestHost.PollUntil(() => host.Error.Length > 0), Is.True, "status: " + host.Status);
            Assert.That(host.Status, Is.EqualTo("Ready"), "the bottom row has no error in it");

            Assert.That(host.Window.RunCommand("ui.error.dismiss"), Is.True);
            Assert.That(host.Error, Is.Empty);
        }

        // Every menu item that does something has its command, and every F-key button has the one its key runs.
        [AvaloniaTest]
        public void EveryMenuItemAndKeyButton_HasACommand()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            CheckItems(host.Window.AppMenu.Items);
            Avalonia.Controls.Controls keys = host.Window.KeyGrid.Children;
            Assert.That(keys.Count, Is.EqualTo(10));
            for (int i = 0; i < keys.Count; i++)
                Assert.That(((Button)keys[i]).Command, Is.Not.Null, "F" + (i + 1));
        }

        // F7 and F4 did nothing as keys before (only their buttons worked).
        [AvaloniaTest]
        public void F7Key_AsksForTheFolderName()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready")), Is.True, host.Status);

            host.Window.KeyPressQwerty(PhysicalKey.F7, RawInputModifiers.None);
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.OwnedWindows.Count == 1), Is.True, "F7 opens the New folder question");
            host.Window.OwnedWindows[0].Close();
            Dispatcher.UIThread.RunJobs();
        }

        [AvaloniaTest]
        public void F4Key_Edits_ButAltF4DoesNot()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready")), Is.True, host.Status);

            string before = host.Status;
            host.Window.KeyPressQwerty(PhysicalKey.F4, RawInputModifiers.Alt);
            Dispatcher.UIThread.RunJobs();
            Assert.That(host.Status, Is.EqualTo(before), "Alt+F4 is not F4");

            // Nothing is selected, so Edit says so: the status text is the proof that the key reached it.
            host.Window.KeyPressQwerty(PhysicalKey.F4, RawInputModifiers.None);
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status != before), Is.True, "F4 runs Edit");
        }

        // The Mounts menu lists what the side panel's Mounts section holds, or says that nothing is mounted.
        [AvaloniaTest]
        public void MountsMenu_ListsTheMounts()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");

            MenuItem menu = host.Window.MountsMenu;
            menu.Open();
            Dispatcher.UIThread.RunJobs();
            Assert.That(menu.Items.Count, Is.EqualTo(2 + host.Window.NavigationSidebar.ViewModel.MountsSection.Items.Count));
            MenuItem mount = (MenuItem)menu.Items[2]!;
            Assert.That(mount.Header, Does.StartWith("Game Disk 1"));
            Assert.That(((MenuItem)mount.Items[1]!).Header, Is.EqualTo("_Unmount"));
        }

        // View > Side panel > Narrow strip: each place shows its badge instead of its icon and name.
        [AvaloniaTest]
        public void NarrowStrip_ShowsBadges()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            Assert.That(Shown(host, "place-name"), Is.GreaterThan(0));
            Assert.That(Shown(host, "place-badge"), Is.EqualTo(0), "open: no badges");

            Assert.That(host.Window.RunCommand("ui.sidepanel.set", "narrow"), Is.True);
            Dispatcher.UIThread.RunJobs();
            Assert.That(Shown(host, "place-name"), Is.EqualTo(0), "strip: no names");
            Assert.That(Shown(host, "place-icon"), Is.EqualTo(0), "strip: no icons");
            Assert.That(Shown(host, "place-badge"), Is.GreaterThan(0), "strip: badges");
            Assert.That(host.Window.NavigationSidebar.ViewModel.MountsSection.Items[0].Badge, Is.EqualTo("GA"));
        }

        // How many text blocks of a class are visible in the side panel.
        private static int Shown(MainWindowTestHost host, string cls)
        {
            int n = 0;
            using System.Collections.Generic.IEnumerator<Avalonia.Visual> e = host.Window.NavigationSidebar.GetVisualDescendants().GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current is TextBlock t && t.Classes.Contains(cls) && t.IsEffectivelyVisible)
                    n++;
            }

            return n;
        }

        private static void CheckItems(ItemCollection items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] is not MenuItem item)
                    continue;

                if (item.Items.Count == 0)
                    Assert.That(item.Command, Is.Not.Null, item.Header + " does nothing");
                CheckItems(item.Items);
            }
        }
    }
}
