//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace RetroCommander.Desktop
{
    /// <summary>
    /// The copy window shown before copying files out of a file system that stores text with even
    /// parity in bit 7 (one whose RetroIO description names a text parity key, such as an NDFS disk
    /// image) into a host folder. It holds one choice: take the parity off text files, so normal PC
    /// tools can read them.
    /// </summary>
    /// <remarks>
    /// The window is shown only for such a copy (see SmartFileOperations.CanStripTextParity); other
    /// copies start at once, as before. The caller starts the box in the last state the user chose
    /// and keeps the new state. The window closes with null for Cancel, or with the state of the box
    /// for Copy.
    /// </remarks>
    public sealed class CopyOutDialog : Window
    {

        /// <summary>
        /// Builds the window.
        /// </summary>
        /// <param name="what">
        /// What is copied, as the user reads it: a file name or "N items".
        /// </param>
        /// <param name="targetFolder">
        /// The folder the copy goes into.
        /// </param>
        /// <param name="stripParity">
        /// The state the box starts in: the user's last choice.
        /// </param>
        public CopyOutDialog(string what, string targetFolder, bool stripParity)
        {
            Title = "Copy";
            Width = 460;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            CanResize = false;

            StripParityCheck = new CheckBox
            {
                Content = "Strip parity from text files (readable on the PC)",
                IsChecked = stripParity,
                Margin = new Thickness(0, 12, 0, 4),
            };

            CopyButton = new Button { Content = "Copy", Padding = new Thickness(20, 8), Margin = new Thickness(0, 0, 10, 0), IsDefault = true };
            CancelButton = new Button { Content = "Cancel", Padding = new Thickness(20, 8), IsCancel = true };
            CopyButton.Click += (s, e) => Close(StripParity);
            CancelButton.Click += (s, e) => Close(null);

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 15, 0, 0),
            };
            buttons.Children.Add(CopyButton);
            buttons.Children.Add(CancelButton);

            StackPanel body = new StackPanel { Margin = new Thickness(15) };
            body.Children.Add(new TextBlock { Text = "Copy " + what + " to " + targetFolder + "?", TextWrapping = TextWrapping.Wrap });
            body.Children.Add(StripParityCheck);

            // What the box does, in the same words the copy result uses: only a file where every
            // byte has even parity is changed, and the .xat file beside it lets a copy back onto
            // the disk put the parity back.
            body.Children.Add(new TextBlock
            {
                Text = "Takes bit 7 off a file where every byte has even parity, and notes it in the .xat file beside the copy, so copying it back onto the disk puts the parity back. Other files are copied unchanged.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.75,
            });
            body.Children.Add(buttons);
            Content = body;
        }

        /// <summary>
        /// Gets the box "Strip parity from text files (readable on the PC)".
        /// </summary>
        public CheckBox StripParityCheck { get; }

        /// <summary>
        /// Gets the Copy button.
        /// </summary>
        public Button CopyButton { get; }

        /// <summary>
        /// Gets the Cancel button.
        /// </summary>
        public Button CancelButton { get; }

        /// <summary>
        /// Gets whether the parity box is ticked now.
        /// </summary>
        public bool StripParity => StripParityCheck.IsChecked == true;
    }
}
