//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using RetroCommander.Core.Configuration;
using RetroCommander.Core.Services;
using RetroCommander.Desktop.Themes;
using RetroFrame.Avalonia.Themes;

namespace RetroCommander.Desktop
{
    /// <summary>
    /// The settings, shown as a tab: the sections on the left, the chosen one on the right, Save and Cancel below.
    /// </summary>
    /// <remarks>
    /// Theme and viewer font size apply and are saved at once (UI style guide section 4). Everything else is written
    /// by <see cref="TrySave"/>: all of it or none.
    /// </remarks>
    public partial class SettingsPage : UserControl
    {
        private static readonly string[] s_sections = { "Appearance", "File viewer", "Mounts", "File transfers", "File associations", "About" };

        // Curated monospace choices for the file viewer. Tag is the actual font-family stack;
        // the leading family is preferred, with fallbacks so it always resolves to a mono font.
        private static readonly (string Label, string Family)[] s_viewerFonts =
        {
            ("Consolas (default)", UiSettings.DefaultViewerFontFamily),
            ("Cascadia Mono", "Cascadia Mono, Consolas, monospace"),
            ("Cascadia Code", "Cascadia Code, Consolas, monospace"),
            ("Courier New", "Courier New, monospace"),
            ("Lucida Console", "Lucida Console, Consolas, monospace"),
        };

        // Selectable viewer font sizes (points).
        private static readonly double[] s_viewerSizes = { 9, 10, 11, 12, 13, 14, 16, 18, 20 };

        private readonly UiSettings _ui;
        private readonly RetroCommanderSettings _core;
        private readonly Write _writeUi;
        private readonly Write _writeCore;

        // The mount mode the program started with; null when not known.
        private RetroCommander.Core.Providers.MountMode? _modeInUse;

        // Guard so populating the controls does not count as a change.
        private bool _populating;

        /// <summary>
        /// Creates the page on this user's settings.
        /// </summary>
        public SettingsPage()
            : this(UiSettings.Instance, UiSettings.Instance.Write, RetroCommanderSettings.Load(), associations: null)
        {
        }

        /// <summary>
        /// Creates the page on the given settings. Tests pass settings and a registry key of their own.
        /// </summary>
        /// <param name="ui">
        /// The UI settings
        /// </param>
        /// <param name="writeUi">
        /// Writes <paramref name="ui"/>; throws when it cannot
        /// </param>
        /// <param name="core">
        /// The mount settings
        /// </param>
        /// <param name="associations">
        /// Service for the File associations section, or null for the real registry
        /// </param>
        /// <param name="writeCore">
        /// Writes <paramref name="core"/>; null for the normal file
        /// </param>
        internal SettingsPage(UiSettings ui, Write writeUi, RetroCommanderSettings core, FileAssociationService? associations, Write? writeCore = null)
        {
            _ui = ui;
            _core = core;
            _writeUi = writeUi;
            _writeCore = writeCore ?? core.Write;
            InitializeComponent();
            _populating = true;
            // File links are a Windows thing; elsewhere that section, the one before About, is left out.
            SectionList.ItemsSource = OperatingSystem.IsWindows() ? s_sections : [.. s_sections[..^2], s_sections[^1]];
            AboutLines.Text = "RetroCommander\n" + MainWindow.AboutText();
            _populating = false;
            PopulateFileAssociations(associations);
            Populate();
            SectionList.SelectedIndex = 0;
            ThemeManager.Instance.Applied += OnThemeApplied;
        }

        /// <summary>
        /// Writes settings to disk; throws when it cannot.
        /// </summary>
        internal delegate void Write();

        /// <summary>
        /// Gets whether there are changes that Save has not written.
        /// </summary>
        internal bool HasChanges { get; private set; }

        /// <summary>
        /// Tells the page which mount mode the program runs with, so it can say when a change needs a restart.
        /// </summary>
        /// <param name="mode">
        /// The mode in use.
        /// </param>
        internal void SetModeInUse(RetroCommander.Core.Providers.MountMode mode)
        {
            _modeInUse = mode;
            ShowRestartBar();
        }

