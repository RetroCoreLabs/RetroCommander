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
    private readonly OptionForm _form;
    private readonly SharedSettingsStore _shared;
    private readonly SavedConnectionStore _saved;

    // The saved connection whose settings are shown, so its values fill the form.
    private SavedConnection? _shownSaved;

    /// <summary>
    /// Gets or sets the program's log, which the opened source writes its connects, refusals and
    /// errors to; null for none.
    /// </summary>
    internal RetroCommander.Core.Logging.IRetroCommanderLogger? Log { get; set; }

    /// <summary>
    /// Gets whether a connection was saved, so the sidebar's list is to be shown again.
    /// </summary>
    internal bool SavedChanged { get; private set; }
    private TextBox? _imagePathBox;

    /// <summary>
    /// Creates the window with every kind RetroIO's file-source package offers.
    /// </summary>
    public MountDialog() : this(new FileSourceConnections(), new SharedSettingsStore(), new SavedConnectionStore())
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
    /// <param name="shared">
    /// Where the settings a kind shares between its connections are kept.
    /// </param>
    /// <param name="saved">
    /// Where the connections the user saved are kept.
    /// </param>
    public MountDialog(FileSourceConnections connections, SharedSettingsStore shared, SavedConnectionStore saved)
    {
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _shared = shared ?? throw new ArgumentNullException(nameof(shared));
        _saved = saved ?? throw new ArgumentNullException(nameof(saved));
        InitializeComponent();
        _form = new OptionForm(SettingsGrid);

        // Where a kept password goes: the computer's safe store when there is one, else the
        // encrypted file, which the text in the window calls not secure.
        if (_saved.SecretPlace != null)
            KeepPasswordWarning.Text = "The password is kept in the " + _saved.SecretPlace + ", which only your user account can read. Leave this off to be asked for the password at every connect.";
        FillSaved(null);
        SavedCombo.SelectionChanged += (s, e) => ShowSaved();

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
    internal Control? EditorFor(string id) => _form.EditorFor(id);

    /// <summary>
    /// Gives the text box for the disk image path, for tests; null unless that entry is chosen.
    /// </summary>
    internal TextBox? ImagePathBox => _imagePathBox;

    private IFileSourceKind? SelectedKind => (KindCombo.SelectedItem as ComboBoxItem)?.Tag as IFileSourceKind;

    private void ShowSettings()
    {
        _form.Clear();
        _imagePathBox = null;
        StatusText.Text = string.Empty;

        IFileSourceKind? kind = SelectedKind;
        SavedConnection? saved = _shownSaved != null && kind != null && string.Equals(_shownSaved.KindId, kind.Id, StringComparison.OrdinalIgnoreCase) ? _shownSaved : null;
        SavePanel.IsVisible = kind != null;
        if (saved == null)
        {
            _shownSaved = null;
            SaveNameBox.Text = string.Empty;
            KeepPasswordCheck.IsChecked = false;
        }

        if (kind == null)
        {
            SharedButton.IsVisible = false;
            KindDescriptionText.Text = "A disk image file on this computer. Its format is found from its contents.";
            _imagePathBox = new TextBox { PlaceholderText = "Path to the image file", MinWidth = 200 };
            _form.AddPlain("File:", _imagePathBox, BrowseButton(_imagePathBox));
            return;
        }

        KindDescriptionText.Text = kind.Description;

        // A kind whose settings are shared by all its connections (RetroIO's ISharedSettingsKind)
        // gets a button for them, named as RetroIO names them.
        if (kind is ISharedSettingsKind shared)
        {
            SharedButton.Content = shared.SharedSettingsName + "...";
            ToolTip.SetTip(SharedButton, shared.SharedSettingsDescription);
            SharedButton.IsVisible = true;
        }
        else
        {
            SharedButton.IsVisible = false;
        }

        IReadOnlyList<OptionDescription> options = kind.ConnectionOptions;
        for (int i = 0; i < options.Count; i++)
        {
            OptionDescription d = options[i];

            // A folder on this computer can be picked with the system's folder window. Chosen by
            // RetroIO's shared folder setting and the kind's group, not by the kind's name.
            bool browse = kind.Group == FileSourceGroup.Local && d.Id == ConnectionSettings.PathId && d.Kind != OptionKind.Flag && d.Kind != OptionKind.Choice;
            if (browse)
            {
                TextBox? box = null;
                Button button = new Button { Content = "Browse...", Classes = { "fluent-button" } };
                box = (TextBox)_form.Add(d, ValueOf(saved, d), button);
                button.Click += async (s, e) => await BrowseAsync(box);
            }
            else
            {
                _form.Add(d, ValueOf(saved, d));
            }
        }

        if (saved != null)
        {
            SaveNameBox.Text = saved.Name;
            KeepPasswordCheck.IsChecked = saved.KeepsSecrets;
            if (!saved.KeepsSecrets)
                StatusText.Text = "Give the password; it is not kept for this connection.";
        }
    }

    // A saved connection's value for a setting, or RetroIO's default.
    private static string ValueOf(SavedConnection? saved, OptionDescription d)
    {
        return saved != null && saved.Values.TryGetValue(d.Id, out string? v) ? v : d.Default;
    }

    // Lists the saved connections, with the first entry meaning "a new one".
    private void FillSaved(string? select)
    {
        SavedCombo.Items.Clear();
        SavedCombo.Items.Add(new ComboBoxItem { Content = "(a new connection)" });
        List<SavedConnection> all;
        try
        {
            all = _saved.All();
        }
        catch (System.IO.InvalidDataException ex)
        {
            // A kept password that cannot be read back is said, not hidden.
            all = new List<SavedConnection>();
            StatusText.Text = ex.Message;
        }

        int chosen = 0;
        for (int i = 0; i < all.Count; i++)
        {
            // A saved connection of a kind RetroIO no longer offers is not listed.
            if (_connections.Find(all[i].KindId) == null)
                continue;

            SavedCombo.Items.Add(new ComboBoxItem { Content = all[i].Name, Tag = all[i] });
            if (select != null && string.Equals(all[i].Name, select, StringComparison.OrdinalIgnoreCase))
                chosen = SavedCombo.Items.Count - 1;
        }

        SavedCombo.SelectedIndex = chosen;
    }

    private void ShowSaved()
    {
        SavedConnection? saved = (SavedCombo.SelectedItem as ComboBoxItem)?.Tag as SavedConnection;
        RemoveSavedButton.IsEnabled = saved != null;
        if (saved == null)
            return;

        _shownSaved = saved;
        int before = KindCombo.SelectedIndex;
        Select(saved.KindId);
        if (KindCombo.SelectedIndex == before)
            ShowSettings();
    }

    /// <summary>
    /// Picks a saved connection by name, for the sidebar and for tests.
    /// </summary>
    /// <param name="name">
    /// The name it was saved under.
    /// </param>
    /// <returns>
    /// True when it was found.
    /// </returns>
    internal bool SelectSaved(string name)
    {
        for (int i = 1; i < SavedCombo.Items.Count; i++)
        {
            if ((SavedCombo.Items[i] as ComboBoxItem)?.Tag is SavedConnection c && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                SavedCombo.SelectedIndex = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether the chosen connection can open without asking anything: it is saved with its
    /// password kept, and RetroIO finds its settings good.
    /// </summary>
    internal bool IsComplete
    {
        get
        {
            IFileSourceKind? kind = SelectedKind;
            return kind != null && _shownSaved != null && _shownSaved.KeepsSecrets && FileSourceConnections.Check(kind, _form.Values()) == null;
        }
    }

    /// <summary>
    /// Sets the name to save under and whether the password is kept, for tests.
    /// </summary>
    /// <param name="name">
    /// The name, or empty not to save.
    /// </param>
    /// <param name="keepPassword">
    /// Whether the password is kept.
    /// </param>
    internal void SetSaveAs(string name, bool keepPassword)
    {
        SaveNameBox.Text = name;
        KeepPasswordCheck.IsChecked = keepPassword;
    }

    /// <summary>
    /// Gets whether the warning about a kept password is shown, for tests.
    /// </summary>
    internal bool WarnsAboutKeptPassword => KeepPasswordWarning.IsVisible;

    private void OnKeepPasswordChanged(object? sender, RoutedEventArgs e)
    {
        KeepPasswordWarning.IsVisible = KeepPasswordCheck.IsChecked == true;
    }

    private void OnRemoveSavedClick(object? sender, RoutedEventArgs e)
    {
        if ((SavedCombo.SelectedItem as ComboBoxItem)?.Tag is SavedConnection c)
        {
            _saved.Remove(c.Name);
            SavedChanged = true;
            _shownSaved = null;
            FillSaved(null);
            StatusText.Text = "Forgot the saved connection " + c.Name + ".";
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
    internal bool IsShown(string id) => _form.IsShown(id);

    private Button BrowseButton(TextBox box)
    {
        Button button = new Button { Content = "Browse...", Classes = { "fluent-button" } };
        button.Click += async (s, e) => await BrowseAsync(box);
        return button;
    }

    private async void OnSharedClick(object? sender, RoutedEventArgs e)
    {
        if (SelectedKind is ISharedSettingsKind shared)
        {
            SharedSettingsDialog dialog = new SharedSettingsDialog(shared, _shared);
            await dialog.ShowDialog(this);
        }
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
        Dictionary<string, string> values = _form.Values();

        // Settings this kind shares between all its connections come first; when they are not
        // good yet, RetroIO's reason is shown and the button for them is where to fix it.
        string? problem = _shared.Apply(kind) ?? FileSourceConnections.Check(kind, values);
        if (problem != null)
        {
            StatusText.Text = problem;
            return;
        }

        OpenButton.IsEnabled = false;
        StatusText.Text = "Connecting...";
        try
        {
            FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, values, Log);
            Choice = new MountChoice(panel, null);
            StatusText.Text = string.Empty;

            // Saved only once it opened, so a mistyped host is never kept.
            string name = (SaveNameBox.Text ?? string.Empty).Trim();
            if (name.Length > 0)
            {
                bool keep = KeepPasswordCheck.IsChecked == true;
                _saved.Save(kind, name, values, keep);
                Log?.LogInfo("Saved the connection " + name + (keep ? ", with its password" : ", without its password"));
                SavedChanged = true;
            }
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
