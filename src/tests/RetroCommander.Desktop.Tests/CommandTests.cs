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
using RetroFrame.Avalonia.Controls;
using RetroFrame.Avalonia.Themes;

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

        // View > Side panel > Narrow strip: each place shows its icon and not its name; a section shows no caption, and
        // an empty one nothing.
        [AvaloniaTest]
        public void NarrowStrip_ShowsIcons()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            int tiles = Shown(host, "tile");
            Assert.That(tiles, Is.GreaterThan(0));
            Assert.That(Shown(host, "nav-full"), Is.EqualTo(tiles), "open: an icon and a name each");
            Assert.That(Shown(host, "section"), Is.EqualTo(6));
            Assert.That(Shown(host, "nav-note"), Is.EqualTo(1), "open: the mount's file system at the right");

            // A folded section hides its rows; the mount's row is the only one in Mounts.
            host.Window.NavigationSidebar.ViewModel.MountsSection.IsExpanded = false;
            Dispatcher.UIThread.RunJobs();
            Assert.That(Shown(host, "tile"), Is.EqualTo(tiles - 1), "folded: the mount's row is hidden");
            host.Window.NavigationSidebar.ViewModel.MountsSection.IsExpanded = true;
            Dispatcher.UIThread.RunJobs();
            Assert.That(Shown(host, "tile"), Is.EqualTo(tiles));

            Assert.That(host.Window.RunCommand("ui.sidepanel.set", "narrow"), Is.True);
            Dispatcher.UIThread.RunJobs();
            Assert.That(Shown(host, "nav-full"), Is.EqualTo(0), "strip: no names");
            Assert.That(Shown(host, "tile"), Is.EqualTo(tiles), "strip: icons");
            Assert.That(Shown(host, "nav-group"), Is.EqualTo(0), "strip: no captions");
            Assert.That(Shown(host, "nav-note"), Is.EqualTo(0), "strip: no file system");
            ViewModels.NavigationSidebarViewModel places = host.Window.NavigationSidebar.ViewModel;
            ViewModels.SidebarSectionViewModel[] all = { places.ThisPcSection, places.UserFoldersSection, places.FavoritesSection, places.RecentsSection, places.MountsSection, places.ServersSection };
            int filled = 0;
            for (int i = 0; i < all.Length; i++)
                filled += all[i].Items.Count > 0 && all[i].IsExpanded ? 1 : 0;
            Assert.That(filled, Is.LessThan(6));
            Assert.That(Shown(host, "section"), Is.EqualTo(filled), "strip: only sections with icons");
        }

        // Each place has the kind of thing it is; a favorite and a recent place that of what they point at.
        [Test]
        public void Places_HaveTheirKind()
        {
            string root = System.IO.Path.GetPathRoot(System.IO.Path.GetTempPath())!;
            System.DateTime now = System.DateTime.Now;
            Assert.That(ViewModels.SidebarItemViewModel.CreateDrive("C", root).Kind, Is.EqualTo(ItemKind.Drive));
            Assert.That(ViewModels.SidebarItemViewModel.CreateUserFolder("Home", root + "home").Kind, Is.EqualTo(ItemKind.UserFolder));
            Assert.That(ViewModels.SidebarItemViewModel.CreateMount("a", "urn", "NDFS").Kind, Is.EqualTo(ItemKind.Mount));
            Assert.That(ViewModels.SidebarItemViewModel.CreateServer("a", "SFTP").Kind, Is.EqualTo(ItemKind.Server));
            Assert.That(ViewModels.SidebarItemViewModel.CreateRecent(root, "Windows", now).Kind, Is.EqualTo(ItemKind.Drive));
            Assert.That(ViewModels.SidebarItemViewModel.CreateRecent(root + "x", "Windows", now).Kind, Is.EqualTo(ItemKind.UserFolder));
            Assert.That(ViewModels.SidebarItemViewModel.CreateRecent("urn", "NDFS", now).Kind, Is.EqualTo(ItemKind.Mount));
            Assert.That(ViewModels.SidebarItemViewModel.CreateFavorite("a", root, "", ViewModels.SidebarItemType.Drive).Kind, Is.EqualTo(ItemKind.Drive));
            Assert.That(ViewModels.SidebarItemViewModel.CreateFavorite("a", "urn", "NDFS", ViewModels.SidebarItemType.Mount).Kind, Is.EqualTo(ItemKind.Mount));
        }

        // The title row shows what the active pane works on, not the program's name.
        [AvaloniaTest]
        public void TitleRow_ShowsWhatIsWorkedOn()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            TextBlock name = host.Window.FindControl<TextBlock>("SubjectName")!;
            ItemTile tile = host.Window.FindControl<ItemTile>("SubjectTile")!;
            Assert.That(name.Text, Does.Contain("Game Disk 1"), "right after the mount");
            Assert.That(tile.Kind, Is.EqualTo(ItemKind.Mount));
            Assert.That(host.Window.RunCommand("ui.pane.activate", "right"), Is.True);
            Assert.That(name.Text, Is.EqualTo(System.IO.Path.GetFileName(host.Folder)));
            Assert.That(tile.Kind, Is.EqualTo(ItemKind.UserFolder));
            Assert.That(name.IsEffectivelyVisible, Is.True);
        }

        // "Coloured icons" off takes the tile's colour away at once, and the box in the settings follows.
        [AvaloniaTest]
        public void ColouredIcons_Off_TakesTheColourAway()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            Assert.That(host.Window.RunCommand("ui.settings.open"), Is.True);
            Dispatcher.UIThread.RunJobs();
            ColouredIconsCheckBox? box = null;
            using (System.Collections.Generic.IEnumerator<Avalonia.Visual> e = host.Window.GetVisualDescendants().GetEnumerator())
            {
                while (e.MoveNext())
                    box = e.Current as ColouredIconsCheckBox ?? box;
            }

            Assert.That(box, Is.Not.Null);
            Border tile = (Border)host.Window.FindControl<ItemTile>("SubjectTile")!.Children[0];
            Assert.That(tile.Background, Is.Not.Null);
            Assert.That(Shown(host, "picture"), Is.EqualTo(6));
            try
            {
                Assert.That(host.Window.RunCommand("ui.icons.coloured", "off"), Is.True);
                Assert.That(tile.Background, Is.Null);
                string real = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "RetroCommander", "ui-settings.json");
                Assert.That(Themes.UiSettings.FileForTests, Is.Not.Null.And.Not.EqualTo(real));
                Assert.That(System.IO.File.ReadAllText(Themes.UiSettings.FileForTests!), Does.Contain("PlainIcons"), "saved in the tests' own file");
                Assert.That(Shown(host, "picture"), Is.EqualTo(0), "the section names are text only");
                Assert.That(Shown(host, "nav-group"), Is.EqualTo(6));
                Assert.That(box!.IsChecked, Is.False);
                box.IsChecked = true;
                Assert.That(tile.Background, Is.Not.Null);
                Assert.That(Shown(host, "picture"), Is.EqualTo(6));
            }
            finally
            {
                RetroFrame.Avalonia.Themes.ThemeManager.Instance.SetColouredIcons(true, persist: false);
            }
        }

        // Help, About opens the settings tab at its About section; no window of its own.
        [AvaloniaTest]
        public void HelpAbout_OpensSettingsAtAbout()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(host.Window.RunCommand("ui.about.open"), Is.True);
            Dispatcher.UIThread.RunJobs();
            Assert.That(host.Window.OwnedWindows.Count, Is.EqualTo(0), "no window of its own");
            Assert.That(host.Window.Settings, Is.Not.Null);
            Assert.That(host.Window.Settings!.Tab.SelectedSection, Is.EqualTo("About"));
        }

        // About is the last section of the settings and shows the version.
        [AvaloniaTest]
        public void Settings_LastSectionIsAbout()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(host.Window.RunCommand("ui.settings.open"), Is.True);
            Dispatcher.UIThread.RunJobs();
            host.Window.UpdateLayout();
            ListBox? list = null;
            using (System.Collections.Generic.IEnumerator<Avalonia.Visual> e = host.Window.Settings!.GetVisualDescendants().GetEnumerator())
            {
                while (e.MoveNext())
                    list = e.Current as ListBox ?? list;
            }

            list!.SelectedIndex = list.Items.Count - 1;
            Assert.That(host.Window.Settings!.Tab.SelectedSection, Is.EqualTo("About"));
            Dispatcher.UIThread.RunJobs();
            host.Window.UpdateLayout();
            string shown = string.Empty;
            using (System.Collections.Generic.IEnumerator<Avalonia.Visual> e = host.Window.Settings!.GetVisualDescendants().GetEnumerator())
            {
                while (e.MoveNext())
                    shown += (e.Current as TextBlock)?.Text + "\n";
            }

            Assert.That(shown, Does.Contain("Version " + RetroCommander.Core.BuildIdentity.Version));
        }

        // How many parts of one sort are visible in the side panel: "tile" an item's icon, "section" a section heading,
        // "picture" a heading with its colour picture, or else a RetroFrame class name ("nav-full" an item's name,
        // "nav-group" a heading's caption).
        private static int Shown(MainWindowTestHost host, string what)
        {
            int n = 0;

            // The menu's rows are put on screen by the layout.
            host.Window.UpdateLayout();
            using System.Collections.Generic.IEnumerator<Avalonia.Visual> e = host.Window.NavigationSidebar.GetVisualDescendants().GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current is not Control { IsEffectivelyVisible: true } t)
                    continue;
                bool counted = what switch
                {
                    "tile" => t is ItemTile,
                    "section" => t is SideNavGroup,
                    "picture" => t is TextBlock { Text: { } caption } && t.Classes.Contains("nav-group") && caption.Contains("  "),
                    _ => t.Classes.Contains(what),
                };
                if (counted)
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
