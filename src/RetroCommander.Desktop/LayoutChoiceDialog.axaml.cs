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
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;

namespace RetroCommander.Desktop;

/// <summary>
/// Asks which machine a disk image comes from, when RetroIO's drivers say it could be more than one.
/// </summary>
/// <remarks>
/// <para>
/// Each row is one of RetroIO's candidates: the machine, the layout's name, how sure RetroIO is,
/// and its reason. The advanced part shows the driver's own settings for typing a layout in, each
/// with the editor its kind calls for (<see cref="OptionEditor"/>). Nothing here names a machine.
/// </para>
/// <para>
/// Open opens the image with the choice. A choice RetroIO refuses is shown in the window, which
/// stays open. The choice is kept for the image unless "Remember" is cleared.
/// </para>
/// </remarks>
public partial class LayoutChoiceDialog : Window
{
    private readonly string _imagePath = string.Empty;
    private readonly IReadOnlyList<LayoutOffer> _offers = Array.Empty<LayoutOffer>();
    private readonly LayoutMemory? _memory;
    private readonly bool _readOnly;
    private readonly List<(OptionDescription Description, Control Control)> _custom = new();

    /// <summary>
    /// Creates an empty window. Meant for the XAML loader only.
    /// </summary>
    public LayoutChoiceDialog()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Creates the window for one image.
    /// </summary>
    /// <param name="imagePath">
    /// The image file.
    /// </param>
    /// <param name="offers">
    /// RetroIO's candidates, surest first (<see cref="LayoutChooser.Find"/>); at least one.
    /// </param>
    /// <param name="memory">
    /// Where the choice is kept, or null to keep nothing.
    /// </param>
    /// <param name="readOnly">
    /// True to open the image without writing.
    /// </param>
    public LayoutChoiceDialog(string imagePath, IReadOnlyList<LayoutOffer> offers, LayoutMemory? memory, bool readOnly) : this()
    {
        _imagePath = imagePath;
        _offers = offers;
        _memory = memory;
        _readOnly = readOnly;
        HeaderText.Text = System.IO.Path.GetFileName(imagePath);

        for (int i = 0; i < offers.Count; i++)
        {
            LayoutCandidate c = offers[i].Candidate;
            string reason = c.Reason.Length > 0 ? " - " + c.Reason : string.Empty;
            LayoutList.Items.Add(new ListBoxItem
            {
                Content = c.Machine + ": " + c.Name + "  (" + Certainty(c.Certainty) + reason + ")",
                Tag = offers[i],
            });
        }

        LayoutList.SelectedIndex = 0;

        // The typed-in layout belongs to the driver of the first candidate; every candidate of one
        // image comes from the same kind of disk in practice, and the first is the surest.
        IReadOnlyList<OptionDescription> options = offers[0].Provider.CustomLayoutOptions;
        CustomExpander.IsVisible = options.Count > 0;
        for (int i = 0; i < options.Count; i++)
        {
            OptionDescription d = options[i];
            Control editor = OptionEditor.Make(d, d.Default);
            _custom.Add((d, editor));
            CustomGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            TextBlock label = new TextBlock { Text = d.Label + ":", Classes = { "fluent-text-secondary" }, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            ToolTip.SetTip(label, d.Description);
            ToolTip.SetTip(editor, d.Description);
            Grid.SetRow(label, i);
            Grid.SetRow(editor, i);
            Grid.SetColumn(editor, 1);
            CustomGrid.Children.Add(label);
            CustomGrid.Children.Add(editor);
        }
    }

    /// <summary>
    /// Gets the opened image, or null until Open worked.
    /// </summary>
    public DriverAdapterFileSystemPanel? Panel { get; private set; }

    /// <summary>
    /// Gives the editor for one advanced setting, for tests.
    /// </summary>
    /// <param name="id">
    /// RetroIO's id for the setting.
    /// </param>
    /// <returns>
    /// The editor, or null.
    /// </returns>
    internal Control? CustomEditorFor(string id)
    {
        for (int i = 0; i < _custom.Count; i++)
        {
            if (_custom[i].Description.Id == id)
            {
                return _custom[i].Control;
            }
        }

        return null;
    }

    /// <summary>
    /// Opens the image with what is chosen, keeps the choice, and sets <see cref="Panel"/>.
    /// </summary>
    internal void OpenChoice()
    {
        StatusText.Text = string.Empty;
        LayoutOffer offer = UseCustomCheck.IsChecked == true || LayoutList.SelectedItem == null
            ? _offers[0]
            : (LayoutOffer)((ListBoxItem)LayoutList.SelectedItem).Tag!;
        RememberedLayout remembered = new RememberedLayout { FileSystemType = offer.FileSystemType };
        try
        {
            if (UseCustomCheck.IsChecked == true)
            {
                Dictionary<string, string> values = new(StringComparer.Ordinal);
                for (int i = 0; i < _custom.Count; i++)
                {
                    string? v = OptionEditor.Read(_custom[i].Description, _custom[i].Control);
                    if (v != null)
                    {
                        values[_custom[i].Description.Id] = v;
                    }
                }

                Panel = LayoutChooser.Open(_imagePath, offer.Provider, null, values, _readOnly);
                remembered.Custom = values;
            }
            else
            {
                Panel = LayoutChooser.Open(_imagePath, offer.Provider, offer.Candidate.Id, null, _readOnly);
                remembered.LayoutId = offer.Candidate.Id;
            }
        }
        catch (ArgumentException ex)
        {
            StatusText.Text = "Cannot open it that way: " + ex.Message;
            return;
        }

        if (RememberCheck.IsChecked == true && _memory != null)
        {
            _memory.Set(_imagePath, remembered);
        }
    }

    private static string Certainty(LayoutCertainty c)
    {
        switch (c)
        {
            case LayoutCertainty.Sure:
                return "sure";
            case LayoutCertainty.Likely:
                return "likely";
            default:
                return "possible";
        }
    }

    private void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        OpenChoice();
        if (Panel != null)
        {
            Close(Panel);
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }
}