        /// <summary>
        /// Writes every change, or none of them.
        /// </summary>
        /// <returns>
        /// False when it could not; the page then says why and keeps the changes.
        /// </returns>
        internal bool TrySave()
        {
            bool unmount = _ui.AutoUnmountIdleDisks;
            bool preserve = _ui.PreserveNdfsMetadataOnExport;
            bool import = _ui.UseXatMetadataOnImport;
            string font = _ui.ViewerFontFamily;
            string mode = _core.DefaultMountMode;
            try
            {
                _ui.AutoUnmountIdleDisks = AutoUnmountCheck.IsChecked ?? false;
                _ui.PreserveNdfsMetadataOnExport = PreserveNdfsMetadataCheck.IsChecked ?? false;
                _ui.UseXatMetadataOnImport = UseXatMetadataOnImportCheck.IsChecked ?? false;
                _ui.ViewerFontFamily = ChosenFont();

                // Automount mode: 0 = Auto, 1 = ReadOnly, 2 = ReadWrite (matches the ComboBox order). It is used the
                // next time the program starts; existing mounts are unaffected.
                _core.DefaultMountMode = MountModeCombo.SelectedIndex switch
                {
                    1 => "ReadOnly",
                    2 => "ReadWrite",
                    _ => "Auto"
                };
                _writeUi();
                _writeCore();
                ApplyAssociations();
            }
            catch (Exception ex)
            {
                _ui.AutoUnmountIdleDisks = unmount;
                _ui.PreserveNdfsMetadataOnExport = preserve;
                _ui.UseXatMetadataOnImport = import;
                _ui.ViewerFontFamily = font;
                _core.DefaultMountMode = mode;
                string left = PutBack();
                Logger?.LogError("Saving the settings failed", ex);
                SaveErrorText.Text = "The settings were not saved: " + ex.Message + left;
                SaveError.IsVisible = true;
                return false;
            }

            SaveError.IsVisible = false;
            HasChanges = false;
            return true;
        }

        /// <summary>
        /// Shows the saved settings again, without the changes.
        /// </summary>
        internal void Discard()
        {
            SaveError.IsVisible = false;
            Populate();
        }

        /// <summary>
        /// Lets go of what the page holds; called when its tab has closed.
        /// </summary>
        internal void Release()
        {
            ThemeManager.Instance.Applied -= OnThemeApplied;
            if (OperatingSystem.IsWindows())
                DisposeAssociations();
        }

        // Writes the old values after a Save that failed half way. Says so when even that fails.
        private string PutBack()
        {
            try
            {
                _writeUi();
                _writeCore();
                return string.Empty;
            }
            catch (Exception ex)
            {
                Logger?.LogError("Writing the old settings back failed", ex);
                return " The settings files could not be put back either: " + ex.Message;
            }
        }

        private void Populate()
        {
            _populating = true;
            try
            {
                AutoUnmountCheck.IsChecked = _ui.AutoUnmountIdleDisks;
                PreserveNdfsMetadataCheck.IsChecked = _ui.PreserveNdfsMetadataOnExport;
                UseXatMetadataOnImportCheck.IsChecked = _ui.UseXatMetadataOnImport;
                MountModeCombo.SelectedIndex = _core.GetDefaultMountMode() switch
                {
                    RetroCommander.Core.Providers.MountMode.ReadOnly => 1,
                    RetroCommander.Core.Providers.MountMode.ReadWrite => 2,
                    _ => 0
                };
            }
            finally
            {
                _populating = false;
            }

            PopulateThemes();
            PopulateViewerFont();
            if (_associations != null && OperatingSystem.IsWindows())
                ShowRegistryState();
            HasChanges = false;
        }

        private void OnTickChanged(object? sender, RoutedEventArgs e) => Changed();

        private void OnMountModeChanged(object? sender, SelectionChangedEventArgs e)
        {
            Changed();
            ShowRestartBar();
        }

        // The mount mode is read when the program starts.
        private void ShowRestartBar()
        {
            if (RestartBar != null)
                RestartBar.IsVisible = _modeInUse != null && ChosenMode() != _modeInUse;
        }

        // 0 = Auto, 1 = ReadOnly, 2 = ReadWrite (matches the ComboBox order).
        private RetroCommander.Core.Providers.MountMode ChosenMode() => MountModeCombo.SelectedIndex switch
        {
            1 => RetroCommander.Core.Providers.MountMode.ReadOnly,
            2 => RetroCommander.Core.Providers.MountMode.ReadWrite,
            _ => RetroCommander.Core.Providers.MountMode.Auto
        };

        private void Changed()
        {
            if (!_populating)
                HasChanges = true;
        }

        // Shows the chosen section only.
        private void OnSectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            Control[] sections = { AppearanceSection, FileViewerSection, MountsSection, FileTransfersSection, FileAssociationsSection, AboutSection };
            for (int i = 0; i < sections.Length; i++)
                sections[i].IsVisible = s_sections[i] == SectionList.SelectedItem as string;
        }

        private void OnThemeApplied(string themeId) => PopulateThemes();

