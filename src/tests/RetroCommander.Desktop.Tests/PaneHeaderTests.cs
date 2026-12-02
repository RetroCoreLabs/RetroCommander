//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- each pane's header (UI redesign, replaces the shared address bar):
//  - the path is an edit box: Enter goes to the typed folder in THAT pane, Esc puts the folder back;
//  - each pane has its own Back button, enabled once the pane has somewhere to go back to;
//  - Ctrl+L puts the cursor in the active pane's path box.
//  - file list rows: a folder shows its plain name with a folder icon and no size text.

using System.IO;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NUnit.Framework;
using Avalonia.Headless.NUnit;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class PaneHeaderTests
    {
        [AvaloniaTest]
        public void PathBox_EnterGoes_EscRestores_BackReturns()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            string sub = Path.Combine(host.Folder, "Sub folder");
            Directory.CreateDirectory(sub);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");

            // Type a folder in the RIGHT pane's box and press Enter: the right pane goes there, the left stays.
            string leftBefore = host.Window.LeftPanelPath.Text ?? string.Empty;
            host.Window.RightPanelPath.Focus();
            host.Window.RightPanelPath.Text = sub;
            host.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.That(MainWindowTestHost.PollUntil(() => Same(host.Window.RightPanelPath.Text, sub)), Is.True, host.Window.RightPanelPath.Text);
            // Leaving the box shows the pane's real folder, so this proves the pane went there (not just the typed text).
            host.Window.RightPanel.Focus();
            Dispatcher.UIThread.RunJobs();
            Assert.That(Same(host.Window.RightPanelPath.Text, sub), Is.True, "the right pane is in the typed folder: " + host.Window.RightPanelPath.Text);
            Assert.That(host.Window.LeftPanelPath.Text, Is.EqualTo(leftBefore), "Enter in the right box leaves the left pane alone");
            Assert.That(host.Window.Title, Is.EqualTo("RetroCommander - " + host.Window.RightPanelPath.Text), "the title names the active pane's folder");
            Assert.That(host.Window.BtnRightBack.IsEnabled, Is.True);

            // Half-typed path, then Esc: the pane's folder comes back.
            host.Window.RightPanelPath.Focus();
            host.Window.RightPanelPath.Text = "C:\\half typ";
            host.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.That(Same(host.Window.RightPanelPath.Text, sub), Is.True, host.Window.RightPanelPath.Text);

            // Back returns the right pane to the image's folder.
            ((Avalonia.Automation.Provider.IInvokeProvider)Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(host.Window.BtnRightBack)).Invoke();
            Assert.That(MainWindowTestHost.PollUntil(() => Same(host.Window.RightPanelPath.Text, host.Folder)), Is.True, host.Window.RightPanelPath.Text);

            // Ctrl+L: the cursor goes to the active pane's path box (the right one, used last).
            host.Window.RightPanel.Focus();
            host.Window.KeyPressQwerty(PhysicalKey.L, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();
            Assert.That(host.Window.RightPanelPath.IsFocused, Is.True, "Ctrl+L focuses the active pane's path");
        }

        [AvaloniaTest]
        public void FolderRow_PlainName_FolderIcon_NoSize()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            Directory.CreateDirectory(Path.Combine(host.Folder, "Sub folder"));
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");

            FileEntryViewModel? folder = null;
            FileEntryViewModel? up = null;
            System.Collections.IList rows = (System.Collections.IList)host.Window.RightPanel.ItemsSource!;
            for (int i = 0; i < rows.Count; i++)
            {
                FileEntryViewModel vm = (FileEntryViewModel)rows[i]!;
                if (vm.IsParentDirectory) up = vm;
                else if (vm.Entry != null && vm.Entry.IsDirectory) folder = vm;
            }

            Assert.That(folder, Is.Not.Null, "the sub folder is listed");
            Assert.That(folder!.Name, Is.EqualTo("Sub folder"), "no brackets round a folder's name");
            Assert.That(folder.IsFolder, Is.True);
            Assert.That(folder.IsFile, Is.False);
            Assert.That(folder.SizeFormatted, Is.Empty, "a folder has no size text");
            Assert.That(up, Is.Not.Null);
            Assert.That(up!.SizeFormatted, Is.Empty, "the up row has no size text");
            Assert.That(up.IsFolder || up.IsFile, Is.False, "the up row has only the up icon");
        }

        private static bool Same(string? shown, string folder)
            => string.Equals(shown?.TrimEnd('\\', '/'), folder.TrimEnd('\\', '/'), System.StringComparison.OrdinalIgnoreCase);
    }
}
