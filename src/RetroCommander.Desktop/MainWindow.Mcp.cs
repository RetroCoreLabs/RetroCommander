//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using RetroCommander.Core;
using RetroCommander.Desktop.ViewModels;
using RetroFrame.Avalonia.Themes;

namespace RetroCommander.Desktop;

// What the MCP server reads and answers (UI style guide section 13): the state of the window by name, and the dialog
// that is open. It runs on the window's thread.
public partial class MainWindow
{
    private static readonly JsonSerializerOptions s_stateJson = new JsonSerializerOptions { WriteIndented = true };

    /// <summary>
    /// Gets the window's named commands.
    /// </summary>
    internal Dictionary<string, UiCommand> Commands => _commands;

    /// <summary>
    /// Runs a command for an MCP client. A question on screen must be answered first, as for the person at the window.
    /// </summary>
    /// <param name="tool">
    /// The tool's name: a command's name with underscores for dots.
    /// </param>
    /// <param name="arguments">
    /// The arguments by name, or null for none.
    /// </param>
    /// <returns>
    /// The command's answer, or the window's state when it has none.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Thrown, with a message fit to show, when the call cannot be done.
    /// </exception>
    internal string RunForMcp(string tool, IDictionary<string, JsonElement>? arguments)
    {
        string name = tool.Replace('_', '.');
        if (!_commands.TryGetValue(name, out UiCommand? command))
            throw new ArgumentException("There is no tool called " + tool + ".");

        Window top = TopWindow(this);
        if (top.IsDialog && name != "ui.state" && !name.StartsWith("ui.dialog.", StringComparison.Ordinal))
            throw new ArgumentException("The window '" + top.Title + "' is open and has to be answered first (ui_state shows it, ui_dialog_answer answers it).");

        string?[] values = new string?[command.Arguments.Length];
        int used = 0;
        for (int i = 0; i < values.Length; i++)
        {
            string argument = command.Arguments[i].TrimEnd('?');
            if (arguments != null && arguments.TryGetValue(argument, out JsonElement value))
            {
                values[i] = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
                used++;
            }
            else if (argument.Length == command.Arguments[i].Length)
            {
                throw new ArgumentException("The argument " + argument + " is missing.");
            }
        }

        if (arguments != null && arguments.Count > used)
            throw new ArgumentException(tool + " takes only: " + (values.Length == 0 ? "nothing" : string.Join(", ", command.Arguments)) + ".");

        return command.Invoke(values) ?? State();
    }

    /// <summary>
    /// Shows in the bottom row whether the MCP server runs, and an error in the red strip when it does not.
    /// </summary>
    /// <param name="text">
    /// The bottom row's text.
    /// </param>
    /// <param name="error">
    /// Why it does not run, or null.
    /// </param>
    internal void ShowMcp(string text, string? error)
    {
        McpText.Text = text;
        if (error != null)
            SetError(error);
    }

