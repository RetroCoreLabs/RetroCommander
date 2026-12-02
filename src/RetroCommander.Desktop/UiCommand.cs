//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Windows.Input;

namespace RetroCommander.Desktop;

/// <summary>
/// A named UI action that a button, a menu item and a key can all run (UI style guide section 13).
/// </summary>
/// <remarks>
/// The name follows the guide's <c>ui.thing.verb</c> pattern, so the same action can later be offered to the in-app
/// MCP server by name.
/// </remarks>
internal sealed class UiCommand : ICommand
{
    private readonly Run _run;

    /// <summary>
    /// Initializes a new instance of the <see cref="UiCommand"/> class.
    /// </summary>
    /// <param name="name">
    /// The command's name, for example <c>ui.settings.open</c>.
    /// </param>
    /// <param name="run">
    /// What the command does.
    /// </param>
    public UiCommand(string name, Run run)
    {
        Name = name;
        _run = run;
    }

    /// <summary>
    /// What a command does when it runs.
    /// </summary>
    public delegate void Run();

    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    /// <summary>
    /// Gets the command's name.
    /// </summary>
    public string Name { get; }

    /// <inheritdoc/>
    public bool CanExecute(object? parameter) => true;

    /// <inheritdoc/>
    public void Execute(object? parameter) => _run();
}
