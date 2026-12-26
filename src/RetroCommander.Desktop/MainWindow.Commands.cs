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
using RetroCommander.Core;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroCommander.Desktop.Controls;
using RetroCommander.Desktop.ViewModels;
using RetroFrame.Avalonia.Controls;
using RetroIO.Storage.Core;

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
    /// <param name="argument">
    /// The command's first argument, or null.
    /// </param>
    /// <returns>
    /// True when the command exists and was run.
    /// </returns>
    internal bool RunCommand(string name, string? argument = null)
    {
        if (!_commands.TryGetValue(name, out UiCommand? command))
            return false;

        command.Execute(argument);
        return true;
    }

    private void AddCommand(string name, string description, UiCommand.Run run) => _commands.Add(name, new UiCommand(name, description, run) { Refused = Refusal(name), Unavailable = Unavailability(name) });

    private void AddCommand(string name, string description, string[] arguments, UiCommand.RunWithArguments run)
        => _commands.Add(name, new UiCommand(name, description, arguments, run) { Refused = Refusal(name), Unavailable = Unavailability(name) });

    // Why a command has no use in the folder the active pane shows, by what its disk or server reports.
    private UiCommand.WhyNot? Unavailability(string name)
    {
        return name switch
        {
            "ui.file.rename" => () => WhyNotHere(DriverCapabilities.Rename | DriverCapabilities.RenameDirectory, "rename"),
            "ui.file.delete" => () => WhyNotHere(DriverCapabilities.Delete | DriverCapabilities.DeleteDirectory, "delete"),
            "ui.folder.new" => () => WhyNotHere(DriverCapabilities.CreateDirectory, "make a folder"),
            "ui.file.copy" => () => PanelOf(!_leftPanelActive) is { } target ? WhyNotCopy(target) : null,
            "ui.file.move" => () => PanelOf(_leftPanelActive) is { } source && PanelOf(!_leftPanelActive) is { } target ? WhyNotMove(source, target) : null,
            _ => null,
        };
    }

    private string? WhyNotHere(DriverCapabilities needed, string what)
        => PanelOf(_leftPanelActive) is { } panel ? PanelAbilities.WhyNot(panel, needed, what) : null;

    private static string? WhyNotCopy(IFileSystemPanel target) => PanelAbilities.WhyNot(target, DriverCapabilities.Write, "copy to the other pane");

    private static string? WhyNotMove(IFileSystemPanel source, IFileSystemPanel target)
        => PanelAbilities.WhyNot(source, DriverCapabilities.Delete, "move files away") ?? PanelAbilities.WhyNot(target, DriverCapabilities.Write, "move to the other pane");

    // After the active pane, its folder or its disk has changed.
    private void UpdateAvailableCommands()
    {
        foreach (UiCommand command in _commands.Values)
        {
            if (command.Unavailable != null)
                command.AskAgain();
        }
    }

    // What a command does in one pane.
    private delegate void InPane(bool left);

    // A command that works on a pane: left, right, or the active one when it is not said.
    private void AddPaneCommand(string name, string description, InPane run)
        => AddCommand(name, description + " The pane is left or right; the active one when left out.", new[] { "pane?" }, v =>
        {
            run(IsLeft(v[0]));
            return null;
        });

    private IFileSystemPanel? PanelOf(bool left) => left ? _leftPanel : _rightPanel;

    // Fills the command table and gives every menu item and F-key button its command.
    private void SetUpCommands()
    {
        AddCommand("ui.help.open", "Opens the help window.", () => OnF1Help(null, null));
        AddCommand("ui.image.new", "Opens the window that makes a new disk image.", () => OnF2NewImage(null, null));
        AddCommand("ui.file.view", "Views the selected file.", () => OnF3View(null, null));
        AddCommand("ui.file.edit", "Edits the selected file.", () => _ = OnF4EditAsync());
        AddCommand("ui.file.copy", "Copies the selected entries to the other pane.", () => _ = OnF5CopyAsync());
        AddCommand("ui.file.move", "Moves the selected entries to the other pane.", () => _ = OnF6MoveAsync());
        AddCommand("ui.file.rename", "Renames the selected entry.", () => OnRenameClick(null, new RoutedEventArgs()));
        AddCommand("ui.folder.new", "Makes a new folder.", () => _ = OnF7MkdirAsync());
        AddCommand("ui.file.delete", "Deletes the selected entries, after asking.", () => _ = OnF8DeleteAsync());
        AddCommand("ui.mount.open", "Opens the mount window.", () => OnF9Mount(null, null));
        AddCommand("ui.app.quit", "Quits RetroCommander.", () => OnF10Quit(null, null));
        AddCommand("ui.settings.open", "Opens the settings.", OpenSettings);
        AddPaneCommand("ui.image.convert", "Converts the selected disk image.", left => _ = ShowConvertDialogAsync(PanelOf(left), SelectedLocalFile(PanelOf(left))));
        AddPaneCommand("ui.disk.info", "Shows information about the disk in the pane.", left => _ = ShowDiskInfoAsync(PanelOf(left)));
        AddPaneCommand("ui.disk.ndfsinfo", "Shows the NDFS information of the disk in the pane.", left => _ = ShowNdfsDiskInfoAsync(PanelOf(left)));
        AddPaneCommand("ui.disk.listing", "Shows the directory listing drawn as the machine does.", left => _ = ShowListingAsync(PanelOf(left)));
        AddPaneCommand("ui.disk.partitions", "Shows and changes the partitions of the hard disk in the pane.", left => _ = ShowPartitionsAsync(PanelOf(left)));
        AddPaneCommand("ui.pane.enter", "Opens the selected row: a folder, the up row or a disk image.", left => _ = EnterSelectedAsync(left));

        // "Open Read/Write" / "Open Read Only" mount the selected disk image with an explicit mode, overriding the
        // automount preference for this one mount.
        AddPaneCommand("ui.image.open.readwrite", "Opens the selected disk image for reading and writing.", left => _ = OpenSelectedWithModeAsync(PanelOf(left), MountMode.ReadWrite, left));
        AddPaneCommand("ui.image.open.readonly", "Opens the selected disk image for reading only.", left => _ = OpenSelectedWithModeAsync(PanelOf(left), MountMode.ReadOnly, left));
        AddPaneCommand("ui.file.properties", "Shows the properties of the selected entry.", left => _ = ShowPropertiesAsync(PanelOf(left)));
        AddPaneCommand("ui.pane.login", "Logs in to the folder, where the source asks for a user.", left => _ = LogInAsAsync(PanelOf(left), left ? LeftPanel : RightPanel, left));
        AddPaneCommand("ui.pane.connection", "Connects or disconnects the pane's server.", left => _ = ToggleConnectionAsync(left));
        AddPaneCommand("ui.pane.refresh", "Reads the pane again.", RefreshPane);
        AddPaneCommand("ui.pane.back", "Goes back to the previous folder of the pane.", GoBack);
        AddPaneCommand("ui.pane.up", "Goes up one folder in the pane.", UpInPane);
        AddCommand("ui.pane.switch", "Makes the other pane the active one.", SwitchPane);
        AddCommand("ui.path.edit", "Puts the cursor in the active pane's path.", FocusActivePath);
        AddCommand("ui.sidepanel.set", "Sets the side panel: open, narrow or hidden.", new[] { "state" }, v =>
        {
            if (!System.Enum.TryParse(v[0], true, out SidePanelState state) || !System.Enum.IsDefined(state))
                throw new System.ArgumentException("The side panel is open, narrow or hidden.");
            Frame.SidePanelState = state;
            return null;
        });
        AddCommand("ui.sidepanel.width", "Sets the open side panel's width; never below 120.", new[] { "width" }, v =>
        {
            if (!double.TryParse(v[0], System.Globalization.CultureInfo.InvariantCulture, out double width) || !double.IsFinite(width))
                throw new System.ArgumentException("The width is a number.");
            Frame.SidePanelWidth = width;
            return null;
        });
        AddCommand("ui.log.open", "Opens the log window.", () => OnLogClick(null, new RoutedEventArgs()));
        AddCommand("ui.formats.open", "Shows the supported formats.", () => OnSupportedFormatsClick(null, new RoutedEventArgs()));
        AddCommand("ui.about.open", "Shows the About section of the settings.", ShowAbout);

        AddCommand("ui.error.dismiss", "Takes away the error strip.", () => Frame.ErrorMessage = null);
        Frame.DismissErrorCommand = _commands["ui.error.dismiss"];

        SetUpMcpCommands();

        GiveCommands(AppMenu.Items);
        GiveCommands(LeftPanel.ContextMenu!.Items);
        GiveCommands(RightPanel.ContextMenu!.Items);
        Button[] headers = { BtnLeftBack, BtnLeftUp, LeftConnectionButton, BtnLeftRefresh, BtnRightBack, BtnRightUp, RightConnectionButton, BtnRightRefresh };
        for (int i = 0; i < headers.Length; i++)
            headers[i].Command = _commands[(string)headers[i].Tag!];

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

    private void UpInPane(bool left)
    {
        if (left)
            OnLeftUpClick(null, new RoutedEventArgs());
        else
            OnRightUpClick(null, new RoutedEventArgs());
    }

    private async void RefreshPane(bool left)
    {
        if (left)
            await RefreshLeftPanelAsync();
        else
            await RefreshRightPanelAsync();

        UpdatePathBox(); // Update path after refresh
        SetStatus("Refreshed");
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
        // With the settings showing, Tab moves between their fields and the file keys do nothing.
        string? name = CommandForKey(e.Key, e.KeyModifiers);
        if (name != null && NeedsFiles(name) && Tabs.SelectedKey != FilesTab)
            return;
        if (name != null && RunCommand(name))
            e.Handled = true;
    }
}
