//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander takes its colours, fonts and sizes from RetroFrame, the shared UI package (UI style
// guide sections 9 and 14). A {DynamicResource} name that nothing defines draws nothing and raises no
// error, so a name the move missed would only show as a blank or unstyled control. This test looks up
// every name the windows use, in the real app with its real theme loaded, and in a light and a dark
// theme.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using NUnit.Framework;
using RetroFrame.Avalonia.Themes;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class ThemeResourceTests
    {
        // Every resource name used by RetroCommander's XAML and code (grep for DynamicResource Ui / App
        // and Resource("Ui in RetroCommander.Desktop).
        private static readonly string[] s_brushes =
        {
            "UiAccentBrush", "UiFaultBackgroundBrush", "UiFaultBrush", "UiFaultTextBrush", "UiHoverBrush",
            "UiLineBrush", "UiLineStrongBrush", "UiPanelBrush", "UiRaisedBrush", "UiSelectedBrush",
            "UiSidePanelBrush", "UiSidePanelLineBrush", "UiSuccessBackgroundBrush", "UiSuccessBrush",
            "UiTextBrush", "UiTextSecondaryBrush", "UiWarningBackgroundBrush", "UiWarningBrush", "UiWindowBrush",
        };

        private static readonly string[] s_others =
        {
            "UiCornerSmall", "UiFont", "UiTextBody", "UiTextSection", "UiTextSmall", "AppTransitionDuration",
        };

        [AvaloniaTest]
        [TestCase("Light")]
        [TestCase("RetroDark")]
        public void EveryResourceTheWindowsUse_IsDefined(string themeId)
        {
            ThemeMode mode = ThemeManager.Instance.Mode;
            string light = ThemeManager.Instance.LightThemeId;
            string dark = ThemeManager.Instance.DarkThemeId;
            try
            {
                Assert.That(ThemeManager.Instance.Apply(themeId, persist: false), Is.True, themeId + " is a RetroFrame theme");
                Window w = new Window();
                w.Show();

                for (int i = 0; i < s_brushes.Length; i++)
                {
                    Assert.That(w.TryFindResource(s_brushes[i], w.ActualThemeVariant, out object? v), Is.True, s_brushes[i] + " is not defined");
                    Assert.That(v, Is.InstanceOf<IBrush>(), s_brushes[i]);
                }

                for (int i = 0; i < s_others.Length; i++)
                    Assert.That(w.TryFindResource(s_others[i], w.ActualThemeVariant, out object? _), Is.True, s_others[i] + " is not defined");

                w.Close();
            }
            finally
            {
                // Put the theme back without saving: tests never touch the user's settings.
                ThemeManager.Instance.SetTheme(light, persist: false);
                ThemeManager.Instance.SetTheme(dark, persist: false);
                ThemeManager.Instance.SetMode(mode, persist: false);
            }
        }
    }
}
