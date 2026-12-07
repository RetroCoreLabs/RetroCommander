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
        // The headless platform's options. ShouldRenderOnUIThread: draw on the test's own thread when
        // a test ticks the renderer (ForceRenderTimerTick / CaptureRenderedFrame), never on a
        // background render timer thread. Such a thread, left running by an earlier test, could take
        // over Avalonia's UI thread in the moment between two tests (defect B11, fixed 2026-12-07; HeadlessRenderThreadTests).
        internal static readonly AvaloniaHeadlessPlatformOptions HeadlessOptions = new AvaloniaHeadlessPlatformOptions
        {
            UseHeadlessDrawing = false,
            ShouldRenderOnUIThread = true,
        };

        public static AppBuilder BuildAvaloniaApp()
        {
            // Before the app starts: it loads the settings, and theme choices save themselves.
            UiSettings.FileForTests ??= Path.Combine(Path.GetTempPath(), "RetroCommander tests " + Guid.NewGuid().ToString("N") + ".json");
            // The settings folders too (mount settings, favourites, saved connections): the tests' own, never the user's.
            if (TestSettingsFile.Root == null)
            {
                TestSettingsFile.Root = Path.Combine(Path.GetTempPath(), "RetroCommander test folders " + Guid.NewGuid().ToString("N"));
                AppFiles.Folders = new RetroFrame.Storage.AppFolders("RetroCommander", Path.Combine(TestSettingsFile.Root, "Home"), Path.Combine(TestSettingsFile.Root, "Local"), null);
            }

            return AppBuilder.Configure<App>()
                // Real Skia text drawing instead of the headless stand-in: the main window uses the
                // FluentIcons font, and the stand-in cannot load it ("Could not create glyphTypeface"),
                // so a test that shows MainWindow crashes without this.
                .UseSkia()
                .UseHeadless(HeadlessOptions);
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