        // The mode and the two lists, with the themes in use selected.
        private void PopulateThemes()
        {
            _populating = true;
            try
            {
                ThemeManager themes = ThemeManager.Instance;
                ModeLight.IsChecked = themes.Mode == ThemeMode.Light;
                ModeDark.IsChecked = themes.Mode == ThemeMode.Dark;
                ModeFollowWindows.IsChecked = themes.Mode == ThemeMode.FollowWindows;
                LightThemes.Items.Clear();
                DarkThemes.Items.Clear();
                for (int i = 0; i < themes.Themes.Count; i++)
                {
                    // Tag carries the stable id; Content shows the friendly name.
                    ThemeDefinition theme = themes.Themes[i];
                    ListBox list = theme.IsLight ? LightThemes : DarkThemes;
                    list.Items.Add(new ListBoxItem { Content = theme.DisplayName, Tag = theme.Id });
                    if (theme.Id == (theme.IsLight ? themes.LightThemeId : themes.DarkThemeId))
                        list.SelectedIndex = list.Items.Count - 1;
                }
            }
            finally
            {
                _populating = false;
            }
        }

        // Theme and mode apply immediately and are saved by RetroFrame's ThemeManager.
        private void OnModeChanged(object? sender, RoutedEventArgs e)
        {
            if (_populating || sender is not RadioButton { IsChecked: true })
                return;
            ThemeManager.Instance.SetMode(sender == ModeLight ? ThemeMode.Light : sender == ModeDark ? ThemeMode.Dark : ThemeMode.FollowWindows);
        }

        private void OnThemeSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (!_populating && sender is ListBox { SelectedItem: ListBoxItem { Tag: string themeId } })
            {
                // After this event: the lists are filled again when the theme is applied.
                Avalonia.Threading.Dispatcher.UIThread.Post(() => ThemeManager.Instance.SetTheme(themeId));
            }
        }

        // Fill the viewer font + size combos and select the persisted choices.
        private void PopulateViewerFont()
        {
            _populating = true;
            try
            {
                UiSettings s = _ui;

                // Font family combo.
                ViewerFontCombo.Items.Clear();
                int fontIndex = 0;
                for (int i = 0; i < s_viewerFonts.Length; i++)
                {
                    ComboBoxItem item = new ComboBoxItem
                    {
                        Content = s_viewerFonts[i].Label,
                        Tag = s_viewerFonts[i].Family
                    };
                    ViewerFontCombo.Items.Add(item);
                    if (s_viewerFonts[i].Family == s.ViewerFontFamily)
                        fontIndex = i;
                }
                ViewerFontCombo.SelectedIndex = fontIndex;

                // Size combo.
                ViewerSizeCombo.Items.Clear();
                int sizeIndex = 0;
                for (int i = 0; i < s_viewerSizes.Length; i++)
                {
                    ComboBoxItem item = new ComboBoxItem
                    {
                        Content = s_viewerSizes[i].ToString("0"),
                        Tag = s_viewerSizes[i]
                    };
                    ViewerSizeCombo.Items.Add(item);
                    // Closest match wins so a hand-edited odd size still selects sensibly.
                    if (s_viewerSizes[i] <= s.ViewerFontSize)
                        sizeIndex = i;
                }
                ViewerSizeCombo.SelectedIndex = sizeIndex;
            }
            finally
            {
                _populating = false;
            }

            UpdatePreview();
        }

        private string ChosenFont() => ViewerFontCombo.SelectedItem is ComboBoxItem { Tag: string family } ? family : _ui.ViewerFontFamily;

        private void OnViewerFontChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_populating) return;
            HasChanges = true;
            UpdatePreview();
        }

        // The font size applies at once and saves itself (UI style guide section 4).
        private void OnViewerSizeChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_populating) return;
            if (ViewerSizeCombo.SelectedItem is ComboBoxItem item && item.Tag is double size)
            {
                double old = _ui.ViewerFontSize;
                _ui.ViewerFontSize = size;
                try
                {
                    _writeUi();
                }
                catch (Exception ex)
                {
                    _ui.ViewerFontSize = old;
                    Logger?.LogError("Saving the font size failed", ex);
                    SaveErrorText.Text = "The font size was not saved: " + ex.Message;
                    SaveError.IsVisible = true;
                }

                UpdatePreview();
            }
        }

        // Renders the preview line in the currently selected viewer font + size.
        private void UpdatePreview()
        {
            if (ViewerPreview == null) return;
            ViewerPreview.FontFamily = new FontFamily(ChosenFont());
            ViewerPreview.FontSize = _ui.ViewerFontSize;
        }
    }
}
