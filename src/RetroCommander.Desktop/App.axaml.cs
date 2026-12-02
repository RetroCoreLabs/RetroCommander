//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RetroCommander.Desktop.Themes;
using RetroFrame.Avalonia.Themes;

namespace RetroCommander.Desktop;

/// <summary>
/// The Avalonia application object for RetroCommander.
/// </summary>
/// <remarks>
/// It loads App.axaml, sets up the colour theme, and opens <see cref="MainWindow"/> when running as a desktop app.
/// </remarks>
public partial class App : Application
{
    /// <inheritdoc/>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        // RetroFrame's theme manager, with the saved choice (ui-settings.json), BEFORE any window
        // is created, so the very first frame is painted with the right colours.
        ThemeManager.Instance.Initialize(this, UiSettings.Instance.Theme, SaveTheme);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();

            // A file passed on the command line (for example a disk image double-clicked in
            // Explorer through a file association) is mounted in the left panel at startup.
            string[]? args = desktop.Args;
            if (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
            {
                window.StartupImagePath = args[0];
            }

            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }

    // The theme picker applies and saves at once (UI style guide section 4).
    private static void SaveTheme(string choice)
    {
        UiSettings.Instance.Theme = choice;
        UiSettings.Instance.Save();
    }
}
