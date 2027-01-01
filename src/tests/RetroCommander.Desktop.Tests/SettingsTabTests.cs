//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//


// RetroCommander.Desktop.Tests -- the settings as a tab (UI style guide section 4): nothing is written before Save,
// Save writes all or nothing, leaving with changes asks, and the file commands are refused while it shows. The
// settings are the test's own objects, never the user's.

using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Win32;
using NUnit.Framework;
using RetroCommander.Core.Configuration;
using RetroCommander.Core.Services;
using RetroCommander.Desktop.Themes;
using RetroCommander.Tests.Shared;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    [Platform("Win")]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public class SettingsTabTests
    {
        private UiSettings _ui = new UiSettings();
        private RetroCommanderSettings _core = new RetroCommanderSettings();
        private int _written;
        private bool _failCore;

        [SetUp]
        public void SetUp()
        {
            _ui = new UiSettings();
            _core = new RetroCommanderSettings();
            _written = 0;
            _failCore = false;
        }

        [AvaloniaTest]
        public void Save_WritesAndCloses_CancelDoesNot()
        {
            WithWindow(host =>
            {
                SettingsPage page = Open(host);
                page.AutoUnmountCheck.IsChecked = true;
                page.MountModeCombo.SelectedIndex = 1;
                Assert.That(_ui.AutoUnmountIdleDisks, Is.False, "nothing before Save");
                Assert.That(host.Window.RunCommand("ui.settings.save"), Is.True);
                Assert.That(_ui.AutoUnmountIdleDisks, Is.True);
                Assert.That(_core.DefaultMountMode, Is.EqualTo("ReadOnly"));
                Assert.That(_written, Is.EqualTo(2));
                Assert.That(host.Window.Settings, Is.Null, "the tab is closed");
                Assert.That(host.Window.Tabs.SelectedKey, Is.EqualTo("files"));

                page = Open(host);
                page.AutoUnmountCheck.IsChecked = false;
                host.Window.RunCommand("ui.settings.cancel");
                Assert.That(_ui.AutoUnmountIdleDisks, Is.True);
                Assert.That(host.Window.Settings, Is.Null);
            });
        }

        [AvaloniaTest]
        public void SaveThatFails_WritesNothing_KeepsTheChanges_AndSaysWhy()
        {
            WithWindow(host =>
            {
                SettingsPage page = Open(host);
                page.AutoUnmountCheck.IsChecked = true;
                _failCore = true;
                host.Window.RunCommand("ui.settings.save");
                Assert.That(_ui.AutoUnmountIdleDisks, Is.False, "put back");
                Assert.That(page.Tab.ErrorMessage, Does.Contain("disk is full"));
                Assert.That(page.AutoUnmountCheck.IsChecked, Is.True, "the change is kept");
                Assert.That(host.Window.Settings, Is.SameAs(page), "the tab stays open");
                _failCore = false;
                host.Window.RunCommand("ui.settings.cancel");
            });
        }

        [AvaloniaTest]
        public void ClosingWithChanges_Asks()
        {
            WithWindow(host =>
            {
                SettingsPage page = Open(host);
                page.AutoUnmountCheck.IsChecked = true;

                Assert.That(host.Window.Tabs.Close("settings"), Is.False);
                Answer(host, PhysicalKey.Escape);
                Assert.That(host.Window.Settings, Is.SameAs(page), "Esc keeps the tab");

                host.Window.Close();
                Assert.That(host.Window.IsVisible, Is.True, "the window waits for the answer");
                Answer(host, PhysicalKey.Escape);
                Assert.That(host.Window.IsVisible, Is.True);

                Assert.That(host.Window.Tabs.Close("settings"), Is.False);
                Answer(host, PhysicalKey.Enter);
                Assert.That(MainWindowTestHost.PollUntil(() => host.Window.Settings == null), Is.True, "Enter saves and closes");
                Assert.That(_ui.AutoUnmountIdleDisks, Is.True);
            });
        }

        [AvaloniaTest]
        public void WhileSettingsShow_FileCommandsAreRefused_AndTheKeysStayQuiet()
        {
            WithWindow(host =>
            {
                Open(host);
                host.Window.KeyPressQwerty(PhysicalKey.F7, RawInputModifiers.None);
                Dispatcher.UIThread.RunJobs();
                Assert.That(host.Window.OwnedWindows.Count, Is.EqualTo(0), "F7 does nothing here");
                ButtonNamed(host, "SettingsSave").Focus();
                host.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                Assert.That(ButtonNamed(host, "SettingsCancel").IsFocused, Is.True, "Tab moves between the fields");
                Assert.That(host.Status, Does.StartWith("Ready"), "and the keys do not fill the status line with refusals");
                Assert.Throws<ArgumentException>(() => host.Window.RunForMcp("ui_file_delete", null));
                host.Window.RunCommand("ui.tab.show", "files");
                host.Window.KeyPressQwerty(PhysicalKey.F7, RawInputModifiers.None);
                Assert.That(MainWindowTestHost.PollUntil(() => host.Window.OwnedWindows.Count == 1), Is.True, "back in the files F7 asks");
                host.Window.OwnedWindows[0].Close();
            });
        }

        [AvaloniaTest]
        public void ChangedMountMode_SaysItNeedsARestart()
        {
            WithWindow(host =>
            {
                SettingsPage page = Open(host);
                page.SetModeInUse(RetroCommander.Core.Providers.MountMode.Auto);
                Assert.That(page.Tab.RestartMessage, Is.Null);
                page.MountModeCombo.SelectedIndex = 2;
                Assert.That(page.Tab.RestartMessage, Does.StartWith("Restart"));
                page.MountModeCombo.SelectedIndex = 0;
                Assert.That(page.Tab.RestartMessage, Is.Null);
            });
        }

        // The MCP server's view of the page.
        [AvaloniaTest]
        public void Mcp_ReadsAndSetsTheFields()
        {
            WithWindow(host =>
            {
                SettingsPage page = Open(host);
                host.Window.RunForMcp("ui_settings_set", Arguments("SettingsSections", "Mounts"));
                Assert.That(page.Tab.SelectedSection, Is.EqualTo("Mounts"));
                Dispatcher.UIThread.RunJobs();
                host.Window.UpdateLayout();
                host.Window.RunForMcp("ui_settings_set", Arguments("AutoUnmountCheck", "true"));
                Assert.That(page.AutoUnmountCheck.IsChecked, Is.True);
                Assert.That(host.Window.RunForMcp("ui_state", null), Does.Contain("\"tab\": \"settings\"").And.Contain("AutoUnmountCheck"));
                host.Window.RunCommand("ui.settings.cancel");
            });
        }

        private static System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement> Arguments(string field, string value)
            => System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement>>(
                System.Text.Json.JsonSerializer.Serialize(new { field, value }))!;

        private delegate void InWindow(MainWindowTestHost host);

        private void WithWindow(InWindow run)
        {
            TestRegistry.WithThrowAwayClassesKey(classes =>
            {
                using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
                host.Window.SettingsMaker = () => Page(classes);
                host.Window.Show();
                Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready")), Is.True, host.Status);
                try
                {
                    run(host);
                }
                finally
                {
                    // Nothing is left unsaved, so the window closes without asking.
                    host.Window.RunCommand("ui.settings.cancel");
                }
            });
        }

        private SettingsPage Page(RegistryKey classes)
            => new SettingsPage(_ui, () => _written++, _core, new FileAssociationService(classes, @"X:\RetroCommander.Desktop.exe", notifyShell: false), () =>
            {
                if (_failCore)
                    throw new IOException("disk is full");
                _written++;
            });

        private static SettingsPage Open(MainWindowTestHost host)
        {
            Assert.That(host.Window.RunCommand("ui.settings.open"), Is.True);
            Dispatcher.UIThread.RunJobs();
            Assert.That(host.Window.Tabs.SelectedKey, Is.EqualTo("settings"));
            return host.Window.Settings!;
        }

        private static Button ButtonNamed(MainWindowTestHost host, string name)
        {
            using System.Collections.Generic.IEnumerator<Avalonia.Visual> e = host.Window.Settings!.GetVisualDescendants().GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current is Button button && button.Name == name)
                    return button;
            }

            throw new InvalidOperationException("No button " + name);
        }

        private static void Answer(MainWindowTestHost host, PhysicalKey key)
        {
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.OwnedWindows.Count == 1), Is.True, "it asks");
            Dispatcher.UIThread.RunJobs();
            host.Window.OwnedWindows[0].KeyPressQwerty(key, RawInputModifiers.None);
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.OwnedWindows.Count == 0), Is.True, "it is answered");
        }
    }
}
