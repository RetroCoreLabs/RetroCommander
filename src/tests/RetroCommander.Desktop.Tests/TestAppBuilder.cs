//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- Avalonia.Headless bootstrap, so [AvaloniaTest] methods can construct
// and drive real Window/Control instances without an actual display (CI/no-GUI safe).

using System;
using System.IO;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Desktop;
using RetroCommander.Desktop.Themes;

[assembly: AvaloniaTestApplication(typeof(RetroCommander.Desktop.Tests.TestAppBuilder))]

namespace RetroCommander.Desktop.Tests
{
    public class TestAppBuilder
    {
        public static AppBuilder BuildAvaloniaApp()
        {
            // Before the app starts: it loads the settings, and theme choices save themselves.
            UiSettings.FileForTests ??= Path.Combine(Path.GetTempPath(), "RetroCommander tests " + Guid.NewGuid().ToString("N") + ".json");
            // The settings folders too (mount settings, favourites, saved connections): the tests' own, never the user's.
            if (TestSettingsFile.Root == null)
            {
                TestSettingsFile.Root = Path.Combine(Path.GetTempPath(), "RetroCommander test folders " + Guid.NewGuid().ToString("N"));
                AppFiles.Folders = new RetroFrame.Avalonia.Storage.AppFolders("RetroCommander", Path.Combine(TestSettingsFile.Root, "Documents"), Path.Combine(TestSettingsFile.Root, "Local"), null);
            }

            return AppBuilder.Configure<App>()
                // Real Skia text drawing instead of the headless stand-in: the main window uses the
                // FluentIcons font, and the stand-in cannot load it ("Could not create glyphTypeface"),
                // so a test that shows MainWindow crashes without this.
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
        }
    }

    // Deletes the settings file the tests used.
    [SetUpFixture]
    public class TestSettingsFile
    {
        // The folder that holds the tests' settings folders; null until the app is built.
        internal static string? Root { get; set; }

        [OneTimeTearDown]
        public void Delete()
        {
            if (UiSettings.FileForTests != null)
                File.Delete(UiSettings.FileForTests);
            if (Root != null && Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
