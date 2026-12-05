//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// Pictures of the main window in a light and a dark theme, to look at after a change to the window's
// look (UI style guide section 9: switch to a light theme and look). Explicit: run by name with
// RC_SCREENSHOT_DIR set; it writes PNG files there and checks nothing else.

using System;
using System.IO;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroFrame.Avalonia.Themes;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    [Explicit("writes PNG pictures of the main window; run by name with RC_SCREENSHOT_DIR set")]
    public class MainWindowScreenshots
    {
        [AvaloniaTest]
        public void Capture()
        {
            string? dir = Environment.GetEnvironmentVariable("RC_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir))
            {
                Assert.Ignore("RC_SCREENSHOT_DIR is not set");
                return;
            }

            Directory.CreateDirectory(dir);
            ThemeMode mode = ThemeManager.Instance.Mode;
            string light = ThemeManager.Instance.LightThemeId;
            string dark = ThemeManager.Instance.DarkThemeId;
            try
            {
                Shot(dir, "main-light", "Light");
                Shot(dir, "main-retro-dark", "RetroDark");
            }
            finally
            {
                // Tests never touch the user's settings: nothing here is saved.
                ThemeManager.Instance.SetTheme(light, persist: false);
                ThemeManager.Instance.SetTheme(dark, persist: false);
                ThemeManager.Instance.SetMode(mode, persist: false);
            }
        }

        private static void Shot(string dir, string name, string themeId)
        {
            ThemeManager.Instance.Apply(themeId, persist: false);
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Width = 1280;
            host.Window.Height = 800;
            host.Window.Show();
            MainWindowTestHost.PollUntil(() => host.Status.Length > 0);
            Dispatcher.UIThread.RunJobs();

            // The headless renderer draws on its own timer; tick it so the picture is the window now.
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            using var frame = host.Window.CaptureRenderedFrame();
            Assert.That(frame, Is.Not.Null);
            frame!.Save(Path.Combine(dir, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);

            // The same window with the side panel as a narrow strip.
            host.Window.Frame.SidePanelState = RetroFrame.Avalonia.Controls.SidePanelState.Narrow;
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            using var strip = host.Window.CaptureRenderedFrame();
            strip!.Save(Path.Combine(dir, name + "-strip.png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);

            // And the settings, with two of their sections.
            host.Window.Frame.SidePanelState = RetroFrame.Avalonia.Controls.SidePanelState.Open;
            host.Window.RunCommand("ui.settings.open");
            string[] sections = { "Mounts", "About" };
            for (int i = 0; i < sections.Length; i++)
            {
                host.Window.Settings!.Tab.SelectedSection = sections[i];
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                using var settings = host.Window.CaptureRenderedFrame();
                settings!.Save(Path.Combine(dir, name + "-settings-" + sections[i].ToLowerInvariant() + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            }

            host.Window.Close();
        }
    }
}
