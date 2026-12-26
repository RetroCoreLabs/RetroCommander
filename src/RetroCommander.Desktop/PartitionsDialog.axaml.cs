//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using RetroCommander.Core.Services;
using RetroFrame.Avalonia.Controls;
using RetroIO.Storage.Core;

namespace RetroCommander.Desktop;

/// <summary>
/// Shows the partitions of a hard disk and changes them.
/// </summary>
/// <remarks>
/// <para>
/// The bar shows the whole disk, the list below it the same pieces in the same order. Every change goes into a
/// <see cref="PartitionDraft"/>; the disk is written only by the Write button, after a question when files get lost.
/// </para>
/// </remarks>
public partial class PartitionsDialog : Window
{
    private readonly PartitionDraft _draft = null!;
    private readonly List<Control> _formatFields = new();
    private IReadOnlyList<DraftPiece> _pieces = Array.Empty<DraftPiece>();
    private CheckBox? _formatCheck;
    private bool _filling;

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionsDialog"/> class. Used by the XAML tools only.
    /// </summary>
    public PartitionsDialog()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionsDialog"/> class.
    /// </summary>
    /// <param name="draft">
    /// The partitions of the disk.
    /// </param>
    /// <param name="disk">
    /// The name of the disk, for the top line.
    /// </param>
    public PartitionsDialog(PartitionDraft draft, string disk)
        : this()
    {
        _draft = draft;
        DiskText.Text = disk;
        string why = draft.Table.WhyNotChangeable;
        TableText.Text = draft.Table.Name + (why.Length > 0 ? ". " + why + "." : string.Empty);
        ShowPieces(null);
        PieceList.SelectedIndex = _pieces.Count > 0 ? 0 : -1;
    }

    /// <summary>
    /// Gets a value indicating whether the disk was written, also when it stopped half-way with an error.
    /// </summary>
    public bool Written { get; private set; }

    /// <summary>
    /// Gets the names of the partitions that were to be formatted but cannot be formatted here.
    /// </summary>
    public IReadOnlyList<string> NotFormatted { get; private set; } = Array.Empty<string>();

    private DraftPiece? Selected => PieceList.SelectedIndex >= 0 && PieceList.SelectedIndex < _pieces.Count ? _pieces[PieceList.SelectedIndex] : null;

    // Fills the bar and the list, and picks the same piece again without opening its fields anew: they are being typed in.
    private void ShowPieces(DraftPiece? keep)
    {
        _filling = true;
        _pieces = _draft.Pieces();
        List<string> rows = new();
        int at = -1;
        for (int i = 0; i < _pieces.Count; i++)
        {
            rows.Add(Describe(_pieces[i]));
            if (keep != null && _pieces[i].Partition == keep.Partition && _pieces[i].Start == keep.Start)
            {
                at = i;
            }
        }

        PieceList.ItemsSource = rows;
        PieceList.SelectedIndex = at;
        _filling = false;
        ShowBar();
        ShowCheck();
    }

    private string Describe(DraftPiece piece)
    {
        string size = PartitionDraft.ToMegabytes(piece.Size) + " MB";
        if (piece.Partition is not { } partition)
        {
            return "Free room - " + size;
        }

        string text = _draft.NameOf(partition) + " - " + size;
        for (int i = 0; i < _draft.Table.Settings.Count; i++)
        {
            OptionDescription setting = _draft.Table.Settings[i];
            if (setting.Kind == OptionKind.Choice)
            {
                text += " - " + setting.ChoiceLabel(partition.Setting(setting.Id));
            }
        }

        return text + (partition.Format ? " - will be formatted" : partition.HasFileSystem ? string.Empty : " - not formatted");
    }

