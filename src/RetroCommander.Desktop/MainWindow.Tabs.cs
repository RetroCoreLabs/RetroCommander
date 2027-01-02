//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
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

        // The move of the home folder (UI style guide sections 13 and 17), the same move as the Storage page's button.
        // It copies and keeps the old folder, so nothing is lost and nothing is asked; the folder picked on the page is
        // here the folder given. The move runs away from the screen's thread, so the command starts it and the
        // Storage section, opened for it, shows the result.
        AddCommand("ui.storage.move", "Moves the whole home folder to a new or empty folder, given as a full path; the old one is kept. Settings opens at Storage, which shows the result.", new[] { "folder" }, v =>
        {
            string folder = v[0] ?? string.Empty;
            if (!System.IO.Path.IsPathFullyQualified(folder))
                throw new ArgumentException("The folder is a full path, for example D:\\RetroCommander.");
            OpenSettings();
            _settingsPage!.Tab.SelectedSection = SettingsPage.StorageTitle;
            StorageMove = _settingsPage.Storage.MoveAsync(folder);
            return "Moving the home folder to " + folder + "; the Storage section of the settings shows the result.";
        });
    }

    /// <summary>
    /// Gets the last move of the home folder started by the <c>ui.storage.move</c> command, or null when none was started.
    /// </summary>
    /// <remarks>
    /// The move sets the new home first and writes the note that names it (data-root.json, through a side file) after,
    /// on a background thread. Something that must not run until the move is over (a test that deletes the folders)
    /// waits for this task, not for the new home to show (its cleanup met the side file on a build machine).
    /// </remarks>
    internal Task<RetroFrame.Storage.MoveResult?>? StorageMove { get; private set; }

    private void OpenSettings()
    {
        if (_settingsPage == null)
        {
            _settingsPage = SettingsMaker();
            _settingsPage.Logger = _logger;
            _settingsPage.SetModeInUse(_factory.DefaultMountMode);
            _settingsPage.Tab.SaveCommand = _commands["ui.settings.save"];
            _settingsPage.Tab.CancelCommand = _commands["ui.settings.cancel"];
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

    /// <summary>
    /// Lets the window close without the question about unsaved settings, for a stop that comes from the system: nobody may
    /// be there to answer, and the system ends a program that waits. Settings that were not saved are not kept.
    /// </summary>
    internal void LeaveWithoutAsking() => _leaveSettings = true;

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

    // True for Save, false for Don't save, null for Cancel (also Esc and the window's X); RetroFrame's blocking window.
    private async Task<bool?> AskSaveAsync()
    {
        string? answer = await Dialogs.AskAsync(this, new DialogRequest
        {
            AppName = "RetroCommander",
            Kind = DialogKind.Question,
            Heading = "Save changes to the settings?",
            Text = "The settings have changes that are not saved.",
            Buttons = new[] { "Save", "Don't save" },
        });
        return answer == null ? null : answer == "Save";
    }

    /// <summary>
    /// Says which settings files were copied from the old place, and which stay there because the new place had no
    /// room: one line each in the log, and one note on screen.
    /// </summary>
    /// <param name="moved">
    /// The files copied, or kept in the old place, at this start.
    /// </param>
    /// <param name="folders">
    /// The folders, for the old and the new place.
    /// </param>
    /// <returns>
    /// A task that ends when the note is closed.
    /// </returns>
    internal Task ReportMovedSettingsAsync(IReadOnlyList<RetroFrame.Storage.CopyResult> moved, RetroFrame.Storage.AppFolders folders)
    {
        List<string> names = new List<string>(moved.Count);
        List<string> kept = new List<string>();
        for (int i = 0; i < moved.Count; i++)
        {
            RetroFrame.Storage.CopyResult r = moved[i];
            if (r.Outcome == RetroFrame.Storage.CopyOutcome.NotEnoughSpace)
            {
                kept.Add(r.Name + ": needs " + Size(r.Needed) + ", " + Size(r.Free) + " free");
                _logger?.LogWarning("Settings not moved: " + r.Name + " needs " + Size(r.Needed) + " and only " + Size(r.Free)
                                    + " is free in " + folders.Settings + "; it is still used from " + r.UsePath);
            }
            else
            {
                names.Add(r.Name);
                _logger?.LogInfo("Settings moved: copied " + r.Name + " from " + folders.Old + " to " + r.NewPath);
            }
        }

        // A file that could not be moved is a warning: it is still read and written in the old place.
        if (kept.Count != 0)
        {
            return Dialogs.AskAsync(this, new DialogRequest
            {
                AppName = "RetroCommander",
                Kind = DialogKind.Question,
                Heading = "Not enough space in " + folders.Settings,
                Text = "These settings files stay in " + folders.Old + " and are still used from there. Free some space and "
                       + "restart RetroCommander to move them." + (names.Count != 0 ? " The others were copied." : string.Empty),
                Items = kept,
                Cancel = "Close",
            });
        }

        return Dialogs.AskAsync(this, new DialogRequest
        {
            AppName = "RetroCommander",
            Kind = DialogKind.Information,
            Heading = "The settings are now in " + folders.Settings,
            Text = "They were copied from " + folders.Old + ". The old files are kept as a backup; RetroCommander no longer uses them.",
            Items = names,
            Cancel = "Close",
        });
    }

    // A size in plain words for the note: bytes, KB, MB or GB (1024 each step).
    private static string Size(long bytes)
    {
        if (bytes < 1024)
            return bytes.ToString(System.Globalization.CultureInfo.CurrentCulture) + " bytes";
        string[] units = { "KB", "MB", "GB", "TB" };
        double value = bytes;
        int unit = -1;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return value.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture) + " " + units[unit];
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
            if (Tabs.SelectedKey != FilesTab)
            {
                SetStatus("Show the Files tab first");
                return "The Files tab is not showing (ui_tab_show shows it).";
            }

            string? whyNot = _commands[name].Unavailable?.Invoke();
            if (whyNot != null)
                SetError(whyNot);
            return whyNot;
        };
    }
}
