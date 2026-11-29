//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop;

/// <summary>
/// Asks for a user and an optional password for one folder of a source, such as one machine on a network.
/// </summary>
/// <remarks>
/// The two fields are RetroIO's shared user and password settings (<see cref="ConnectionSettings"/>),
/// so their labels and help are RetroIO's. The result is a <see cref="LoginChoice"/>, or null when
/// cancelled.
/// </remarks>
public partial class LoginDialog : Window
{
    private readonly OptionForm _form;

    /// <summary>
    /// Creates the window; for the XAML designer only.
    /// </summary>
    public LoginDialog()
        : this("/", string.Empty, null)
    {
    }

    /// <summary>
    /// Creates the window for one folder.
    /// </summary>
    /// <param name="folder">
    /// The folder the login covers, as the source names it.
    /// </param>
    /// <param name="user">
    /// The user to start with, such as the one now logged in there.
    /// </param>
    /// <param name="reason">
    /// Why the window is shown, such as the source's refusal; null when asked for by the user.
    /// </param>
    public LoginDialog(string folder, string user, string? reason)
    {
        InitializeComponent();
        _form = new OptionForm(SettingsGrid);
        HeaderText.Text = "Log in for " + folder;
        ReasonText.Text = reason ?? string.Empty;
        _form.Add(ConnectionSettings.User(user), user);
        _form.Add(ConnectionSettings.Password(), string.Empty);
    }

    /// <summary>
    /// Gives the editor for the user or the password, for tests.
    /// </summary>
    /// <param name="id">
    /// RetroIO's id.
    /// </param>
    /// <returns>
    /// The editor, or null.
    /// </returns>
    internal Control? EditorFor(string id) => _form.EditorFor(id);

    /// <summary>
    /// Reads the user and password typed in.
    /// </summary>
    /// <returns>
    /// The login, or null when no user is given.
    /// </returns>
    internal LoginChoice? Read()
    {
        Dictionary<string, string> values = _form.Values();
        if (!values.TryGetValue(ConnectionSettings.UserId, out string? user) || user.Trim().Length == 0)
        {
            ReasonText.Text = "Give a user.";
            return null;
        }

        values.TryGetValue(ConnectionSettings.PasswordId, out string? password);
        return new LoginChoice(user.Trim(), password);
    }

    private void OnLogInClick(object? sender, RoutedEventArgs e)
    {
        LoginChoice? choice = Read();
        if (choice != null)
        {
            Close(choice);
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }
}

/// <summary>
/// A user and an optional password, as typed in the login window.
/// </summary>
/// <param name="User">
/// The user.
/// </param>
/// <param name="Password">
/// The password, or null for none.
/// </param>
public sealed record LoginChoice(string User, string? Password);