    private void SetUpMcpCommands()
    {
        AddCommand("ui.state", "Says what is on screen: window, panes, side panel, theme, status, error strip and open dialogs.", Array.Empty<string>(), _ => State());
        AddCommand("ui.pane.read", "Lists the rows of a pane: left or right; the active one when left out.", new[] { "pane?" }, v => Rows(IsLeft(v[0])));
        AddCommand("ui.pane.activate", "Makes a pane the active one: left or right.", new[] { "pane" }, v =>
        {
            SetActivePanel(IsLeft(v[0]));
            return null;
        });
        AddCommand("ui.pane.goto", "Opens a folder in a pane (left or right).", new[] { "path", "pane?" }, v =>
        {
            _ = GoToTypedPathAsync(v[0]!, IsLeft(v[1]));
            return null;
        });
        AddCommand("ui.pane.select", "Selects rows of a pane (left or right) by name; several names are separated by line breaks.", new[] { "names", "pane?" }, v =>
        {
            SelectRows(v[0]!, IsLeft(v[1]));
            return null;
        });
        AddCommand("ui.pane.sort", "Sorts a pane (left or right) by a column that can be sorted, named as its heading; the direction is up or down, up when left out.", new[] { "column", "direction?", "pane?" }, v =>
        {
            if (v[1] != null && v[1] != "up" && v[1] != "down")
                throw new ArgumentException("The direction is up or down.");
            DataGrid grid = IsLeft(v[2]) ? LeftPanel : RightPanel;
            for (int i = 0; i < grid.Columns.Count; i++)
            {
                DataGridColumn column = grid.Columns[i];
                if (column.Header as string != v[0] || string.IsNullOrEmpty(column.SortMemberPath))
                    continue;
                column.Sort(v[1] == "down" ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending);
                return null;
            }

            throw new ArgumentException("There is no column " + v[0] + " to sort by.");
        });
        AddCommand("ui.place.section", "Opens or folds a section of the side panel, named as its heading; the state is open or folded.", new[] { "section", "state" }, v =>
        {
            if (v[1] != "open" && v[1] != "folded")
                throw new ArgumentException("A section is open or folded.");
            SidebarSectionViewModel[] sections = Sections();
            for (int i = 0; i < sections.Length; i++)
            {
                if (sections[i].Title != v[0])
                    continue;
                sections[i].IsExpanded = v[1] == "open";
                return null;
            }

            throw new ArgumentException("There is no section " + v[0] + ".");
        });
        AddCommand("ui.place.open", "Opens a place of the side panel, by its name, in a pane (left or right).", new[] { "place", "pane?" }, v =>
        {
            OnSidebarItemSelected(null, new Controls.SidebarItemSelectedEventArgs(Place(v[0]!), IsLeft(v[1])));
            return null;
        });
        AddCommand("ui.place.unmount", "Unmounts a mount of the side panel, by its name.", new[] { "place" }, v =>
        {
            SidebarItemViewModel place = Place(v[0]!);
            if (place.ItemType != SidebarItemType.Mount)
                throw new ArgumentException(place.Name + " is not a mount.");
            OnSidebarUnmountRequested(null, new Controls.SidebarItemSelectedEventArgs(place));
            return null;
        });
        AddCommand("ui.place.properties", "Shows the properties of a place of the side panel, by its name.", new[] { "place" }, v =>
        {
            OnSidebarPropertiesRequested(null, new Controls.SidebarItemSelectedEventArgs(Place(v[0]!)));
            return null;
        });
        AddCommand("ui.place.pin", "Pins a place of the side panel to the favorites, or takes it off when it is pinned.", new[] { "place" }, v =>
        {
            NavigationSidebar.TogglePin(Place(v[0]!));
            return null;
        });
        AddCommand("ui.theme.set", "Sets the theme by its id; ui_state lists them.", new[] { "theme" }, v =>
        {
            if (!ThemeManager.Instance.SetTheme(v[0]!))
                throw new ArgumentException("There is no theme " + v[0] + ".");
            return null;
        });
        AddCommand("ui.icons.coloured", "Draws the items' icons in their own colours (on) or in the text colour (off).", new[] { "state" }, v =>
        {
            if (v[0] != "on" && v[0] != "off")
                throw new ArgumentException("The state is on or off.");
            ThemeManager.Instance.SetColouredIcons(v[0] == "on");
            return null;
        });
        AddCommand("ui.theme.mode.set", "Sets the theme mode: Light, Dark or FollowWindows.", new[] { "mode" }, v =>
        {
            if (!Enum.TryParse(v[0], true, out ThemeMode mode) || !Enum.IsDefined(mode))
                throw new ArgumentException("The mode is Light, Dark or FollowWindows.");
            ThemeManager.Instance.SetMode(mode);
            return null;
        });
        AddCommand("ui.window.move", "Moves the main window: x and y in screen pixels.", new[] { "x", "y" }, v =>
        {
            Position = new PixelPoint(Number(v[0]), Number(v[1]));
            return null;
        });
        AddCommand("ui.window.resize", "Sets the main window's width and height.", new[] { "width", "height" }, v =>
        {
            Width = Math.Max(MinWidth, Number(v[0]));
            Height = Math.Max(MinHeight, Number(v[1]));
            return null;
        });
        AddCommand("ui.window.state.set", "Sets the main window's state: Normal, Minimized or Maximized.", new[] { "state" }, v =>
        {
            if (!Enum.TryParse(v[0], true, out WindowState state) || !Enum.IsDefined(state))
                throw new ArgumentException("The state is Normal, Minimized or Maximized.");
            WindowState = state;
            return null;
        });
        AddCommand("ui.dialog.answer", "Presses a button of the window opened last, by the button's text.", new[] { "button" }, v =>
        {
            Press(v[0]!);
            return null;
        });
        AddCommand("ui.dialog.set", "Sets a field of the window opened last: a text, true or false for a check box, or the text of a choice. ui_state lists the fields.", new[] { "field", "value" }, v =>
        {
            Window top = TopOrRefuse();
            SetField(top, "The window '" + top.Title + "'", v[0]!, v[1]!);
            return null;
        });
    }

