//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RetroCommander.Desktop.Services.Mcp;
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

            // Settings copied from the old place at this start are told once: in the log and in a note (section 17).
            RetroFrame.Avalonia.Storage.CopyResult[] moved = AppFiles.TakeCopied();
            if (moved.Length != 0)
                window.Opened += (_, _) => _ = window.ReportMovedSettingsAsync(moved, AppFiles.Folders);

            // A file passed on the command line (for example a disk image double-clicked in
            // Explorer through a file association) is mounted in the left panel at startup.
            string[]? args = desktop.Args;
            if (args != null && args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
            {
                window.StartupImagePath = args[0];
            }

            // The window opens as it was left (UI style guide section 8). Done here and not in the window, so a test
            // that makes a window never reads or writes the user's settings.
            UiSettings settings = UiSettings.Instance;
            window.Frame.SidePanelState = settings.SidePanel;
            window.Frame.SidePanelWidth = settings.SidePanelWidth;
            window.ToolPlacer = (tool, name) => settings.PlaceTool(tool, name, _ => settings.Save());
            bool firstRun = settings.MainWindow.Width <= 0;
            settings.MainWindow.Track(window, _ =>
            {
                settings.SidePanel = window.Frame.ChosenSidePanelState;
                settings.SidePanelWidth = window.Frame.SidePanelWidth;
                settings.Save();
            });
            if (firstRun && window.Screens.Primary is { } screen)
            {
                // First run: 80% of the main monitor, centred.
                window.Width = Math.Max(window.MinWidth, screen.WorkingArea.Width / screen.Scaling * 0.8);
                window.Height = Math.Max(window.MinHeight, screen.WorkingArea.Height / screen.Scaling * 0.8);
            }

            desktop.MainWindow = window;
            StartMcp(desktop, window);
        }

        base.OnFrameworkInitializationCompleted();
    }

    // The MCP server lives as long as the window (UI style guide section 13). A port that is taken is said in the
    // error strip, and the program runs on without the server.
    private static async void StartMcp(IClassicDesktopStyleApplicationLifetime desktop, MainWindow window)
    {
        CommanderMcpServer server;
        try
        {
            server = await CommanderMcpServer.StartAsync(window, CommanderMcpServer.DefaultPort);
        }
        catch (InvalidOperationException ex)
        {
            window.ShowMcp("MCP off", ex.Message);
            return;
        }

        window.ShowMcp("MCP 127.0.0.1:" + CommanderMcpServer.DefaultPort, null);
        desktop.Exit += (_, _) => Task.Run(() => server.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(3));
    }

    // The theme picker applies and saves at once (UI style guide section 4).
    private static void SaveTheme(string choice)
    {
        UiSettings.Instance.Theme = choice;
        UiSettings.Instance.Save();
    }
}
