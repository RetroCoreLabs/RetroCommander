//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using Avalonia.Controls;
using RetroIO.Storage.Core;

namespace RetroCommander.Desktop
{
    /// <summary>
    /// Fills a grid with one row per setting RetroIO describes, and reads the values back.
    /// </summary>
    /// <remarks>
    /// <para><b>Rows</b></para>
    /// Column 0 holds the label, column 1 the editor <see cref="OptionEditor"/> makes, column 2 an
    /// optional button. The description is the tooltip of both.
    /// <para><b>Settings under a choice</b></para>
    /// A setting RetroIO marks as belonging to one choice of another (<see cref="OptionDescription.ShownWhenId"/>)
    /// is shown only while that choice is picked, and is left out of <see cref="Values"/>: RetroIO
    /// neither checks nor uses a hidden setting. Used by the Open window and the shared settings window.
    /// </remarks>
    internal sealed class OptionForm
    {
        private readonly Grid _grid;
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<OptionDescription> _all = new List<OptionDescription>();
        private int _next;

        /// <summary>
        /// Initializes a new instance of the <see cref="OptionForm"/> class over a grid of three columns.
        /// </summary>
        /// <param name="grid">
        /// The grid to fill.
        /// </param>
        public OptionForm(Grid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        /// <summary>
        /// Empties the grid.
        /// </summary>
        public void Clear()
        {
            _grid.Children.Clear();
            _grid.RowDefinitions.Clear();
            _rows.Clear();
            _all.Clear();
            _next = 0;
        }

        /// <summary>
        /// Adds the row for one setting.
        /// </summary>
        /// <param name="d">
        /// RetroIO's description.
        /// </param>
        /// <param name="value">
        /// The value to start with.
        /// </param>
        /// <param name="button">
        /// A button for the third column, or null.
        /// </param>
        /// <returns>
        /// The editor.
        /// </returns>
        public Control Add(OptionDescription d, string value, Button? button = null)
        {
            Control editor = OptionEditor.Make(d, value);
            List<Control> controls = AddRow(d.Label + ":", editor, d.Description, button);
            _rows.Add(new Row(d, editor, controls));
            _all.Add(d);

            // A choice may open settings of its own; show or hide them each time it changes.
            if (editor is ComboBox list)
            {
                list.SelectionChanged += (s, e) => UpdateShown();
            }
            else if (editor is CheckBox check)
            {
                check.IsCheckedChanged += (s, e) => UpdateShown();
            }

            UpdateShown();
            return editor;
        }

        /// <summary>
        /// Adds a row that is not a RetroIO setting, such as the path of a disk image.
        /// </summary>
        /// <param name="label">
        /// The label.
        /// </param>
        /// <param name="editor">
        /// The editor.
        /// </param>
        /// <param name="button">
        /// A button for the third column, or null.
        /// </param>
        public void AddPlain(string label, Control editor, Button? button = null)
        {
            AddRow(label, editor, null, button);
        }

        /// <summary>
        /// Gets the values of the settings on the screen now.
        /// </summary>
        /// <returns>
        /// The values by RetroIO's id; a list with nothing chosen and an empty secret are left out.
        /// </returns>
        public Dictionary<string, string> Values()
        {
            return Read(shownOnly: true);
        }

        /// <summary>
        /// Gives the editor for one setting.
        /// </summary>
        /// <param name="id">
        /// RetroIO's id.
        /// </param>
        /// <returns>
        /// The editor, or null.
        /// </returns>
        public Control? EditorFor(string id)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Description.Id == id)
                {
                    return _rows[i].Editor;
                }
            }

            return null;
        }

        /// <summary>
        /// Tells whether one setting is on the screen now.
        /// </summary>
        /// <param name="id">
        /// RetroIO's id.
        /// </param>
        /// <returns>
        /// True when it is shown.
        /// </returns>
        public bool IsShown(string id)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Description.Id == id)
                {
                    return _rows[i].Shown;
                }
            }

            return false;
        }

        private Dictionary<string, string> Read(bool shownOnly)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < _rows.Count; i++)
            {
                if (shownOnly && !_rows[i].Shown)
                {
                    continue;
                }

                string? v = OptionEditor.Read(_rows[i].Description, _rows[i].Editor);
                if (v != null)
                {
                    values[_rows[i].Description.Id] = v;
                }
            }

            return values;
        }

        // Shows each setting only while the choice it belongs to is picked, as RetroIO describes it.
        private void UpdateShown()
        {
            Dictionary<string, string> values = Read(shownOnly: false);
            for (int i = 0; i < _rows.Count; i++)
            {
                bool shown = _rows[i].Description.IsShown(_all, values);
                _rows[i].Shown = shown;
                for (int c = 0; c < _rows[i].Controls.Count; c++)
                {
                    _rows[i].Controls[c].IsVisible = shown;
                }
            }
        }

        private List<Control> AddRow(string label, Control editor, string? help, Button? button)
        {
            List<Control> made = new List<Control>();
            _grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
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

            Grid.SetRow(labelBlock, _next);
            Grid.SetColumn(labelBlock, 0);
            _grid.Children.Add(labelBlock);
            made.Add(labelBlock);
            Grid.SetRow(editor, _next);
            Grid.SetColumn(editor, 1);
            _grid.Children.Add(editor);
            made.Add(editor);
            if (button != null)
            {
                Grid.SetRow(button, _next);
                Grid.SetColumn(button, 2);
                _grid.Children.Add(button);
                made.Add(button);
            }

            _next++;
            return made;
        }

        // One setting's row: its description, its editor, and the controls hidden together.
        private sealed class Row
        {
            public Row(OptionDescription description, Control editor, List<Control> controls)
            {
                Description = description;
                Editor = editor;
                Controls = controls;
            }

            public OptionDescription Description { get; }

            public Control Editor { get; }

            public List<Control> Controls { get; }

            public bool Shown { get; set; } = true;
        }
    }
}
