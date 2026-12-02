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
using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class CommandTests
    {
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