    // One field for each piece, as wide as its part of the disk but never too narrow to click.
    private void ShowBar()
    {
        Bar.Children.Clear();
        Bar.ColumnDefinitions.Clear();
        for (int i = 0; i < _pieces.Count; i++)
        {
            int index = i;
            DraftPartition? partition = _pieces[i].Partition;
            Bar.ColumnDefinitions.Add(new ColumnDefinition(_pieces[i].Size, GridUnitType.Star) { MinWidth = 24 });
            TextBlock name = new TextBlock
            {
                Text = partition == null ? "Free" : _draft.NameOf(partition),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Border field = new Border { Child = name, Margin = new Thickness(1), Cursor = new Cursor(StandardCursorType.Hand) };
            bool selected = i == PieceList.SelectedIndex;
            field.Bind(Border.BackgroundProperty, this.GetResourceObservable(selected ? "UiAccentBrush" : partition == null ? "UiWindowBrush" : "UiRaisedBrush"));
            name.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(selected ? "UiOnAccentBrush" : partition == null ? "UiTextSecondaryBrush" : "UiTextBrush"));
            field.PointerPressed += (_, _) => PieceList.SelectedIndex = index;
            ToolTip.SetTip(field, Describe(_pieces[i]));
            Grid.SetColumn(field, i);
            Bar.Children.Add(field);
        }
    }

    // What is wrong with the changes and what they cost.
    private void ShowCheck()
    {
        IReadOnlyList<string> problems = _draft.Problems();
        ProblemText.Text = string.Join("\n", problems);
        ProblemText.IsVisible = problems.Count > 0;
        IReadOnlyList<string> lost = _draft.LosesFiles();
        LostText.Text = "Everything in " + string.Join(", ", lost) + " will be lost.";
        LostText.IsVisible = lost.Count > 0;
        WriteButton.IsEnabled = _draft.IsChanged && problems.Count == 0;
    }

