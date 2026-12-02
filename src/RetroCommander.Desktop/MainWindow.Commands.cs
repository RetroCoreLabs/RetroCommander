//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RetroCommander.Desktop.Controls;
using RetroCommander.Desktop.ViewModels;
using RetroFrame.Avalonia.Controls;

namespace RetroCommander.Desktop;

// The main window's named commands (UI style guide section 13). The menu, the F-key row and the keyboard all run
// the same command: a menu item or key button carries the command's name in its Tag, and the key handler runs it
// by name. A name that does not exist fails at start-up, so a menu item can never silently do nothing.
public partial class MainWindow
{
    private readonly Dictionary<string, UiCommand> _commands = new();

    /// <summary>
    /// Runs one of the window's named commands.
    /// </summary>
    /// <param name="name">
    /// The command's name, for example <c>ui.file.copy</c>.
    /// </param>
    /// <returns>
    /// True when the command exists and was run.
    /// </returns>
    internal bool RunCommand(string name)
    {
        if (!_commands.TryGetValue(name, out UiCommand? command))
            return false;

        command.Execute(null);
        return true;
    }

    private void AddCommand(string name, UiCommand.Run run) => _commands.Add(name, new UiCommand(name, run));

    // Fills the command table and gives every menu item and F-key button its command.
    private void SetUpCommands()
    {
        AddCommand("ui.help.open", () => OnF1Help(null, null));
        AddCommand("ui.image.new", () => OnF2NewImage(null, null));
        AddCommand("ui.file.view", () => OnF3View(null, null));
        AddCommand("ui.file.edit", () => _ = OnF4EditAsync());
        AddCommand("ui.file.copy", () => _ = OnF5CopyAsync());
        AddCommand("ui.file.move", () => _ = OnF6MoveAsync());
        AddCommand("ui.file.rename", () => OnRenameClick(null, new RoutedEventArgs()));
        AddCommand("ui.folder.new", () => _ = OnF7MkdirAsync());
        AddCommand("ui.file.delete", () => _ = OnF8DeleteAsync());
        AddCommand("ui.mount.open", () => OnF9Mount(null, null));
        AddCommand("ui.app.quit", () => OnF10Quit(null, null));
        AddCommand("ui.settings.open", () => OnSettingsClick(null, new RoutedEventArgs()));
        AddCommand("ui.image.convert", () => OnConvertDiskImageClick(null, new RoutedEventArgs()));
        AddCommand("ui.disk.info", () => OnDiskInfoClick(null, new RoutedEventArgs()));
        AddCommand("ui.disk.ndfsinfo", () => OnNdfsDiskInfoClick(null, new RoutedEventArgs()));
        AddCommand("ui.disk.listing", () => OnListingClick(null, new RoutedEventArgs()));
        AddCommand("ui.pane.refresh", () => OnRefreshClick(null, new RoutedEventArgs()));
        AddCommand("ui.pane.back", () => GoBack(_leftPanelActive));
        AddCommand("ui.pane.up", UpInActivePane);
        AddCommand("ui.pane.switch", SwitchPane);
        AddCommand("ui.path.edit", FocusActivePath);
        AddCommand("ui.sidepanel.open", () => Frame.SidePanelState = SidePanelState.Open);
        AddCommand("ui.sidepanel.narrow", () => Frame.SidePanelState = SidePanelState.Narrow);
        AddCommand("ui.sidepanel.hide", () => Frame.SidePanelState = SidePanelState.Hidden);
        AddCommand("ui.log.open", () => OnLogClick(null, new RoutedEventArgs()));
        AddCommand("ui.formats.open", () => OnSupportedFormatsClick(null, new RoutedEventArgs()));
        AddCommand("ui.about.open", () => OnAboutClick(null, new RoutedEventArgs()));

        AddCommand("ui.error.dismiss", () => Frame.ErrorMessage = null);
        Frame.DismissErrorCommand = _commands["ui.error.dismiss"];

        GiveCommands(AppMenu.Items);
        if (KeyGrid.Children is { } keys)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] is Button button && button.Tag is string name)
                    button.Command = _commands[name];
            }
        }

        Frame.SettingsCommand = _commands["ui.settings.open"];
        MountsMenu.SubmenuOpened += (_, _) => FillMountsMenu();
    }

    private void GiveCommands(ItemCollection items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is not MenuItem item)
                continue;

            if (item.Tag is string name)
                item.Command = _commands[name];
            GiveCommands(item.Items);
        }
    }

    // Lists what is mounted under the Mounts menu's fixed "Mount..." entry, each with Open and Unmount. The sidebar's
    // Mounts section is the list, so the menu and the sidebar always agree.
    private void FillMountsMenu()
    {
        while (MountsMenu.Items.Count > 2)
            MountsMenu.Items.RemoveAt(MountsMenu.Items.Count - 1);

        System.Collections.ObjectModel.ObservableCollection<SidebarItemViewModel> mounts = NavigationSidebar.ViewModel.MountsSection.Items;
        if (mounts.Count == 0)
        {
            MountsMenu.Items.Add(new MenuItem { Header = "Nothing is mounted", IsEnabled = false });
            return;
        }

        for (int i = 0; i < mounts.Count; i++)
        {
            SidebarItemViewModel mount = mounts[i];
            // An underscore in a menu text marks the access key; a doubled one is a plain underscore.
            MenuItem entry = new MenuItem { Header = mount.Name.Replace("_", "__") };
            MenuItem open = new MenuItem { Header = "_Open in the active pane" };
            open.Click += (_, _) => OnSidebarItemSelected(null, new SidebarItemSelectedEventArgs(mount, _leftPanelActive));
            MenuItem unmount = new MenuItem { Header = "_Unmount" };
            unmount.Click += (_, _) => OnSidebarUnmountRequested(null, new SidebarItemSelectedEventArgs(mount));
            entry.Items.Add(open);
            entry.Items.Add(unmount);
            MountsMenu.Items.Add(entry);
        }
    }

    private void UpInActivePane()
    {
        if (_leftPanelActive)
            OnLeftUpClick(null, new RoutedEventArgs());
        else
            OnRightUpClick(null, new RoutedEventArgs());
    }

    private void SwitchPane()
    {
        SetActivePanel(!_leftPanelActive);
        if (_leftPanelActive)
            LeftPanel.Focus();
        else
            RightPanel.Focus();
    }

    // The command a key runs, or null when the key is not one of ours. Function keys count only on their own:
    // Alt+F4 must close the window, not open the editor.
    private static string? CommandForKey(Key key, KeyModifiers modifiers)
    {
        if (modifiers == KeyModifiers.Control)
        {
            return key switch
            {
                Key.L => "ui.path.edit",
                Key.OemComma => "ui.settings.open",
                _ => null,
            };
        }

        // Tab keeps working with any other modifier, as before.
        if (key == Key.Tab)
            return "ui.pane.switch";
        if (modifiers != KeyModifiers.None)
            return null;

        return key switch
        {
            Key.F1 => "ui.help.open",
            Key.F2 => "ui.image.new",
            Key.F3 => "ui.file.view",
            Key.F4 => "ui.file.edit",
            Key.F5 => "ui.file.copy",
            Key.F6 => "ui.file.move",
            Key.F7 => "ui.folder.new",
            Key.F8 => "ui.file.delete",
            Key.F9 => "ui.mount.open",
            Key.F10 => "ui.app.quit",
            _ => null,
        };
    }

    // Midnight Commander style keyboard shortcuts
    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        string? name = CommandForKey(e.Key, e.KeyModifiers);
        if (name != null && RunCommand(name))
            e.Handled = true;
    }
}
