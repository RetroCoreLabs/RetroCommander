//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Identity;
using RetroIO.Protocols.Econet.FileServer;
using RetroIO.Protocols.Econet.FileServer.Bulk;
using RetroIO.Protocols.Econet.FileServer.Configuration;
using RetroIO.Protocols.Econet.FileServer.Discs;
using RetroIO.Protocols.Econet.FileServer.Handlers;
using RetroIO.Protocols.Econet.FileServer.Handles;
using RetroIO.Protocols.Econet.FileServer.Paths;
using RetroIO.Protocols.Econet.FileServer.Sessions;
using RetroIO.Protocols.Econet.FileServer.Users;
using RetroIO.Protocols.Econet.Protocol.Aun;
using RetroIO.Protocols.Econet.Server;
using RetroIO.Protocols.Econet.Server.Transport;
using RetroIO.Server.Core.FileSystem;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Tests;

/// <summary>
/// An Econet file server opened through RetroIO's Econet kind works in a panel: folders are told
/// from files, and files are read, written, renamed and deleted.
/// </summary>
/// <remarks>
/// RetroIO's own Econet file server runs in the test over AUN (Econet over UDP) on a port the
/// operating system gives, serving a temporary folder through the folder backend, with one user
/// SYST and no password. The folders and the small file are the case RetroIO's listing used to
/// mix up (fixed in RetroIO c82f4d8: a folder is now bit 5 of the access byte, as Acorn's own
/// Level 3 server sends it).
/// </remarks>
[TestFixture]
public class EconetServerTests
{
    private IHost _host = null!;
    private string _root = null!;
    private string _users = null!;
    private int _port;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        _root = Path.Combine(Path.GetTempPath(), "retrocommander-econet-" + Environment.ProcessId);
        _users = _root + "-users";
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(_users);

        LocalFileSystemBackend files = new LocalFileSystemBackend();
        FileServerBootstrap.EnsureLayout(files, _root, "RetroFS");
        EconetUserDirectory users = Users(_users);
        DiscCatalog discs = new DiscCatalog(files, _root, "RetroFS");
        FileServerSessionManager sessions = new FileServerSessionManager(files, users, discs, _root);
        FileServerContext context = new FileServerContext(
            files, users, discs, sessions, new FileServerHandleManager(), new PathResolver(files, discs, _root),
            new BulkTransferManager(), new FileServerConfiguration(), new FileServerClock(),
            _root, "RetroFS", FileServerCommandHandler.DefaultVersionString);

