//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- Enter does a dialog's main action and Esc leaves it (UI style guide section 6), a
// delete is asked about first, and the help window opens once.

using System.IO;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RetroCommander.Desktop.Themes;
using RetroFrame.Avalonia.Controls;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class DialogKeyTests
    {
        [AvaloniaTest]
        public void NewFolder_EnterMakesIt_EscDoesNot()
        {
            using MainWindowTestHost host = Started();
            Window question = Ask(host, PhysicalKey.F7);
            question.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            host.WaitForStatus("Create cancelled");

            question = Ask(host, PhysicalKey.F7);
            Assert.That(question, Is.InstanceOf<RetroFrame.Avalonia.Controls.DialogWindow>(), "RetroFrame's blocking window");
            Find<TextBox>(question).Text = "Made by Enter";
            question.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            host.WaitForStatus("✓ Created directory 'Made by Enter'");
            Assert.That(Directory.Exists(Path.Combine(host.Folder, "Made by Enter")), Is.True);
        }

        [AvaloniaTest]
        public void Delete_IsAskedFirst_EscKeeps_EnterDeletes()
        {
            using MainWindowTestHost host = Started();
            string doomed = Path.Combine(host.Folder, "doomed.txt");
            File.WriteAllText(doomed, "x");
            Assert.That(host.Window.RunCommand("ui.pane.refresh"), Is.True);
            host.WaitForStatus("Refreshed");
            Select(host, "doomed.txt");

            Window question = Ask(host, PhysicalKey.F8);
            Assert.That(question, Is.InstanceOf<RetroFrame.Avalonia.Controls.DialogWindow>(), "RetroFrame's blocking window");
            Assert.That(((RetroFrame.Avalonia.Controls.DialogWindow)question).Kind, Is.EqualTo(RetroFrame.Avalonia.Controls.DialogKind.Delete));
            Button main = Find<Button>(question);
            Assert.That(main.Content, Is.EqualTo("Delete"), "the button says what it does");
            Assert.That(main.Classes.Contains("danger"), Is.True);
            question.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            host.WaitForStatus("Delete cancelled");
            Assert.That(File.Exists(doomed), Is.True, "Esc keeps the file");

            question = Ask(host, PhysicalKey.F8);
            question.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.That(MainWindowTestHost.PollUntil(() => !File.Exists(doomed)), Is.True, host.Status);
        }

        [AvaloniaTest]
        public void Help_OpensOnce_EscCloses()
        {
            using MainWindowTestHost host = Started();
            host.Window.RunCommand("ui.help.open");
            host.Window.RunCommand("ui.help.open");
            Dispatcher.UIThread.RunJobs();
            Assert.That(host.Window.OwnedWindows.Count, Is.EqualTo(1), "one copy");
            host.Window.OwnedWindows[0].KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.That(host.Window.OwnedWindows.Count, Is.EqualTo(0));
        }

        // Every window that has a way out has it on Esc.
        [AvaloniaTest]
        public void WindowsWithAWayOut_HaveItOnEsc()
        {
            Window[] windows = { new EditFileDialog(), new FileViewerDialog(), new GenericMountDialog(), new NdfsInfoDialog(), new DiskInfoWindow(), new NdfsDiskInfoWindow(), new NdfsUserInfoWindow() };
            for (int i = 0; i < windows.Length; i++)
            {
                Window w = windows[i];
                bool found = false;
                w.Show();
                Dispatcher.UIThread.RunJobs();
                using (System.Collections.Generic.IEnumerator<Avalonia.Visual> e = w.GetVisualDescendants().GetEnumerator())
                {
                    while (e.MoveNext())
                        found |= e.Current is Button { IsCancel: true };
                }

                w.Close();
                Assert.That(found, Is.True, w.GetType().Name);
            }
        }

        // The window's size and the side panel's state come back from the settings file's text.
        [Test]
        public void Settings_KeepWindowAndSidePanel()
        {
            UiSettings s = new UiSettings { SidePanel = SidePanelState.Narrow, SidePanelWidth = 321 };
            s.MainWindow.Width = 1234;
            s.MainWindow.X = -7;
            UiSettings back = JsonSerializer.Deserialize<UiSettings>(JsonSerializer.Serialize(s))!;
            Assert.That(back.MainWindow.Width, Is.EqualTo(1234));
            Assert.That(back.MainWindow.X, Is.EqualTo(-7));
            Assert.That(back.SidePanel, Is.EqualTo(SidePanelState.Narrow));
            Assert.That(back.SidePanelWidth, Is.EqualTo(321));
            Assert.That(JsonSerializer.Deserialize<UiSettings>("{}")!.SidePanelWidth, Is.EqualTo(AppFrame.OpenWidth), "a settings file from before the width");
        }

        // A started window with the image's folder in the active right pane.
        private static MainWindowTestHost Started()
        {
            MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            host.Window.RunCommand("ui.pane.switch");
            Dispatcher.UIThread.RunJobs();
            return host;
        }

        private static Window Ask(MainWindowTestHost host, PhysicalKey key)
        {
            host.Window.KeyPressQwerty(key, RawInputModifiers.None);
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.OwnedWindows.Count == 1), Is.True, key + " asks; status: " + host.Status);
            Dispatcher.UIThread.RunJobs();
            return host.Window.OwnedWindows[0];
        }

        private static void Select(MainWindowTestHost host, string name)
        {
            System.Collections.IList rows = (System.Collections.IList)host.Window.RightPanel.ItemsSource!;
            for (int i = 0; i < rows.Count; i++)
            {
                if (((FileEntryViewModel)rows[i]!).Name == name)
                {
                    host.Window.RightPanel.SelectedItem = rows[i];
                    Dispatcher.UIThread.RunJobs();
                    return;
                }
            }

            Assert.Fail(name + " is not listed");
        }

        // The first control of a type in a window.
        private static T Find<T>(Window window)
            where T : Control
        {
            using System.Collections.Generic.IEnumerator<Avalonia.Visual> e = window.GetVisualDescendants().GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current is T control && control.GetType() == typeof(T))
                    return control;
            }

            Assert.Fail(typeof(T).Name + " is not in the window");
            return null!;
        }
    }
}
