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
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop;

/// <summary>
/// The window that opens a file server, a folder or a disk image into a panel.
/// </summary>
/// <remarks>
/// <para><b>Built from RetroIO, never from a list of its own</b></para>
/// The entries are the source kinds RetroIO offers a file manager (<see cref="FileSourceConnections"/>),
/// each with RetroIO's name and description, and the settings shown for one are that kind's
/// connection settings, each with the editor its kind calls for (<see cref="OptionEditor"/>). A
/// kind RetroIO adds appears here with no change to this window.
/// <para><b>Open connects at once</b></para>
/// Settings are checked against RetroIO's descriptions first, then RetroIO connects. A wrong host
/// or password is shown in the window, which stays open so it can be corrected.
/// <para><b>Disk images</b></para>
/// The last entry takes a disk image file. It is opened the way a double-click opens one, with the
/// format found by the drivers and the main window's choice of layout.
/// </remarks>
public partial class MountDialog : Window
{
    private readonly FileSourceConnections _connections;
    private readonly List<Setting> _settings = new();
    private TextBox? _imagePathBox;

    /// <summary>
    /// Creates the window with every kind RetroIO's file-source package offers.
    /// </summary>
    public MountDialog() : this(new FileSourceConnections())
    {
    }

    /// <summary>
    /// Creates the window with the given kinds.
    /// </summary>
    /// <param name="connections">
    /// The kinds to offer and the way to open them.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="connections"/> is null.
    /// </exception>
    public MountDialog(FileSourceConnections connections)
    {
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        InitializeComponent();

        IReadOnlyList<IFileSourceKind> kinds = _connections.Offered;
        for (int i = 0; i < kinds.Count; i++)
        {
            KindCombo.Items.Add(new ComboBoxItem { Content = kinds[i].Name, Tag = kinds[i] });
        }

        KindCombo.Items.Add(new ComboBoxItem { Content = DiskImageName });
        KindCombo.SelectionChanged += (s, e) => ShowSettings();
        KindCombo.SelectedIndex = 0;
    }

    /// <summary>
    /// The name of the entry that opens a disk image file.
    /// </summary>
    internal const string DiskImageName = "Disk image file";

    /// <summary>
    /// Gets what the window opened: an open server or folder, or a disk image file to open.
    /// </summary>
    /// <remarks>
    /// Also the window's result. Null when it was cancelled.
    /// </remarks>
    public MountChoice? Choice { get; private set; }

