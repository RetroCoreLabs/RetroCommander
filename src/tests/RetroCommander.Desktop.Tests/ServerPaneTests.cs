//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Moq;
using NUnit.Framework;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroCommander.Desktop.Controls;
using RetroCommander.Desktop.ViewModels;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// The main window with a server in a pane: the header says it is remote and whether it is
    /// connected, the button disconnects and reconnects, a lost link is shown, and a saved
    /// connection is listed in the sidebar and opens from there. Run headless on a real window.
    /// </summary>
    /// <remarks>
    /// The server is a stand-in file source, so no network is needed; the real servers are proved
    /// in the explicit server tests. Saved connections are kept in the test's own folder.
    /// </remarks>
    [TestFixture]
    public class ServerPaneTests
    {
        private static FileSourceException Lost() => new(FileSourceError.Protocol, "/", "connection reset");

        private static Mock<IFileSource> Server()
        {
            Mock<IFileSource> m = new();
            m.Setup(s => s.Describe()).Returns(new FileSourceDescription { Name = "lab box", Kind = "test" });
            m.Setup(s => s.ListAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<FileMetadata> { new() { Name = "README", Path = "/README", Size = 10 } });
            return m;
        }

        private static TextBlock Text(MainWindow w, string name) => w.FindControl<TextBlock>(name)!;

        private static Button ButtonOf(MainWindow w, string name) => w.FindControl<Button>(name)!;

        private static bool BadgeShown(MainWindow w) => w.FindControl<Border>("LeftConnectionBadge")!.IsVisible;

        // Shows the window and waits for its own start-up panels, so they do not replace the
        // pane a test puts in afterwards.
        private static void ShowReady(MainWindowTestHost host)
        {
            host.Window.Show();
            bool ready = MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready - Left:"));
            Assert.That(ready, Is.True, "start-up status: " + host.Status);
        }

        [AvaloniaTest]
        public async Task AServerPane_SaysRemoteAndConnected_AndTheButtonDisconnectsAndReconnects()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            ShowReady(host);
            int opens = 0;
            ConnectedFileSource connection = await ConnectedFileSource.OpenAsync(
                _ =>
                {
                    opens++;
                    return Task.FromResult(Server().Object);
                },
                "test://lab box",
                null);

            await host.Window.ShowInPaneAsync(true, new FileSourcePanel("p1", connection, "test://lab box", isRemote: true));

            Assert.That(BadgeShown(host.Window), Is.True, "a server pane shows the badge");
            Assert.That(Text(host.Window, "LeftConnectionText").Text, Is.EqualTo("● Remote, connected"));
            Assert.That(ButtonOf(host.Window, "LeftConnectionButton").Content, Is.EqualTo("Disconnect"));
            Assert.That(ButtonOf(host.Window, "LeftConnectionButton").IsVisible, Is.True);

            await host.Window.PressConnectionButtonAsync(true);
            Assert.That(Text(host.Window, "LeftConnectionText").Text, Is.EqualTo("○ Remote, disconnected"));
            Assert.That(ButtonOf(host.Window, "LeftConnectionButton").Content, Is.EqualTo("Reconnect"));
            Assert.That(host.Status, Is.EqualTo("Disconnected from test://lab box"));

            await host.Window.PressConnectionButtonAsync(true);
            Assert.That(Text(host.Window, "LeftConnectionText").Text, Is.EqualTo("● Remote, connected"));
            Assert.That(ButtonOf(host.Window, "LeftConnectionButton").Content, Is.EqualTo("Disconnect"));
            Assert.That(opens, Is.EqualTo(2), "Reconnect opened the server again");
        }

        [AvaloniaTest]
        public async Task ALostLink_ThatCannotBeOpenedAgain_IsShownInTheHeaderAndTheStatus()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            ShowReady(host);
            Mock<IFileSource> first = Server();
            int opens = 0;
            ConnectedFileSource connection = await ConnectedFileSource.OpenAsync(
                _ =>
                {
                    opens++;
                    if (opens == 1)
                        return Task.FromResult(first.Object);
                    throw new FileSourceException(FileSourceError.Protocol, "/", "no route to host");
                },
                "test://lab box",
                null);
            await host.Window.ShowInPaneAsync(true, new FileSourcePanel("p1", connection, "test://lab box", isRemote: true));

            // The link drops: the next listing fails, the one reopen fails too.
            first.Setup(s => s.ListAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(Lost());
            Assert.ThrowsAsync<FileSourceException>(() => connection.ListAsync("/"));

            bool shown = MainWindowTestHost.PollUntil(() => Text(host.Window, "LeftConnectionText").Text == "○ Remote, connection lost");
            Assert.That(shown, Is.True, "header: " + Text(host.Window, "LeftConnectionText").Text);
            Assert.That(ButtonOf(host.Window, "LeftConnectionButton").Content, Is.EqualTo("Reconnect"));
            Assert.That(host.Error, Does.StartWith("Lost the connection to test://lab box").And.Contain("Press Reconnect"));
            Assert.That(opens, Is.EqualTo(2), "it tried to open it again exactly once");
        }

        [AvaloniaTest]
        public async Task AFolderPane_ShowsNoServerBadge()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            ShowReady(host);
            Dictionary<string, string> values = new() { ["path"] = host.Folder };

            FileSourcePanel folder = await FileSourceConnections.OpenAsync(new FileSourceConnections().Find("local")!, values);
            await host.Window.ShowInPaneAsync(true, folder);

            Assert.That(BadgeShown(host.Window), Is.False);
            Assert.That(ButtonOf(host.Window, "LeftConnectionButton").IsVisible, Is.False);
        }

        [AvaloniaTest]
        public async Task ASavedConnection_IsInTheSidebarsServers_AndOpensFromThere()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string savedDir = host.Folder + "-saved";
            try
            {
                SavedConnectionStore saved = new SavedConnectionStore(Path.Combine(savedDir, "connections.json"));
                IFileSourceKind local = new FileSourceConnections().Find("local")!;
                saved.Save(local, "My folder", new Dictionary<string, string> { ["path"] = host.Folder }, keepSecrets: true);
                host.Window.SavedConnections = saved;
                host.Window.SharedSettings = new SharedSettingsStore(Path.Combine(savedDir, "shared.json"));
                ShowReady(host);

                NavigationSidebarViewModel sidebar = host.Window.NavigationSidebar.ViewModel;
                bool listed = MainWindowTestHost.PollUntil(() => sidebar.ServersSection.Items.Count == 1);
                Assert.That(listed, Is.True, "the Servers group lists the saved connection");
                SidebarItemViewModel item = sidebar.ServersSection.Items[0];
                Assert.That(item.Name, Is.EqualTo("My folder"));

                // The window writes its log on a thread of its own; wait until the file is there, so
                // the folder holds exactly the test image and the log when it is counted.
                Assert.That(MainWindowTestHost.PollUntil(() => File.Exists(Path.Combine(host.Folder, "test.log"))), Is.True, "the window's log is written");
                host.Window.OnSidebarItemSelected(null, new SidebarItemSelectedEventArgs(item));
                bool opened = MainWindowTestHost.PollUntil(() => host.Status == "✓ Opened My folder" || host.Error.Length > 0);
                Assert.That(opened, Is.True, "status: " + host.Status + " error: " + host.Error);
                Assert.That(host.Status, Is.EqualTo("✓ Opened My folder"));
                Assert.That(Text(host.Window, "LeftPanelStatus").Text, Does.StartWith("Left: 2 - ").And.Contain(" free of "), "the folder holds the test image and the window's log, and its disk tells its space");
            }
            finally
            {
                if (Directory.Exists(savedDir))
                    Directory.Delete(savedDir, recursive: true);
            }
        }
    }
}
