//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop;

/// <summary>
/// The window for the settings a kind of source shares between all its connections, such as the
/// link a network of machines is reached through.
/// </summary>
/// <remarks>
/// <para><b>Built from RetroIO</b></para>
/// The title, the text and the settings are the kind's own (<see cref="ISharedSettingsKind"/>),
/// with a setting under a choice shown only for that choice (<see cref="OptionForm"/>). No kind
/// is named here.
/// <para><b>Save</b></para>
/// RetroIO checks the values first; a refusal is shown and nothing is kept. Good values are kept
/// in <see cref="SharedSettingsStore"/> and given to the kind the next time it opens.
/// </remarks>
public partial class SharedSettingsDialog : Window
{
    private readonly ISharedSettingsKind _kind;
    private readonly SharedSettingsStore _store;
    private readonly OptionForm _form;

    /// <summary>
    /// Creates the window for a kind with no kind; for the XAML designer only.
    /// </summary>
    public SharedSettingsDialog()
    {
        InitializeComponent();
        _kind = null!;
        _store = null!;
        _form = new OptionForm(SettingsGrid);
    }

    /// <summary>
    /// Creates the window for one kind's shared settings.
    /// </summary>
    /// <param name="kind">
    /// The kind.
    /// </param>
    /// <param name="store">
    /// Where the values are kept.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="kind"/> or <paramref name="store"/> is null.
    /// </exception>
    public SharedSettingsDialog(ISharedSettingsKind kind, SharedSettingsStore store)
    {
        _kind = kind ?? throw new ArgumentNullException(nameof(kind));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        InitializeComponent();
        _form = new OptionForm(SettingsGrid);

        Title = kind.SharedSettingsName;
        HeaderText.Text = kind.SharedSettingsName;
        DescriptionText.Text = kind.SharedSettingsDescription;

        Dictionary<string, string> kept = store.Get(kind.Id);
        IReadOnlyList<OptionDescription> options = kind.SharedSettingsOptions;
        for (int i = 0; i < options.Count; i++)
        {
            OptionDescription d = options[i];
            _form.Add(d, kept.TryGetValue(d.Id, out string? v) ? v : d.Default);
        }
    }

    /// <summary>
    /// Gets a value indicating whether the values were saved.
    /// </summary>
    public bool Saved { get; private set; }

    /// <summary>
    /// Gives the editor for one setting, for tests.
    /// </summary>
    /// <param name="id">
    /// RetroIO's id.
    /// </param>
    /// <returns>
    /// The editor, or null.
    /// </returns>
    internal Control? EditorFor(string id) => _form.EditorFor(id);

    /// <summary>
    /// Tells whether one setting is on the screen now, for tests.
    /// </summary>
    /// <param name="id">
    /// RetroIO's id.
    /// </param>
    /// <returns>
    /// True when it is shown.
    /// </returns>
    internal bool IsShown(string id) => _form.IsShown(id);

    /// <summary>
    /// Checks the values with RetroIO and keeps them when they are good.
    /// </summary>
    /// <returns>
    /// True when they were kept.
    /// </returns>
    internal bool Save()
    {
        Dictionary<string, string> values = _form.Values();
        string? problem = _kind.CheckSharedSettings(values);
        if (problem != null)
        {
            StatusText.Text = problem;
            return false;
        }

        _store.Set(_kind.Id, values);
        Saved = true;
        return true;
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (Save())
        {
            Close();
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
