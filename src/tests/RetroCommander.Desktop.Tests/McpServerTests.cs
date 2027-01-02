//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- the MCP server inside the window (UI style guide section 13): every named command is
// a tool, two clients see one state, a question is answered and never skipped, and a taken port is said.
// The calls go over real HTTP on a free port, never the program's own port.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using Avalonia.Headless.NUnit;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NUnit.Framework;
using RetroCommander.Desktop.Services.Mcp;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class McpServerTests
    {
        [AvaloniaTest]
        public async Task EveryCommandIsATool_AndTwoClientsSeeOneState()
        {
            using MainWindowTestHost host = Started();
            await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, FreePort());
            await using McpClient one = await Connect(server);
            await using McpClient two = await Connect(server);

            IList<McpClientTool> tools = await one.ListToolsAsync();
            Assert.That(tools.Count, Is.EqualTo(host.Window.Commands.Count));

            await Call(one, "ui_sidepanel_set", "state", "narrow");
            Assert.That(await Call(two, "ui_state"), Does.Contain("\"sidePanel\": \"Narrow\""));

            CallToolResult wrong = await two.CallToolAsync("ui_sidepanel_set", new Dictionary<string, object?> { ["state"] = "wide" });
            Assert.That(wrong.IsError, Is.True);
            CallToolResult extra = await two.CallToolAsync("ui_state", new Dictionary<string, object?> { ["x"] = "1" });
            Assert.That(extra.IsError, Is.True, "an argument the tool does not have is refused");
        }

        [AvaloniaTest]
        public async Task Delete_AsksOnScreen_AndWaitsForTheAnswer()
        {
            using MainWindowTestHost host = Started();
            string doomed = Path.Combine(host.Folder, "doomed.txt");
            File.WriteAllText(doomed, "x");
            await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, FreePort());
            await using McpClient client = await Connect(server);

            await Call(client, "ui_pane_activate", "pane", "right");
            await Call(client, "ui_pane_refresh");
            await Until(async () => (await Call(client, "ui_pane_read")).Contains("doomed.txt"));
            await Call(client, "ui_pane_select", "names", "doomed.txt");

            await Call(client, "ui_file_delete");
            await Until(async () => (await Call(client, "ui_state")).Contains("\"blocking\": true"));
            string state = await Call(client, "ui_state");
            Assert.That(state, Does.Contain("\"Delete\"").And.Contain("\"Cancel\""));
            Assert.That(File.Exists(doomed), Is.True, "nothing is deleted before the answer");

            CallToolResult refused = await client.CallToolAsync("ui_pane_up", new Dictionary<string, object?>());
            Assert.That(refused.IsError, Is.True, "other commands wait for the answer");

            await Call(client, "ui_dialog_answer", "button", "Delete");
            await Until(() => Task.FromResult(!File.Exists(doomed)));
        }

        // A text field of a question is set by its name.
        [AvaloniaTest]
        public async Task NewFolder_NameIsSetAndAnswered()
        {
            using MainWindowTestHost host = Started();
            await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, FreePort());
            await using McpClient client = await Connect(server);
            await Call(client, "ui_pane_activate", "pane", "right");
            await Call(client, "ui_folder_new");
            await Until(async () => (await Call(client, "ui_state")).Contains("\"DialogInput\""));
            CallToolResult set = await client.CallToolAsync("ui_dialog_set", new Dictionary<string, object?> { ["field"] = "DialogInput", ["value"] = "From MCP" });
            Assert.That(set.IsError, Is.Not.True);
            await Call(client, "ui_dialog_answer", "button", "Create");
            await Until(() => Task.FromResult(Directory.Exists(Path.Combine(host.Folder, "From MCP"))));
        }

        // A disk image opened from the RIGHT pane is the one in the right pane's folder (a double-click there looked for
        // it in the left pane's folder).
        [AvaloniaTest]
        public async Task Enter_InTheRightPane_OpensTheRightPanesImage()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready - Left:")), Is.True, host.Status);
            await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, FreePort());
            await using McpClient client = await Connect(server);
            CallToolResult go = await client.CallToolAsync("ui_pane_goto", new Dictionary<string, object?> { ["path"] = host.Folder, ["pane"] = "right" });
            Assert.That(go.IsError, Is.Not.True);
            await Until(async () => (await Call(client, "ui_pane_read", "pane", "right")).Contains(MainWindowTestHost.ImageName));
            await Call(client, "ui_pane_select", "names", MainWindowTestHost.ImageName);
            await Call(client, "ui_pane_enter", "pane", "right");
            await Until(() => Task.FromResult(host.Window.NavigationSidebar.ViewModel.MountsSection.Items.Count == 1 || host.Error.Length > 0));
            Assert.That(host.Error, Is.Empty);
            Assert.That(host.Window.NavigationSidebar.ViewModel.MountsSection.Items[0].Name, Does.StartWith("Game Disk 1"));
        }

        // Sorting a pane and folding a section of the side panel, which were clicks only.
        [AvaloniaTest]
        public async Task SortAndFold_AreCommands()
        {
            using MainWindowTestHost host = Started();
            File.WriteAllText(Path.Combine(host.Folder, "aaa.txt"), "x");
            File.WriteAllText(Path.Combine(host.Folder, "zzz.txt"), "x");
            await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, FreePort());
            await using McpClient client = await Connect(server);
            await Call(client, "ui_pane_activate", "pane", "right");
            await Call(client, "ui_pane_refresh");
            await Until(async () => (await Call(client, "ui_pane_read")).Contains("zzz.txt"));

            CallToolResult sorted = await client.CallToolAsync("ui_pane_sort", new Dictionary<string, object?> { ["column"] = "Name", ["direction"] = "down" });
            Assert.That(sorted.IsError, Is.Not.True);
            string rows = await Call(client, "ui_pane_read");
            Assert.That(rows.IndexOf("zzz.txt", StringComparison.Ordinal), Is.LessThan(rows.IndexOf("aaa.txt", StringComparison.Ordinal)));
            await Call(client, "ui_pane_sort", "column", "Name");
            rows = await Call(client, "ui_pane_read");
            Assert.That(rows.IndexOf("zzz.txt", StringComparison.Ordinal), Is.GreaterThan(rows.IndexOf("aaa.txt", StringComparison.Ordinal)));

            CallToolResult none = await client.CallToolAsync("ui_pane_sort", new Dictionary<string, object?> { ["column"] = "Colour" });
            Assert.That(none.IsError, Is.True);

            string section = host.Window.NavigationSidebar.ViewModel.MountsSection.Title;
            await client.CallToolAsync("ui_place_section", new Dictionary<string, object?> { ["section"] = section, ["state"] = "folded" });
            Assert.That(host.Window.NavigationSidebar.ViewModel.MountsSection.IsExpanded, Is.False);
            string state = await Call(client, "ui_state");
            Assert.That(state.Substring(state.IndexOf("foldedPlaces", StringComparison.Ordinal)), Does.Contain(section));
        }

        [AvaloniaTest]
        public async Task TakenPort_IsSaid()
        {
            using MainWindowTestHost host = Started();
            TcpListener holder = new TcpListener(IPAddress.Loopback, 0);
            holder.Start();
            try
            {
                int port = ((IPEndPoint)holder.LocalEndpoint).Port;
                InvalidOperationException? refused = null;
                try
                {
                    await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, port);
                }
                catch (InvalidOperationException ex)
                {
                    refused = ex;
                }

                Assert.That(refused, Is.Not.Null);
                Assert.That(refused!.Message, Does.Contain("port " + port).And.Contain("already in use"));
                host.Window.ShowMcp("MCP off", refused.Message);
                Assert.That(host.Error, Is.EqualTo(refused.Message));
            }
            finally
            {
                holder.Stop();
            }
        }

        // A web page that points its own name at 127.0.0.1 must not reach the tools.
        [AvaloniaTest]
        public async Task AnotherHostName_IsRefused()
        {
            using MainWindowTestHost host = Started();
            await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, FreePort());
            using HttpClient http = new HttpClient();
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, server.Url);
            request.Headers.Host = "example.test";
            using HttpResponseMessage answer = await http.SendAsync(request);
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        private static MainWindowTestHost Started()
        {
            MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            host.Window.Show();
            host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
            return host;
        }

        private static Task<McpClient> Connect(CommanderMcpServer server)
            => McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(server.Url) }));

        private static async Task<string> Call(McpClient client, string tool, string? argument = null, string? value = null)
        {
            Dictionary<string, object?> arguments = new Dictionary<string, object?>();
            if (argument != null)
                arguments[argument] = value;
            CallToolResult result = await client.CallToolAsync(tool, arguments);
            string text = ((TextContentBlock)result.Content[0]).Text;
            Assert.That(result.IsError, Is.Not.True, tool + ": " + text);
            return text;
        }

        private delegate Task<bool> Condition();

        // Asks until the condition holds, or fails after 30 seconds.
        private static async Task Until(Condition condition)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(30);
            while (!await condition())
            {
                Assert.That(DateTime.UtcNow, Is.LessThan(end), "timed out");
                await Task.Delay(20);
            }
        }

        internal static int FreePort()
        {
            TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
    }
}
