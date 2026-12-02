//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- the main window's named commands (UI style guide section 13): the menu, the F-key
// row and the keyboard run the same command.

using Avalonia;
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

        // The tool windows come back with the size they had (UI style guide section 8). The settings are the test's own.
        [AvaloniaTest]
        public void LogAndHelp_RememberTheirSize()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            Themes.UiSettings settings = new Themes.UiSettings();
            int saved = 0;
            host.Window.ToolPlacer = (tool, name) => settings.PlaceTool(tool, name, _ => saved++);
            host.Window.Show();
            string[] commands = { "ui.log.open", "ui.help.open" };
            for (int i = 0; i < commands.Length; i++)
            {
                host.Window.RunCommand(commands[i]);
                Avalonia.Controls.Window first = host.Window.OwnedWindows[0];
                first.Width = 777;
                first.Height = 444;
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                first.Close();
                Assert.That(saved, Is.EqualTo(i + 1));
                host.Window.RunCommand(commands[i]);
                Avalonia.Controls.Window second = host.Window.OwnedWindows[0];
                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(second.Width, Is.EqualTo(777), commands[i]);
                Assert.That(second.Height, Is.EqualTo(444), commands[i]);
                second.Close();
                saved = i + 1;
            }
        }

        // The width is a command, and a hidden panel leaves the mounts in the bottom row once, as a button.
        [AvaloniaTest]
        public void SidePanel_WidthAndSummary()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            host.Window.RunCommand("ui.sidepanel.width", "300");
            Assert.That(host.Window.Frame.SidePanelWidth, Is.EqualTo(300));
            Assert.That(host.Window.RunForMcp("ui_state", null), Does.Contain("\"sidePanelWidth\": 300"));

            Assert.That(host.Window.MountCountText.IsVisible, Is.True);
            Assert.That(host.Window.Frame.SidePanelSummary, Is.EqualTo("1 mount"));
            host.Window.RunCommand("ui.sidepanel.set", "hidden");
            Assert.That(host.Window.MountCountText.IsVisible, Is.False);
            host.Window.RunCommand("ui.sidepanel.set", "open");
            Assert.That(host.Window.MountCountText.IsVisible, Is.True);
        }

        // A file dragged from one pane to the other is copied there; dropped on its own pane nothing happens.
        [AvaloniaTest]
        public void DragToTheOtherPane_Copies()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            System.IO.File.WriteAllText(System.IO.Path.Combine(host.Folder, "dragged.txt"), "x");
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            Avalonia.Controls.TextBlock? row = null;
            Assert.That(
                MainWindowTestHost.PollUntil(() =>
                {
                    using System.Collections.Generic.IEnumerator<Avalonia.Visual> v = host.Window.RightPanel.GetVisualDescendants().GetEnumerator();
                    while (v.MoveNext())
                    {
                        if (v.Current is Avalonia.Controls.TextBlock { Text: "dragged.txt", IsEffectivelyVisible: true } t)
                            row = t;
                    }

                    return row != null;
                }),
                Is.True);
            Avalonia.Point from = row!.TranslatePoint(new Avalonia.Point(5, 5), host.Window)!.Value;
            Avalonia.Point to = host.Window.LeftPanel.TranslatePoint(new Avalonia.Point(80, 120), host.Window)!.Value;
            Avalonia.Input.IDataTransfer? dragged = null;
            host.Window.DragStarter = (_, data, _) =>
            {
                dragged = data;
                return System.Threading.Tasks.Task.FromResult(Avalonia.Input.DragDropEffects.Copy);
            };
            host.Window.MouseDown(from, Avalonia.Input.MouseButton.Left);
            host.Window.MouseMove(from + new Avalonia.Point(20, 0), RawInputModifiers.LeftMouseButton);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            host.Window.MouseUp(from + new Avalonia.Point(20, 0), Avalonia.Input.MouseButton.Left);
            Assert.That(dragged, Is.Not.Null, "moving with the button down starts the drag");
            Avalonia.Input.DragDropEffects both = Avalonia.Input.DragDropEffects.Copy | Avalonia.Input.DragDropEffects.Move;

            // Back on its own pane nothing happens.
            host.Window.DragDrop(from, Avalonia.Input.Raw.RawDragEventType.DragEnter, dragged!, both, RawInputModifiers.None);
            host.Window.DragDrop(from, Avalonia.Input.Raw.RawDragEventType.Drop, dragged!, both, RawInputModifiers.None);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.That(host.Window.OwnedWindows.Count, Is.EqualTo(0));

            host.Window.DragDrop(to, Avalonia.Input.Raw.RawDragEventType.DragEnter, dragged!, both, RawInputModifiers.None);
            host.Window.DragDrop(to, Avalonia.Input.Raw.RawDragEventType.DragOver, dragged!, both, RawInputModifiers.None);
            host.Window.DragDrop(to, Avalonia.Input.Raw.RawDragEventType.Drop, dragged!, both, RawInputModifiers.None);
            host.WaitForStatus("✓ Copied dragged.txt");
        }

        // A click on a place opens it once. The XAML and the code both name the handler, but the XAML one attaches to a
        // routed event nothing raises; the one in the code does the work.
        [AvaloniaTest]
        public void ClickOnAPlace_OpensItOnce()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            string log = System.IO.Path.Combine(host.Folder, "test.log");
            Button? place = null;
            using (System.Collections.Generic.IEnumerator<Avalonia.Visual> e = host.Window.NavigationSidebar.GetVisualDescendants().GetEnumerator())
            {
                while (e.MoveNext() && place == null)
                {
                    if (e.Current is Button { Tag: ViewModels.SidebarItemViewModel { ItemType: ViewModels.SidebarItemType.Mount } } button)
                        place = button;
                }
            }

            Assert.That(place, Is.Not.Null);
            ((Avalonia.Automation.Provider.IInvokeProvider)Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(place!)).Invoke();

            // A line written after the click, so that everything the click logged is in the file before it is counted.
            host.Window.ShowMcp("MCP off", "end of the click");
            string text = string.Empty;
            Assert.That(
                MainWindowTestHost.PollUntil(() =>
                {
                    using System.IO.FileStream file = new System.IO.FileStream(log, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite);
                    using System.IO.StreamReader reader = new System.IO.StreamReader(file);
                    text = reader.ReadToEnd();
                    return text.Contains("end of the click");
                }),
                Is.True);
            Assert.That(text.Split("Sidebar item selected").Length - 1, Is.EqualTo(1));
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
