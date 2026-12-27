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
    private TextBox? _sizeBox;
    private bool _filling;
    private bool _writing;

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
        string size = _draft.InUnit(piece.Size) + " " + _draft.Unit;
        if (piece.Partition is not { } partition)
        {
            return (piece.IsFree ? "Free room - " : "Files that are in no partition - ") + size;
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
                Text = _pieces[i].IsFree ? "Free" : partition == null ? "Files" : _draft.NameOf(partition),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Border field = new Border { Child = name, Margin = new Thickness(1), Cursor = new Cursor(StandardCursorType.Hand) };
            bool selected = i == PieceList.SelectedIndex;
            field.Bind(Border.BackgroundProperty, this.GetResourceObservable(selected ? "UiAccentBrush" : _pieces[i].IsFree ? "UiWindowBrush" : "UiRaisedBrush"));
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
        IReadOnlyList<string> moved = _draft.MovesFiles();
        MovedText.Text = string.Join(", ", moved) + " will be moved with the files, to close the gap. If this breaks off, for example by a power cut, a partition can be damaged.";
        MovedText.IsVisible = moved.Count > 0;
        IReadOnlyList<string> renamed = _draft.ChangesNames();
        RenamedText.Text = string.Join(", ", renamed) + " will get another name, and the files stay in it: this disk names its partitions by their place.";
        RenamedText.IsVisible = renamed.Count > 0;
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
        _sizeBox = null;
        DraftPiece? piece = Selected;
        bool changeable = _draft.Table.WhyNotChangeable.Length == 0;
        AddButton.IsVisible = piece is { IsFree: true } && changeable;
        DeleteButton.IsVisible = piece is { Partition: not null } && changeable;
        if (piece is { IsTaken: false })
        {
            TextBox size = new TextBox { Name = "SizeBox", Text = _draft.InUnit(piece.Size), IsEnabled = changeable };
            AddField("Size in " + _draft.Unit + ":", size, null);
            if (piece.Partition is { } partition)
            {
                _sizeBox = size;
                size.IsEnabled = changeable && !_draft.HasOneSize(partition);
                OnChange(size, () => Change(partition, () => Resize(partition, size)));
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
            OnChange(control, () => Change(partition, () => Set(partition, setting.Id, OptionEditor.Read(setting, control) ?? string.Empty)));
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
                // A new text box reports its first text as a change a moment after it is made. Taking that for typing would
                // take away the message of an error that was just shown.
                string? last = box.Text;
                box.TextChanged += (_, _) =>
                {
                    if (box.Text != last)
                    {
                        last = box.Text;
                        changed();
                    }
                };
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
        if (box.Text != _draft.InUnit(partition.Size) && PartitionDraft.ParseSize(box.Text ?? string.Empty, _draft.Unit) is { } bytes)
        {
            _draft.Resize(partition, bytes);
        }
    }

    // Another type can bring another size, and the size field follows it.
    private void Set(DraftPartition partition, string id, string value)
    {
        long before = partition.Size;
        _draft.Set(partition, id, value);
        if (_sizeBox != null && Selected?.Partition == partition)
        {
            _sizeBox.IsEnabled = !_draft.HasOneSize(partition);
            if (partition.Size != before)
            {
                _sizeBox.Text = _draft.InUnit(partition.Size);
            }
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
        if (Selected is not { IsFree: true } piece)
        {
            return;
        }

        string typed = (FieldGrid.Children[1] as TextBox)?.Text ?? string.Empty;
        long? size = typed == _draft.InUnit(piece.Size) ? piece.Size : PartitionDraft.ParseSize(typed, _draft.Unit);
        if (size == null)
        {
            ProblemText.Text = "The size is a number of " + _draft.Unit + ".";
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
        _writing = true;
        try
        {
            Written = true;
            Progress<double> progress = new(part =>
            {
                WriteProgress.IsVisible = true;
                WriteProgress.Value = part;
            });
            NotFormatted = await Task.Run(() => _draft.Write(progress));
            _writing = false;
            Close();
        }
        catch (Exception ex)
        {
            // The draft has read the disk again, so the window shows what is there now.
            _writing = false;
            IsEnabled = true;
            WriteProgress.IsVisible = false;
            Select(null);
            ProblemText.Text = "Writing failed: " + ex.Message;
            ProblemText.IsVisible = true;
        }
    }

    /// <summary>
    /// Keeps the window open while the disk is being written: that goes on in the background and cannot be stopped.
    /// </summary>
    /// <param name="e">
    /// The closing, which is cancelled then.
    /// </param>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        e.Cancel |= _writing;
        base.OnClosing(e);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close();
}
