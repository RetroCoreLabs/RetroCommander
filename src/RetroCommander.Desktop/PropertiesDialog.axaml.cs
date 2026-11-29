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
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop
{
    /// <summary>
    /// Shows a file or folder: what every file has (name, size, dates), then the disk's own
    /// properties, with an editor for each one that can be changed.
    /// </summary>
    /// <remarks>
    /// <para><b>Built from RetroIO, never from a format</b></para>
    /// For a file on a disk image the rows, their labels, the kind of editor, the allowed values and
    /// whether a property can be changed all come from RetroIO's descriptions, through
    /// <see cref="FileProperties"/>. A yes/no property gets a tick box, a choice gets a list, any other
    /// kind a text box (masked for a password, with RetroIO's example greyed in an empty box). Apply
    /// sends every change at once through RetroIO's one change call; if any is refused, nothing
    /// changes and the message names the property. This window names no format; a property RetroIO
    /// describes badly is fixed in RetroIO.
    /// <para><b>A folder on this computer</b></para>
    /// It is not a RetroIO file source yet (RetroIO FILE-SOURCES.md moves it there), so its properties
    /// are listed as the panel gives them, without editors.
    /// <para>Opened by right-click Properties on either panel (MainWindow OnPropertiesClick). The
    /// sidebar's mount-properties window is a different thing: it shows the mount, not a file.</para>
    /// </remarks>
    public partial class PropertiesDialog : Window
    {
        private readonly IFileSource? _source;
        private readonly string _path = string.Empty;
        private readonly List<Editor> _editors = new List<Editor>();

        /// <summary>
        /// Creates an empty dialog with no entry shown. Meant for the XAML designer and loader only.
        /// </summary>
        public PropertiesDialog()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Creates the dialog for a file or folder that is not on a RetroIO file source, and lists the
        /// properties the panel gives for it.
        /// </summary>
        /// <param name="entry">
        /// The file or folder to show.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="entry"/> is null.
        /// </exception>
        public PropertiesDialog(IFileSystemEntry entry) : this()
        {
            ArgumentNullException.ThrowIfNull(entry);
            Title = "Properties - " + entry.Name;
            NameText.Text = entry.Name;
            PopulateStandardFields(entry);
            PopulatePanelProperties(entry);
        }

        /// <summary>
        /// Creates the dialog for a file on a disk image or server; call <see cref="LoadAsync"/>
        /// before showing it.
        /// </summary>
        /// <param name="entry">
        /// The file or folder to show.
        /// </param>
        /// <param name="source">
        /// The open disk or server it is on.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="entry"/> or <paramref name="source"/> is null.
        /// </exception>
        public PropertiesDialog(IFileSystemEntry entry, IFileSource source) : this()
        {
            ArgumentNullException.ThrowIfNull(entry);
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _path = entry.FullPath;
            Title = "Properties - " + entry.Name;
            NameText.Text = entry.Name;
            PopulateStandardFields(entry);
        }

        /// <summary>
        /// Gets a value indicating whether a property was changed while the dialog was open, so the
        /// caller knows to refresh its listing.
        /// </summary>
        public bool Changed { get; private set; }

        /// <summary>
        /// Reads the file's properties from the source and builds a row for each.
        /// </summary>
        /// <returns>
        /// A task that ends when the rows are built; a read that fails is shown in the window.
        /// </returns>
        public async Task LoadAsync()
        {
            if (_source == null)
            {
                return;
            }

            bool readOnly = _source.Describe().IsReadOnly;
            FilePropertyRow[] rows;
            try
            {
                rows = await FileProperties.ReadAsync(_source, _path);
            }
            catch (FileSourceException ex)
            {
                StatusText.Text = "Cannot read the properties: " + ex.Message;
                return;
            }

            BuildRows(rows, readOnly);
        }

        /// <summary>
        /// Gives the editor built for one property, for tests.
        /// </summary>
        /// <param name="key">
        /// The property key.
        /// </param>
        /// <returns>
        /// The tick box, list or text box, or null when the property is shown without an editor.
        /// </returns>
        internal Control? EditorFor(string key)
        {
            for (int i = 0; i < _editors.Count; i++)
            {
                if (_editors[i].Row.Key == key)
                {
                    return _editors[i].Control;
                }
            }

            return null;
        }

        /// <summary>
        /// Gives the text shown for one property, for tests.
        /// </summary>
        /// <param name="label">
        /// The label of the row.
        /// </param>
        /// <returns>
        /// The shown value, or null when there is no such row or the row has an editor.
        /// </returns>
        internal string? ShownFor(string label)
        {
            for (int i = 0; i + 1 < DetailsGrid.Children.Count; i++)
            {
                if (DetailsGrid.Children[i] is TextBlock l && l.Text == label + ":" && DetailsGrid.Children[i + 1] is TextBlock v)
                {
                    return v.Text;
                }
            }

            return null;
        }

        private void BuildRows(FilePropertyRow[] rows, bool readOnly)
        {
            DetailsGrid.Children.Clear();
            DetailsGrid.RowDefinitions.Clear();
            _editors.Clear();

            int row = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                FilePropertyRow r = rows[i];
                Control value = r.CanChange && !readOnly ? MakeEditor(r) : MakeText(r.Shown);
                AddRow(DetailsGrid, ref row, r.Label + ":", value, r.Description?.Description);
            }

            DetailsBorder.IsVisible = row > 0;
            ApplyButton.IsVisible = _editors.Count > 0;
            ReadOnlyText.IsVisible = readOnly && HasChangeable(rows);
        }

        private static bool HasChangeable(FilePropertyRow[] rows)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].CanChange)
                {
                    return true;
                }
            }

            return false;
        }

        // One editor per kind RetroIO describes; the kind, not the property, picks the control.
        private Control MakeEditor(FilePropertyRow r)
        {
            OptionDescription d = r.Description!;
            Control control;
            switch (d.Kind)
            {
                case OptionKind.Flag:
                    control = new CheckBox { IsChecked = string.Equals(r.Value, "true", StringComparison.OrdinalIgnoreCase) };
                    break;
                case OptionKind.Choice:
                    ComboBox list = new ComboBox { MinWidth = 200 };
                    for (int c = 0; c < d.Choices.Count; c++)
                    {
                        list.Items.Add(new ComboBoxItem { Content = d.ChoiceLabel(d.Choices[c]), Tag = d.Choices[c] });
                        if (d.Choices[c] == r.Value)
                        {
                            list.SelectedIndex = c;
                        }
                    }

                    control = list;
                    break;
                default:
                    // A secret starts empty and stays unchanged while empty: the old value is never
                    // put on the screen.
                    TextBox box = new TextBox
                    {
                        Text = d.Secret ? string.Empty : r.Value,
                        Watermark = d.Secret ? (r.Value.Length == 0 ? "(none)" : "(set) - type to change") : d.Hint,
                        MinWidth = 200,
                    };
                    if (d.Secret)
                    {
                        box.PasswordChar = '•';
                    }

                    control = box;
                    break;
            }

            _editors.Add(new Editor(r, control));
            return control;
        }

        private static string? ValueOf(Editor e)
        {
            switch (e.Control)
            {
                case CheckBox check:
                    return check.IsChecked == true ? "true" : "false";
                case ComboBox list:
                    return (list.SelectedItem as ComboBoxItem)?.Tag as string;
                case TextBox box:
                    string text = box.Text ?? string.Empty;
                    return e.Row.Description!.Secret && text.Length == 0 ? null : text;
                default:
                    return null;
            }
        }

        private async void OnApplyClick(object? sender, RoutedEventArgs e)
        {
            await ApplyAsync();
        }

        /// <summary>
        /// Sends every changed value to the source, then reads the properties back.
        /// </summary>
        /// <returns>
        /// A task that ends when the change is made or refused; the outcome is shown in the window.
        /// </returns>
        internal async Task ApplyAsync()
        {
            if (_source == null)
            {
                return;
            }

            Dictionary<string, string> changes = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < _editors.Count; i++)
            {
                string? v = ValueOf(_editors[i]);
                if (v != null && (v != _editors[i].Row.Value || _editors[i].Row.Description!.Secret))
                {
                    changes[_editors[i].Row.Key] = v;
                }
            }

            if (changes.Count == 0)
            {
                StatusText.Text = "Nothing to change.";
                return;
            }

            try
            {
                await FileProperties.ChangeAsync(_source, _path, changes);
            }
            catch (ArgumentException ex)
            {
                StatusText.Text = "Not changed: " + ex.Message;
                return;
            }
            catch (FileSourceException ex)
            {
                StatusText.Text = "Not changed: " + ex.Message;
                return;
            }

            Changed = true;
            await LoadAsync();
            StatusText.Text = "✓ Changed " + changes.Count + (changes.Count == 1 ? " property." : " properties.");
        }

        private void PopulateStandardFields(IFileSystemEntry entry)
        {
            int row = 0;
            AddRow(StandardGrid, ref row, "Name:", MakeText(entry.Name), null);
            AddRow(StandardGrid, ref row, "Location:", MakeText(entry.FullPath), null);
            AddRow(StandardGrid, ref row, "Type:", MakeText(entry.IsDirectory ? "Directory" : "File"), null);
            if (!entry.IsDirectory)
            {
                AddRow(StandardGrid, ref row, "Size:", MakeText(entry.Size.ToString("N0") + " bytes"), null);
            }

            AddRow(StandardGrid, ref row, "Created:", MakeText(FormatDate(entry.CreatedDate)), null);
            AddRow(StandardGrid, ref row, "Modified:", MakeText(FormatDate(entry.ModifiedDate)), null);
            AddRow(StandardGrid, ref row, "Accessed:", MakeText(FormatDate(entry.AccessedDate)), null);
        }

        private void PopulatePanelProperties(IFileSystemEntry entry)
        {
            IReadOnlyDictionary<string, object?> all = entry.Properties.GetAllProperties();
            int row = 0;
            using (IEnumerator<KeyValuePair<string, object?>> e = all.GetEnumerator())
            {
                while (e.MoveNext())
                {
                    if (e.Current.Value != null)
                    {
                        AddRow(DetailsGrid, ref row, e.Current.Key + ":", MakeText(OptionDescription.ToText(e.Current.Value)), null);
                    }
                }
            }

            // Nothing to show: hide the section rather than an empty header.
            DetailsBorder.IsVisible = row > 0;
        }

        private static string FormatDate(DateTime? date)
        {
            return date.HasValue ? date.Value.ToString("yyyy-MM-dd HH:mm:ss") : "(not set)";
        }

        private static TextBlock MakeText(string text)
        {
            return new TextBlock { Text = text, Classes = { "fluent-text" }, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        }

        private static void AddRow(Grid grid, ref int row, string label, Control value, string? help)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            TextBlock labelBlock = new TextBlock
            {
                Text = label,
                Classes = { "fluent-text-secondary" },
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            };
            if (!string.IsNullOrEmpty(help))
            {
                // RetroIO's own sentence about the property, on the label and on the editor.
                ToolTip.SetTip(labelBlock, help);
                ToolTip.SetTip(value, help);
            }

            Grid.SetRow(labelBlock, row);
            Grid.SetColumn(labelBlock, 0);
            grid.Children.Add(labelBlock);

            Grid.SetRow(value, row);
            Grid.SetColumn(value, 1);
            grid.Children.Add(value);
            row++;
        }

        private void OnCloseClick(object? sender, RoutedEventArgs e)
        {
            Close();
        }

        // One property with its editor.
        private sealed class Editor
        {
            public Editor(FilePropertyRow row, Control control)
            {
                Row = row;
                Control = control;
            }

            public FilePropertyRow Row { get; }

            public Control Control { get; }
        }
    }
}
