//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using Avalonia.Controls;
using RetroIO.Storage.Core;

namespace RetroCommander.Desktop
{
    /// <summary>
    /// Makes the editor for one setting or property that RetroIO describes, and reads its value back.
    /// </summary>
    /// <remarks>
    /// The kind RetroIO gives picks the control, never the setting's name: a yes/no gets a tick box,
    /// a choice a list with RetroIO's labels, anything else a text box with RetroIO's example greyed
    /// in while it is empty. A secret (a password) is masked and starts empty, so an old value is
    /// never put on the screen. Every window that shows such settings uses it.
    /// </remarks>
    internal static class OptionEditor
    {
        /// <summary>
        /// Makes the editor for one description.
        /// </summary>
        /// <param name="d">
        /// RetroIO's description.
        /// </param>
        /// <param name="value">
        /// The value to start with, as text. Not shown for a secret.
        /// </param>
        /// <param name="secretWatermark">
        /// The grey text in an empty secret box; null uses the description's example.
        /// </param>
        /// <returns>
        /// The tick box, list or text box.
        /// </returns>
        public static Control Make(OptionDescription d, string value, string? secretWatermark = null)
        {
            switch (d.Kind)
            {
                case OptionKind.Flag:
                    return new CheckBox { IsChecked = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) };
                case OptionKind.Choice:
                    ComboBox list = new ComboBox { MinWidth = 200 };
                    for (int c = 0; c < d.Choices.Count; c++)
                    {
                        list.Items.Add(new ComboBoxItem { Content = d.ChoiceLabel(d.Choices[c]), Tag = d.Choices[c] });
                        if (d.Choices[c] == value)
                        {
                            list.SelectedIndex = c;
                        }
                    }

                    return list;
                default:
                    TextBox box = new TextBox
                    {
                        Text = d.Secret ? string.Empty : value,
                        PlaceholderText = d.Secret && secretWatermark != null ? secretWatermark : d.Hint,
                        MinWidth = 200,
                    };
                    if (d.Secret)
                    {
                        box.PasswordChar = '•';
                    }

                    return box;
            }
        }

        /// <summary>
        /// Reads the value an editor holds now.
        /// </summary>
        /// <param name="d">
        /// The description the editor was made from.
        /// </param>
        /// <param name="control">
        /// The editor <see cref="Make"/> returned.
        /// </param>
        /// <returns>
        /// The value as text; null for a list with nothing chosen or an empty secret box.
        /// </returns>
        public static string? Read(OptionDescription d, Control control)
        {
            switch (control)
            {
                case CheckBox check:
                    return check.IsChecked == true ? "true" : "false";
                case ComboBox list:
                    return (list.SelectedItem as ComboBoxItem)?.Tag as string;
                case TextBox box:
                    string text = box.Text ?? string.Empty;
                    return d.Secret && text.Length == 0 ? null : text;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Puts a value in an editor.
        /// </summary>
        /// <param name="control">
        /// The editor <see cref="Make"/> returned.
        /// </param>
        /// <param name="value">
        /// The value as text; one that is not in a list leaves nothing chosen there.
        /// </param>
        public static void Write(Control control, string value)
        {
            switch (control)
            {
                case CheckBox check:
                    check.IsChecked = value == "true";
                    break;
                case ComboBox list:
                    list.SelectedIndex = -1;
                    for (int i = 0; i < list.Items.Count; i++)
                    {
                        if ((list.Items[i] as ComboBoxItem)?.Tag as string == value)
                        {
                            list.SelectedIndex = i;
                        }
                    }

                    break;
                case TextBox box:
                    box.Text = value;
                    break;
            }
        }
    }
}