        _port = FreeUdpPort();
        UdpAunTransport transport = new UdpAunTransport(_port, new AunAddressMapper(network: 1), NullLogger<UdpAunTransport>.Instance);
        _host = Host.CreateDefaultBuilder()
            .ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning))
            .ConfigureServices(services =>
            {
                services.AddSingleton<IFileSystemBackend>(files);
                services.AddSingleton(context);
                services.AddSingleton(sessions);
                services.AddSingleton<FileServerCommandHandler>();
                services.AddSingleton<BulkTransferHandler>();
                services.AddSingleton<ITransport>(transport);
                services.AddHostedService(sp => new EconetFileServerService(
                    new ITransport[] { transport },
                    sp.GetRequiredService<FileServerCommandHandler>(),
                    sp.GetRequiredService<BulkTransferHandler>(),
                    sp.GetRequiredService<FileServerSessionManager>(),
                    NullLogger<EconetFileServerService>.Instance));
            })
            .Build();
        await _host.StartAsync();
        await transport.Listening.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [OneTimeTearDown]
    public async Task StopServer()
    {
        await _host.StopAsync(TimeSpan.FromSeconds(5));
        ServiceProviderServiceExtensions.GetRequiredService<ITransport>(_host.Services).Dispose();
        _host.Dispose();
        Directory.Delete(_root, recursive: true);
        Directory.Delete(_users, recursive: true);
    }

    [Test]
    public async Task AServer_TellsFoldersFromSmallFiles_AndWorksInAPanel()
    {
        using FileSourcePanel panel = await OpenAsync();
        Assert.That(panel.IsRemote, Is.True);
        Assert.That(panel.FileSystemType, Is.EqualTo("econet"));

        await panel.CreateDirectoryAsync("D");
        using (MemoryStream two = new MemoryStream(new byte[] { 0x41, 0x42 }))
        {
            await panel.CreateFileAsync("F", two);
        }

        using (MemoryStream content = new MemoryStream(Encoding.ASCII.GetBytes("Hello Econet")))
        {
            await panel.CreateFileAsync("HELLO2", content);
        }

        await panel.RefreshAsync();
        Assert.That(Find(panel, "D").IsDirectory, Is.True, "a folder is listed as a folder");
        Assert.That(Find(panel, "F").IsDirectory, Is.False, "a 2-byte file is listed as a file");
        Assert.That(Find(panel, "F").Size, Is.EqualTo(2));

        using (Stream s = await Find(panel, "HELLO2").OpenReadAsync())
        using (StreamReader r = new StreamReader(s))
        {
            Assert.That(await r.ReadToEndAsync(), Is.EqualTo("Hello Econet"), "the bytes came back from the server");
        }

        await panel.RenameAsync(Find(panel, "HELLO2"), "RENAMED");
        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Contain("RENAMED").And.Not.Contain("HELLO2"));

        string back = panel.CurrentPath;
        await panel.NavigateIntoAsync(Find(panel, "D"));
        Assert.That(panel.CurrentPath, Is.Not.EqualTo(back), "the folder opens");
        await panel.NavigateAsync(back);

        await panel.DeleteAsync(Find(panel, "RENAMED"));
        await panel.DeleteAsync(Find(panel, "F"));
        await panel.DeleteAsync(Find(panel, "D"));
        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain("RENAMED").And.Not.Contain("F").And.Not.Contain("D"));
    }

    private async Task<FileSourcePanel> OpenAsync()
    {
        IFileSourceKind kind = new FileSourceConnections().Find("econet")!;
        Dictionary<string, string> values = new()
        {
            ["host"] = "127.0.0.1",
            ["port"] = _port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["user"] = "SYST",
            ["password"] = string.Empty,
        };
        Assert.That(FileSourceConnections.Check(kind, values), Is.Null);
        return await FileSourceConnections.OpenAsync(kind, values);
    }

    // One user, SYST, allowed on Econet with no password, kept in a folder of the test's own.
    private static EconetUserDirectory Users(string folder)
    {
        JsonRetroIDP idp = new JsonRetroIDP(Path.Combine(folder, "users.json"), Path.Combine(folder, "groups.json"));
        RetroUser syst = new RetroUser
        {
            UserId = Guid.NewGuid(),
            Username = "SYST",
            DisplayName = "System Manager",
            IsActive = true,
            IsAdmin = true,
            AllowEconet = true,
            AllowTnfs = false,
        };
        syst.Metadata[EconetMetadataKeys.AllowEmptyPassword] = "true";
        syst.Metadata[EconetMetadataKeys.DiscMask] = "65535";
        idp.CreateUserAsync(syst).AsTask().GetAwaiter().GetResult();
        idp.SaveAsync().AsTask().GetAwaiter().GetResult();
        return new EconetUserDirectory(idp);
    }

    private static int FreeUdpPort()
    {
        using Socket probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        probe.ExclusiveAddressUse = true;
        probe.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)probe.LocalEndPoint!).Port;
    }

    private static List<string> Names(IFileSystemPanel panel)
    {
        List<string> names = new();
        for (int i = 0; i < panel.Entries.Count; i++)
            names.Add(panel.Entries[i].Name);
        return names;
    }

    private static IFileSystemEntry Find(IFileSystemPanel panel, string name)
    {
        for (int i = 0; i < panel.Entries.Count; i++)
        {
            if (panel.Entries[i].Name == name)
                return panel.Entries[i];
        }

        throw new AssertionException("'" + name + "' is not listed");
    }
}