    /// <summary>
    /// Picks an entry by the kind's id, for tests.
    /// </summary>
    /// <param name="id">
    /// RetroIO's id for the kind, or null for the disk image entry.
    /// </param>
    internal void Select(string? id)
    {
        for (int i = 0; i < KindCombo.Items.Count; i++)
        {
            IFileSourceKind? kind = (KindCombo.Items[i] as ComboBoxItem)?.Tag as IFileSourceKind;
            if ((id == null && kind == null) || (kind != null && string.Equals(kind.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                KindCombo.SelectedIndex = i;
                return;
            }
        }

        throw new ArgumentException("No entry for '" + id + "'.", nameof(id));
    }

    /// <summary>
    /// Gives the editor for one setting of the selected kind, for tests.
    /// </summary>
    /// <param name="id">
    /// RetroIO's id for the setting.
    /// </param>
    /// <returns>
    /// The editor, or null when the kind has no such setting.
    /// </returns>
    internal Control? EditorFor(string id)
    {
        for (int i = 0; i < _settings.Count; i++)
        {
            if (_settings[i].Description.Id == id)
            {
                return _settings[i].Control;
            }
        }

        return null;
    }

    /// <summary>
    /// Gives the text box for the disk image path, for tests; null unless that entry is chosen.
    /// </summary>
    internal TextBox? ImagePathBox => _imagePathBox;

    private IFileSourceKind? SelectedKind => (KindCombo.SelectedItem as ComboBoxItem)?.Tag as IFileSourceKind;

    private void ShowSettings()
    {
        SettingsGrid.Children.Clear();
        SettingsGrid.RowDefinitions.Clear();
        _settings.Clear();
        _imagePathBox = null;
        StatusText.Text = string.Empty;

        IFileSourceKind? kind = SelectedKind;
        int row = 0;
        if (kind == null)
        {
            KindDescriptionText.Text = "A disk image file on this computer. Its format is found from its contents.";
            _imagePathBox = new TextBox { Watermark = "Path to the image file", MinWidth = 200 };
            AddRow(ref row, "File:", _imagePathBox, null, true);
            return;
        }

        KindDescriptionText.Text = kind.Description;
        IReadOnlyList<OptionDescription> options = kind.ConnectionOptions;
        for (int i = 0; i < options.Count; i++)
        {
            OptionDescription d = options[i];
            Control editor = OptionEditor.Make(d, d.Default);
            Setting setting = new Setting(d, editor);
            _settings.Add(setting);

            // A folder on this computer can be picked with the system's folder window. Chosen by
            // RetroIO's shared folder setting and the kind's group, not by the kind's name.
            bool browse = kind.Group == FileSourceGroup.Local && d.Id == ConnectionSettings.PathId;
            setting.Row = AddRow(ref row, d.Label + ":", editor, d.Description, browse);

            // A choice may open settings of its own (RetroIO's ShownWhenId); show or hide them
            // each time a choice or a tick box changes.
            if (editor is ComboBox list)
            {
                list.SelectionChanged += (s, e) => UpdateShown();
            }
            else if (editor is CheckBox check)
            {
                check.IsCheckedChanged += (s, e) => UpdateShown();
            }
        }

        UpdateShown();
    }

    // The values on the screen now, of the settings that are shown.
    private Dictionary<string, string> CurrentValues(bool shownOnly)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        for (int i = 0; i < _settings.Count; i++)
        {
            if (shownOnly && !_settings[i].Shown)
            {
                continue;
            }

            string? v = OptionEditor.Read(_settings[i].Description, _settings[i].Control);
            if (v != null)
            {
                values[_settings[i].Description.Id] = v;
            }
        }

        return values;
    }

    // Shows each setting only while the choice it belongs to is picked, as RetroIO describes it.
    private void UpdateShown()
    {
        IFileSourceKind? kind = SelectedKind;
        if (kind == null)
        {
            return;
        }

        Dictionary<string, string> values = CurrentValues(shownOnly: false);
        for (int i = 0; i < _settings.Count; i++)
        {
            bool shown = _settings[i].Description.IsShown(kind.ConnectionOptions, values);
            _settings[i].Shown = shown;
            for (int c = 0; c < _settings[i].Row.Count; c++)
            {
                _settings[i].Row[c].IsVisible = shown;
            }
        }
    }

    /// <summary>
    /// Tells whether one setting of the selected kind is on the screen now, for tests.
    /// </summary>
    /// <param name="id">
    /// RetroIO's id for the setting.
    /// </param>
    /// <returns>
    /// True when it is shown.
    /// </returns>
    internal bool IsShown(string id)
    {
        for (int i = 0; i < _settings.Count; i++)
        {
            if (_settings[i].Description.Id == id)
            {
                return _settings[i].Shown;
            }
        }

        return false;
    }

    private List<Control> AddRow(ref int row, string label, Control editor, string? help, bool browse)
    {
        List<Control> made = new List<Control>();
        SettingsGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        TextBlock labelBlock = new TextBlock
        {
            Text = label,
            Classes = { "fluent-text-secondary" },
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };
        if (!string.IsNullOrEmpty(help))
        {
            ToolTip.SetTip(labelBlock, help);
            ToolTip.SetTip(editor, help);
        }

        Grid.SetRow(labelBlock, row);
        Grid.SetColumn(labelBlock, 0);
        SettingsGrid.Children.Add(labelBlock);
        made.Add(labelBlock);
        Grid.SetRow(editor, row);
        Grid.SetColumn(editor, 1);
        SettingsGrid.Children.Add(editor);
        made.Add(editor);

        if (browse && editor is TextBox box)
        {
            Button button = new Button { Content = "Browse...", Classes = { "fluent-button" } };
            button.Click += async (s, e) => await BrowseAsync(box);
            Grid.SetRow(button, row);
            Grid.SetColumn(button, 2);
            SettingsGrid.Children.Add(button);
            made.Add(button);
        }

        row++;
        return made;
    }

    private async Task BrowseAsync(TextBox box)
    {
        if (SelectedKind == null)
        {
            // The filter lists every extension the registered drivers know, so a new driver
            // appears here without a change.
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose a disk image",
                AllowMultiple = false,
                FileTypeFilter = new List<FilePickerFileType>
                {
                    new FilePickerFileType("Disk images") { Patterns = KnownDiskImageTypes.GetFilePickerPatterns() },
                    new FilePickerFileType("All files") { Patterns = new[] { "*.*" } },
                },
            });
            if (files.Count > 0)
            {
                box.Text = files[0].Path.LocalPath;
            }

            return;
        }

        IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose a folder",
            AllowMultiple = false,
        });
        if (folders.Count > 0)
        {
            box.Text = folders[0].Path.LocalPath;
        }
    }

    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        await OpenAsync();
        if (Choice != null)
        {
            Close(Choice);
        }
    }

    /// <summary>
    /// Checks the settings, opens the source, and sets <see cref="Choice"/> when it worked.
    /// </summary>
    /// <returns>
    /// A task that ends when the source is open or the reason it is not is shown in the window.
    /// </returns>
    internal async Task OpenAsync()
    {
        IFileSourceKind? kind = SelectedKind;
        if (kind == null)
        {
            string path = (_imagePathBox?.Text ?? string.Empty).Trim();
            if (path.Length == 0 || !System.IO.File.Exists(path))
            {
                StatusText.Text = "Choose a disk image file that exists.";
                return;
            }

            Choice = new MountChoice(null, path);
            return;
        }

        // A hidden setting belongs to a choice not picked; RetroIO neither checks nor uses it.
        Dictionary<string, string> values = CurrentValues(shownOnly: true);

        string? problem = FileSourceConnections.Check(kind, values);
        if (problem != null)
        {
            StatusText.Text = problem;
            return;
        }

        OpenButton.IsEnabled = false;
        StatusText.Text = "Connecting...";
        try
        {
            FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, values);
            Choice = new MountChoice(panel, null);
            StatusText.Text = string.Empty;
        }
        catch (FileSourceException ex) when (ex.Error == FileSourceError.LoginRefused)
        {
            // The server refused the user or the password: the window stays open with them, to be
            // corrected and tried again.
            StatusText.Text = "The login was refused: " + ex.Message + " Give another user or password and open again.";
        }
        catch (FileSourceException ex)
        {
            StatusText.Text = "Could not open: " + ex.Message;
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException || ex is System.IO.IOException || ex is TimeoutException || ex is UnauthorizedAccessException)
        {
            StatusText.Text = "Could not open: " + ex.Message;
        }
        finally
        {
            OpenButton.IsEnabled = true;
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }

    // One connection setting with its editor.
    private sealed class Setting
    {
        public Setting(OptionDescription description, Control control)
        {
            Description = description;
            Control = control;
        }

        public OptionDescription Description { get; }

        public Control Control { get; }

        // The label, editor and any button on its row, hidden together.
        public List<Control> Row { get; set; } = new List<Control>();

        public bool Shown { get; set; } = true;
    }
}

/// <summary>
/// What the mount window opened: a server or folder already open in a panel, or a disk image file
/// for the main window to open.
/// </summary>
/// <param name="Panel">
/// The open server or folder, or null for a disk image.
/// </param>
/// <param name="ImagePath">
/// The disk image file, or null for a server or folder.
/// </param>
public sealed record MountChoice(FileSourcePanel? Panel, string? ImagePath);
