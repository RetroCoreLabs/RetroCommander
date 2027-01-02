//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using RetroCommander.Core;

namespace RetroCommander.Desktop.Services.Mcp;

/// <summary>
/// The MCP server inside RetroCommander: it starts with the window and stops with it, and listens on one fixed TCP
/// port on this computer only.
/// </summary>
/// <remarks>
/// <para><b>One state</b></para>
/// Every tool is one of the window's named commands and runs on the window's thread, one at a time, so all clients and
/// the person at the window see and change the same thing. No tool skips a question the window asks.
/// <para><b>When the port is taken</b></para>
/// The server does not start and says so; it never picks another port.
/// </remarks>
internal sealed class CommanderMcpServer : IAsyncDisposable
{
    /// <summary>
    /// The port on 127.0.0.1. Other MCP servers on this workstation use 5715, 5720, 5721 and 2525.
    /// </summary>
    public const int DefaultPort = 5722;

    private readonly WebApplication _app;

    private CommanderMcpServer(WebApplication app, int port)
    {
        _app = app;
        Url = "http://127.0.0.1:" + port + "/mcp";
    }

    /// <summary>
    /// Gets the address clients connect to.
    /// </summary>
    public string Url { get; }

    /// <summary>
    /// Gets whether the server is stopping or has stopped.
    /// </summary>
    internal bool IsStopping => _app.Lifetime.ApplicationStopping.IsCancellationRequested;

    /// <summary>
    /// Starts the server.
    /// </summary>
    /// <param name="window">
    /// The window whose commands are the tools.
    /// </param>
    /// <param name="port">
    /// The TCP port on 127.0.0.1.
    /// </param>
    /// <returns>
    /// The running server.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown, with a message fit to show, when the port is already in use.
    /// </exception>
    public static async Task<CommanderMcpServer> StartAsync(MainWindow window, int port)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:" + port);

        // The host's own lifetime catches the program's stop signals (SIGTERM, Ctrl+C) and then stops only this server, so
        // the window would run on. The signals are the program's (StopSignals).
        builder.Services.AddSingleton<IHostLifetime, LifetimeOfTheWindow>();

        // A client that keeps its connection open must not hold up closing the window.
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(1));
        builder.Services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = "RetroCommander", Version = BuildIdentity.Version };
                options.ServerInstructions =
                    "RetroCommander, a two-pane file manager for retro disk images. Every tool does what a menu item, button or key " +
                    "does in the open window. Read ui_state first: it says what is on screen. A command that asks a question " +
                    "opens it on screen: read it in ui_state and answer it with ui_dialog_answer. Until it is answered the other " +
                    "commands are refused, as they are for the person at the window.";
            })
            .WithHttpTransport()
            .WithListToolsHandler((request, ct) => ValueTask.FromResult(new ListToolsResult { Tools = Tools(window) }))
            .WithCallToolHandler((request, ct) =>
                new ValueTask<CallToolResult>(CallAsync(window, request.Params?.Name ?? string.Empty, request.Params?.Arguments)));

        WebApplication app = builder.Build();

        // Only this computer's own names: a web page that points its own name at 127.0.0.1 is refused.
        app.Use((HttpContext context, RequestDelegate next) =>
        {
            string host = context.Request.Host.Host;
            if (host == "127.0.0.1" || host == "localhost")
                return next(context);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        });
        app.MapMcp("/mcp");
        try
        {
            await app.StartAsync().ConfigureAwait(false);
        }
        catch (IOException ex) when (IsPortInUse(ex))
        {
            await app.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException("The MCP server is off: port " + port + " on 127.0.0.1 is already in use by another program.", ex);
        }

        return new CommanderMcpServer(app, port);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }

    // The server starts and stops with the window, by StartAsync and DisposeAsync, and by nothing else.
    private sealed class LifetimeOfTheWindow : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static bool IsPortInUse(Exception ex)
    {
        for (Exception? e = ex; e != null; e = e.InnerException)
        {
            if (e is SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse })
                return true;
        }

        return false;
    }

    // One tool for each command; a dot in the name becomes an underscore.
    private static List<Tool> Tools(MainWindow window)
    {
        List<Tool> tools = new List<Tool>();
        using Dictionary<string, UiCommand>.ValueCollection.Enumerator e = window.Commands.Values.GetEnumerator();
        while (e.MoveNext())
        {
            UiCommand command = e.Current;
            JsonObject properties = new JsonObject();
            JsonArray required = new JsonArray();
            for (int i = 0; i < command.Arguments.Length; i++)
            {
                string name = command.Arguments[i].TrimEnd('?');
                properties[name] = new JsonObject { ["type"] = "string" };
                if (name.Length == command.Arguments[i].Length)
                    required.Add(name);
            }

            JsonObject schema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required };
            tools.Add(new Tool
            {
                Name = command.Name.Replace('.', '_'),
                Description = command.Description,
                InputSchema = JsonSerializer.SerializeToElement(schema),
            });
        }

        return tools;
    }

    private static async Task<CallToolResult> CallAsync(MainWindow window, string tool, IDictionary<string, JsonElement>? arguments)
    {
        try
        {
            // The MCP server answers on its own threads; the call goes to the window's own dispatcher,
            // never the global Dispatcher.UIThread, which a background thread can claim.
            string answer = await window.Dispatcher.InvokeAsync(() => window.RunForMcp(tool, arguments));
            return Result(answer, false);
        }
        catch (ArgumentException ex)
        {
            return Result(ex.Message, true);
        }
    }

    private static CallToolResult Result(string text, bool error)
        => new CallToolResult { IsError = error, Content = new List<ContentBlock> { new TextContentBlock { Text = text } } };
}