    // left, right, or null for the active pane.
    private bool IsLeft(string? pane)
    {
        if (string.IsNullOrEmpty(pane))
            return _leftPanelActive;
        if (pane.Equals("left", StringComparison.OrdinalIgnoreCase))
            return true;
        if (pane.Equals("right", StringComparison.OrdinalIgnoreCase))
            return false;
        throw new ArgumentException("The pane is left or right.");
    }

    private static int Number(string? text)
        => int.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int n)
            ? n
            : throw new ArgumentException("'" + text + "' is not a whole number.");

    private SidebarSectionViewModel[] Sections()
    {
        NavigationSidebarViewModel side = NavigationSidebar.ViewModel;
        return new[] { side.ThisPcSection, side.UserFoldersSection, side.FavoritesSection, side.RecentsSection, side.MountsSection, side.ServersSection };
    }

    private SidebarItemViewModel Place(string name)
    {
        SidebarSectionViewModel[] sections = Sections();
        for (int i = 0; i < sections.Length; i++)
        {
            for (int n = 0; n < sections[i].Items.Count; n++)
            {
                if (sections[i].Items[n].Name == name)
                    return sections[i].Items[n];
            }
        }

        throw new ArgumentException("There is no place called " + name + " in the side panel.");
    }

    private string Rows(bool left)
    {
        JsonArray rows = new JsonArray();
        // The grid's own view: the rows in the order they are on screen, also after a sort.
        if ((left ? LeftPanel : RightPanel).CollectionView is IEnumerable list)
        {
            IEnumerator e = list.GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current is FileEntryViewModel row)
                    rows.Add(new JsonObject { ["name"] = row.Name, ["kind"] = row.IsParentDirectory ? "up" : row.IsFolder ? "folder" : "file", ["size"] = row.Entry?.Size ?? 0 });
            }
        }

        return rows.ToJsonString(s_stateJson);
    }

    private void SelectRows(string names, bool left)
    {
        DataGrid grid = left ? LeftPanel : RightPanel;
        IList? list = grid.ItemsSource as IList;
        string[] wanted = names.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        List<object> found = new List<object>();
        for (int w = 0; w < wanted.Length; w++)
        {
            int before = found.Count;
            for (int i = 0; list != null && i < list.Count; i++)
            {
                if (list[i] is FileEntryViewModel row && row.Name == wanted[w])
                {
                    found.Add(row);
                    break;
                }
            }

            if (found.Count == before)
                throw new ArgumentException(wanted[w] + " is not listed in the pane.");
        }

        SetActivePanel(left);
        grid.SelectedItems.Clear();
        for (int i = 0; i < found.Count; i++)
            grid.SelectedItems.Add(found[i]);
    }

    private string State()
    {
        ThemeManager themes = ThemeManager.Instance;
        JsonArray ids = new JsonArray();
        for (int i = 0; i < themes.Themes.Count; i++)
            ids.Add(themes.Themes[i].Id);

        JsonObject places = new JsonObject();
        JsonArray folded = new JsonArray();
        SidebarSectionViewModel[] sections = Sections();
        for (int i = 0; i < sections.Length; i++)
        {
            JsonArray names = new JsonArray();
            for (int n = 0; n < sections[i].Items.Count; n++)
                names.Add(sections[i].Items[n].Name);
            places[sections[i].Title] = names;
            if (!sections[i].IsExpanded)
                folded.Add(sections[i].Title);
        }

        JsonArray windows = new JsonArray();
        AddWindows(this, windows);
        JsonObject state = new JsonObject
        {
            ["title"] = Title,
            ["version"] = BuildIdentity.Version,
            ["window"] = new JsonObject { ["x"] = Position.X, ["y"] = Position.Y, ["width"] = Width, ["height"] = Height, ["state"] = WindowState.ToString() },
            ["activePane"] = _leftPanelActive ? "left" : "right",
            ["left"] = PaneState(true),
            ["right"] = PaneState(false),
            ["tab"] = Tabs.SelectedKey,
            ["settings"] = _settingsPage == null || Tabs.SelectedKey != SettingsTab ? null : Describe(_settingsPage),
            ["sidePanel"] = Frame.SidePanelState.ToString(),
            ["sidePanelWidth"] = Frame.SidePanelWidth,
            ["places"] = places,
            ["foldedPlaces"] = folded,
            ["theme"] = new JsonObject { ["mode"] = themes.Mode.ToString(), ["active"] = themes.ActiveThemeId, ["colouredIcons"] = themes.ColouredIcons, ["all"] = ids },
            ["status"] = Frame.StatusText,
            ["error"] = Frame.ErrorMessage,
            ["openWindows"] = windows,
        };
        return state.ToJsonString(s_stateJson);
    }

    private JsonObject PaneState(bool left)
    {
        DataGrid grid = left ? LeftPanel : RightPanel;
        JsonArray selected = new JsonArray();
        for (int i = 0; i < grid.SelectedItems.Count; i++)
        {
            if (grid.SelectedItems[i] is FileEntryViewModel row)
                selected.Add(row.Name);
        }

        return new JsonObject
        {
            ["path"] = PanelOf(left)?.CurrentPath,
            ["fileSystem"] = PanelOf(left) is { } shown ? Core.Services.PanelAbilities.FileSystemName(shown) : null,
            ["summary"] = (left ? LeftPanelStatus : RightPanelStatus).Text,
            ["damage"] = (left ? LeftDamageStrip : RightDamageStrip).IsVisible ? (left ? LeftDamageText : RightDamageText).Text : null,
            ["canGoBack"] = (left ? BtnLeftBack : BtnRightBack).IsEnabled,
            ["selected"] = selected,
        };
    }

    // The window opened last, or the given window itself. A blocking dialog comes before a tool window.
    private static Window TopWindow(Window window)
    {
        for (int i = window.OwnedWindows.Count - 1; i >= 0; i--)
        {
            if (window.OwnedWindows[i].IsDialog)
                return TopWindow(window.OwnedWindows[i]);
        }

        return window.OwnedWindows.Count == 0 ? window : TopWindow(window.OwnedWindows[window.OwnedWindows.Count - 1]);
    }

    private static void AddWindows(Window owner, JsonArray windows)
    {
        for (int i = 0; i < owner.OwnedWindows.Count; i++)
        {
            Window window = owner.OwnedWindows[i];
            JsonObject shown = Describe(window);
            shown["title"] = window.Title;
            shown["blocking"] = window.IsDialog;
            windows.Add(shown);
            AddWindows(window, windows);
        }
    }

    // The texts, fields and buttons on screen in a window or page.
    private static JsonObject Describe(Visual root)
    {
        JsonArray texts = new JsonArray();
        JsonArray buttons = new JsonArray();
        JsonObject fields = new JsonObject();
        List<Control> controls = VisibleControls(root);
        for (int c = 0; c < controls.Count; c++)
        {
            Control control = controls[c];
            if (control is Button button && control is not ToggleButton)
                buttons.Add(ButtonText(button));
            else if (IsField(control))
                fields[FieldName(controls, c)] = FieldValue(control);
            else if (control is TextBlock { Text: { Length: > 0 } text })
                texts.Add(text);
        }

        return new JsonObject { ["texts"] = texts, ["fields"] = fields, ["buttons"] = buttons };
    }

    private static List<Control> VisibleControls(Visual root)
    {
        List<Control> controls = new List<Control>();
        using IEnumerator<Visual> e = root.GetVisualDescendants().GetEnumerator();
        while (e.MoveNext())
        {
            if (e.Current is Control { IsEffectivelyVisible: true } control)
                controls.Add(control);
        }

        return controls;
    }

    private static bool IsField(Control control) => control is TextBox or ToggleButton or SelectingItemsControl;

    // A field's own name, or its kind and number in the window when it has none.
    private static string FieldName(List<Control> controls, int index)
    {
        Control control = controls[index];
        if (!string.IsNullOrEmpty(control.Name) && !control.Name.StartsWith("PART_", StringComparison.Ordinal))
            return control.Name;
        int n = 1;
        for (int i = 0; i < index; i++)
        {
            if (controls[i].GetType() == control.GetType())
                n++;
        }

        return control.GetType().Name + n;
    }

    private static JsonNode? FieldValue(Control control) => control switch
    {
        // A password is never shown to a reader.
        TextBox { PasswordChar: not '\0' } => "(hidden)",
        TextBox box => box.Text,
        ToggleButton toggle => new JsonObject { ["text"] = ButtonText(toggle), ["checked"] = toggle.IsChecked },
        SelectingItemsControl list => new JsonObject { ["selected"] = list.SelectedIndex < 0 ? null : ItemText(list.SelectedItem), ["choices"] = Choices(list) },
        _ => null,
    };

    private static JsonArray Choices(SelectingItemsControl list)
    {
        JsonArray choices = new JsonArray();
        for (int i = 0; i < list.Items.Count; i++)
            choices.Add(ItemText(list.Items[i]));
        return choices;
    }

    private static string ItemText(object? item) => item switch
    {
        HeaderedContentControl { Header: not null } tab => tab.Header.ToString() ?? string.Empty,
        ContentControl { Content: not null } box => box.Content.ToString() ?? string.Empty,
        _ => item?.ToString() ?? string.Empty,
    };

    private static string ButtonText(Button button)
    {
        if (button.Content is string text)
            return text;
        string? spoken = AutomationProperties.GetName(button);
        if (!string.IsNullOrEmpty(spoken))
            return spoken;
        if (button.Content is TextBlock own)
            return own.Text ?? string.Empty;
        if (button.Content is Visual content)
        {
            using IEnumerator<Visual> e = content.GetVisualDescendants().GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current is TextBlock { Text: { Length: > 0 } inner })
                    return inner;
            }
        }

        return button.Name ?? string.Empty;
    }

    private Window TopOrRefuse()
    {
        Window top = TopWindow(this);
        return top != this ? top : throw new ArgumentException("No dialog or tool window is open.");
    }

    private void Press(string text)
    {
        Window top = TopOrRefuse();
        List<Control> controls = VisibleControls(top);
        for (int i = 0; i < controls.Count; i++)
        {
            if (controls[i] is Button button and not ToggleButton && ButtonText(button) == text)
            {
                if (!button.IsEffectivelyEnabled)
                    throw new ArgumentException("The button " + text + " is greyed out.");

                // A press as the mouse makes it: the button's own click, with everything that hangs on it.
                ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)).Invoke();
                return;
            }
        }

        throw new ArgumentException("The window '" + top.Title + "' has no button " + text + ".");
    }

    private static void SetField(Visual root, string where, string field, string value)
    {
        List<Control> controls = VisibleControls(root);
        for (int i = 0; i < controls.Count; i++)
        {
            Control control = controls[i];
            if (!IsField(control) || FieldName(controls, i) != field)
                continue;
            if (!control.IsEffectivelyEnabled || control is TextBox { IsReadOnly: true })
                throw new ArgumentException("The field " + field + " cannot be changed now.");

            if (control is TextBox box)
            {
                box.Text = value;
            }
            else if (control is ToggleButton toggle)
            {
                if (!bool.TryParse(value, out bool on))
                    throw new ArgumentException("The value of " + field + " is true or false.");
                toggle.IsChecked = on;
            }
            else if (control is SelectingItemsControl list)
            {
                for (int n = 0; n < list.Items.Count; n++)
                {
                    if (ItemText(list.Items[n]) == value)
                    {
                        list.SelectedIndex = n;
                        return;
                    }
                }

                throw new ArgumentException(field + " has no choice " + value + ".");
            }

            return;
        }

        throw new ArgumentException(where + " has no field " + field + ".");
    }
}