    private void OnPieceSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_filling)
        {
            return;
        }

        ShowBar();
        ShowFields();
    }

    // The fields of the selected piece: for free room the size of a new partition, for a partition everything it has.
    private void ShowFields()
    {
        _filling = true;
        FieldGrid.Children.Clear();
        FieldGrid.RowDefinitions.Clear();
        _formatFields.Clear();
        _formatCheck = null;
        DraftPiece? piece = Selected;
        bool changeable = _draft.Table.WhyNotChangeable.Length == 0;
        AddButton.IsVisible = piece is { Partition: null } && changeable;
        DeleteButton.IsVisible = piece is { Partition: not null } && changeable;
        if (piece != null)
        {
            TextBox size = new TextBox { Name = "SizeBox", Text = PartitionDraft.ToMegabytes(piece.Size), IsEnabled = changeable };
            AddField("Size in MB:", size, null);
            if (piece.Partition is { } partition)
            {
                size.TextChanged += (_, _) => Change(partition, () => Resize(partition, size));
                AddSettings(partition, changeable);
                AddFormat(partition);
            }
        }

        _filling = false;
    }

    private void AddSettings(DraftPartition partition, bool changeable)
    {
        for (int i = 0; i < _draft.Table.Settings.Count; i++)
        {
            OptionDescription setting = _draft.Table.Settings[i];
            Control control = OptionEditor.Make(setting, partition.Setting(setting.Id));
            control.Name = setting.Id;
            control.IsEnabled = changeable;
            OnChange(control, () => Change(partition, () => _draft.Set(partition, setting.Id, OptionEditor.Read(setting, control) ?? string.Empty)));
            AddField(setting.Label + ":", control, setting.Description);
        }
    }

    private void AddFormat(DraftPartition partition)
    {
        CheckBox format = new CheckBox { Name = "FormatCheck", Content = "Format it: make an empty file system", IsChecked = partition.Format };
        format.IsCheckedChanged += (_, _) => Change(partition, () => partition.Format = format.IsChecked == true);
        _formatCheck = format;
        AddField(string.Empty, format, null);
        for (int i = 0; i < _draft.Table.FormatOptions.Count; i++)
        {
            OptionDescription option = _draft.Table.FormatOptions[i];
            Control control = OptionEditor.Make(option, partition.FormatValues.TryGetValue(option.Id, out string? given) ? given : option.Default);
            control.Name = option.Id;
            control.IsEnabled = partition.Format;
            OnChange(control, () => Change(partition, () => partition.FormatValues[option.Id] = OptionEditor.Read(option, control) ?? string.Empty));
            _formatFields.Add(control);
            AddField(option.Label + ":", control, option.Description);
        }
    }

    private static void OnChange(Control control, Action changed)
    {
        switch (control)
        {
            case TextBox box:
                box.TextChanged += (_, _) => changed();
                break;
            case ComboBox list:
                list.SelectionChanged += (_, _) => changed();
                break;
            case CheckBox check:
                check.IsCheckedChanged += (_, _) => changed();
                break;
        }
    }

    private void AddField(string label, Control control, string? help)
    {
        int row = FieldGrid.RowDefinitions.Count;
        FieldGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        TextBlock text = new TextBlock { Text = label, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        text.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("UiTextSecondaryBrush"));
        if (!string.IsNullOrEmpty(help))
        {
            ToolTip.SetTip(text, help);
            ToolTip.SetTip(control, help);
        }

        Grid.SetRow(text, row);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, 1);
        FieldGrid.Children.Add(text);
        FieldGrid.Children.Add(control);
    }

    // The size shown is rounded, so only a size that was typed is used; otherwise opening a partition would change it.
    private void Resize(DraftPartition partition, TextBox box)
    {
        if (box.Text != PartitionDraft.ToMegabytes(partition.Size) && PartitionDraft.FromMegabytes(box.Text ?? string.Empty) is { } bytes)
        {
            _draft.Resize(partition, bytes);
        }
    }

    // Makes one change, then shows what it does to the disk. Another size or file system switches the formatting on.
    private void Change(DraftPartition partition, Action change)
    {
        if (_filling)
        {
            return;
        }

        change();
        _filling = true;
        if (_formatCheck != null && Selected?.Partition == partition)
        {
            _formatCheck.IsChecked = partition.Format;
            for (int i = 0; i < _formatFields.Count; i++)
            {
                _formatFields[i].IsEnabled = partition.Format;
            }
        }

        // A text box reports its text a moment later, when another piece may be selected already. That one stays selected.
        ShowPieces(Selected);
    }

    private void OnAddClick(object? sender, RoutedEventArgs e)
    {
        if (Selected is not { Partition: null } piece)
        {
            return;
        }

        string typed = (FieldGrid.Children[1] as TextBox)?.Text ?? string.Empty;
        long? size = typed == PartitionDraft.ToMegabytes(piece.Size) ? piece.Size : PartitionDraft.FromMegabytes(typed);
        if (size == null)
        {
            ProblemText.Text = "The size is a number of MB.";
            ProblemText.IsVisible = true;
            return;
        }

        DraftPartition added = _draft.Add(piece, size.Value);
        Select(new DraftPiece(added.Start, added.Size, added));
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (Selected?.Partition is { } partition)
        {
            _draft.Remove(partition);
            Select(null);
        }
    }

    // After the pieces themselves have changed; without a piece the first one is picked.
    private void Select(DraftPiece? piece)
    {
        ShowPieces(piece);
        if (PieceList.SelectedIndex < 0 && _pieces.Count > 0)
        {
            _filling = true;
            PieceList.SelectedIndex = 0;
            _filling = false;
            ShowBar();
        }

        ShowFields();
    }

    private async void OnWriteClick(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<string> lost = _draft.LosesFiles();
        if (lost.Count > 0 && !await Dialogs.ConfirmAsync(this, new DialogRequest
        {
            AppName = "RetroCommander",
            Kind = DialogKind.Delete,
            Heading = "Write the partitions?",
            Text = "Everything in these partitions will be lost. This cannot be undone.",
            Items = lost,
            Buttons = new[] { "Write and lose the files" },
            Danger = true,
        }))
        {
            return;
        }

        IsEnabled = false;
        try
        {
            Written = true;
            NotFormatted = await Task.Run(_draft.Write);
            Close();
        }
        catch (Exception ex)
        {
            // The draft has read the disk again, so the window shows what is there now.
            IsEnabled = true;
            Select(null);
            ProblemText.Text = "Writing failed: " + ex.Message;
            ProblemText.IsVisible = true;
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close();
}
