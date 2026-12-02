//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using RetroFrame.Avalonia.Controls;

namespace RetroCommander.Desktop;

// The tabs of the work area: the two panes ("Files", always there) and the settings (UI style guide section 4).
public partial class MainWindow
{
    private const string FilesTab = "files";
    private const string SettingsTab = "settings";

    private SettingsPage? _settingsPage;

    // True once the question about unsaved settings was answered with "go on".
    private bool _leaveSettings;

    // True while that question is on screen, so a second close does not ask again.
    private bool _askingAboutSettings;

    /// <summary>
    /// Makes the settings page. Tests give one of their own, so they never read or write the user's settings.
    /// </summary>
    /// <returns>
    /// The page.
    /// </returns>
    internal delegate SettingsPage MakeSettings();

    /// <summary>
    /// Gets or sets how the settings page is made.
    /// </summary>
    internal MakeSettings SettingsMaker { get; set; } = () => new SettingsPage();

    /// <summary>
    /// Gets the settings page, or null when its tab is closed.
    /// </summary>
    internal SettingsPage? Settings => _settingsPage;

    /// <summary>
    /// Gets the work area's tabs.
    /// </summary>
    internal PageTabs Tabs { get; } = new PageTabs { PageMargin = new Avalonia.Thickness(12) };

    private void SetUpTabs()
    {
        // The panes move from the frame into the first tab.
        Frame.Work = null;
        Frame.WorkMargin = new Avalonia.Thickness(0);
        Frame.Work = Tabs;
        Tabs.Open(FilesTab, "Files", FilesPage, pinned: true);
        Tabs.MayClose = MayCloseTab;
        Tabs.Closed += OnTabClosed;
        Closing += OnClosingWithSettings;

        AddCommand("ui.tab.show", "Shows a tab of the work area: files or settings.", new[] { "tab" }, v =>
        {
            if (v[0] != FilesTab && (v[0] != SettingsTab || _settingsPage == null))
                throw new ArgumentException("There is no open tab " + v[0] + ".");
            Tabs.Show(v[0]!);
            return null;
        });
        AddCommand("ui.settings.save", "Saves the settings and closes their tab.", SaveSettings);
        AddCommand("ui.settings.cancel", "Throws the settings' changes away and closes their tab.", CancelSettings);
        AddCommand("ui.settings.set", "Sets a field of the settings; ui_state lists the fields of the section showing.", new[] { "field", "value" }, v =>
        {
            if (_settingsPage == null)
                throw new ArgumentException("The settings are not open.");
            SetField(_settingsPage, "The settings", v[0]!, v[1]!);
            return null;
        });
    }

    private void OpenSettings()
    {
        if (_settingsPage == null)
        {
            _settingsPage = SettingsMaker();
            _settingsPage.Logger = _logger;
            _settingsPage.SetModeInUse(_factory.DefaultMountMode);
            _settingsPage.SaveButton.Command = _commands["ui.settings.save"];
            _settingsPage.CancelButton.Command = _commands["ui.settings.cancel"];
            _leaveSettings = false;
        }

        Tabs.Open(SettingsTab, "Settings", _settingsPage);
    }

    private void SaveSettings()
    {
        if (_settingsPage != null && _settingsPage.TrySave())
            Tabs.Close(SettingsTab);
    }

    private void CancelSettings()
    {
        _leaveSettings = true;
        Tabs.Close(SettingsTab);
    }

    private bool MayCloseTab(string key)
    {
        if (key != SettingsTab || _leaveSettings || _settingsPage is not { HasChanges: true })
            return true;
        _ = AskAboutSettingsAsync(thenClose: false);
        return false;
    }

    private void OnTabClosed(string key)
    {
        _settingsPage?.Release();
        _settingsPage = null;
        _leaveSettings = false;
    }

    private void OnClosingWithSettings(object? sender, WindowClosingEventArgs e)
    {
        if (_leaveSettings || _settingsPage is not { HasChanges: true })
            return;
        e.Cancel = true;
        _ = AskAboutSettingsAsync(thenClose: true);
    }

    // "Save changes?" for a tab or a program closed with unsaved settings.
    private async Task AskAboutSettingsAsync(bool thenClose)
    {
        if (_askingAboutSettings)
            return;
        _askingAboutSettings = true;
        bool? save;
        try
        {
            Tabs.Show(SettingsTab);
            save = await AskSaveAsync();
        }
        finally
        {
            _askingAboutSettings = false;
        }

        if (save == null || _settingsPage == null)
            return;
        if (save == true && !_settingsPage.TrySave())
            return;

        _leaveSettings = true;
        Tabs.Close(SettingsTab);
        if (thenClose)
            Close();
    }

    // True for Save, false for Don't save, null for Cancel (also Esc and the window's X).
    private async Task<bool?> AskSaveAsync()
    {
        Button save = new Button { Content = "Save", MinWidth = 80, IsDefault = true };
        Button drop = new Button { Content = "Don't save", MinWidth = 80 };
        Button cancel = new Button { Content = "Cancel", MinWidth = 80, IsCancel = true };
        StackPanel buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 12,
            Children = { save, drop, cancel },
        };
        Window dialog = new Window
        {
            Title = "Save changes?",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(16),
                Spacing = 16,
                Children = { new TextBlock { Text = "The settings have changes that are not saved.", TextWrapping = Avalonia.Media.TextWrapping.Wrap }, buttons },
            },
        };
        save.Click += (_, _) => dialog.Close(true);
        drop.Click += (_, _) => dialog.Close(false);
        cancel.Click += (_, _) => dialog.Close(null);
        dialog.Opened += (_, _) => save.Focus();
        return await dialog.ShowDialog<bool?>(this);
    }

    // The commands that work on the panes; they are refused while another tab shows, so nothing is copied or deleted
    // that is not on screen.
    private static bool NeedsFiles(string name)
        => name != "ui.image.new" && name != "ui.pane.read"
           && (name.StartsWith("ui.file.", StringComparison.Ordinal) || name.StartsWith("ui.folder.", StringComparison.Ordinal)
               || name.StartsWith("ui.pane.", StringComparison.Ordinal) || name.StartsWith("ui.path.", StringComparison.Ordinal)
               || name.StartsWith("ui.disk.", StringComparison.Ordinal) || name.StartsWith("ui.image.", StringComparison.Ordinal));

    private UiCommand.WhyNot? Refusal(string name)
    {
        if (!NeedsFiles(name))
            return null;
        return () =>
        {
            if (Tabs.SelectedKey == FilesTab)
                return null;
            SetStatus("Show the Files tab first");
            return "The Files tab is not showing (ui_tab_show shows it).";
        };
    }
}
