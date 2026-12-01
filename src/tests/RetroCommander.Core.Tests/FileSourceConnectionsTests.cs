//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Identity;
using RetroIO.Protocols.Tnfs.Server;
using RetroIO.Protocols.Tnfs.Server.Handlers;
using RetroIO.Protocols.Tnfs.Server.Transport;
using RetroIO.Server.Core.FileSystem;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Tests;

/// <summary>
/// The list of source kinds comes from RetroIO, and a server opened through it works in a panel:
/// RetroIO's own TNFS server runs in the test, serving a temporary folder.
/// </summary>
[TestFixture]
[Category("RealNetwork")]
public class FileSourceConnectionsTests
{
    // Not used by RetroIO's own TNFS tests (16666, 16667, 16690, 16691).
    private const int Port = 16720;

    private IHost _host = null!;
    private const string User = "tester";
    private const string Password = "tnfs-only-word";
    private string _root = null!;
    private JsonRetroIDP _users = null!;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        _root = Path.Combine(Path.GetTempPath(), "retrocommander-tnfs-" + Environment.ProcessId);
        Directory.CreateDirectory(Path.Combine(_root, "sub"));
        Directory.CreateDirectory(_root + "-users");
        File.WriteAllText(Path.Combine(_root, "hello.txt"), "Hello TNFS");
        // One user with a TNFS password of its own: since RetroIO 84721b3 an anonymous mount only
        // reads, and a login by name is checked against the TNFS password only.
        _users = new JsonRetroIDP(Path.Combine(_root + "-users", "users.json"), Path.Combine(_root + "-users", "groups.json"));
        Guid id = Guid.NewGuid();
        await _users.CreateUserAsync(new RetroUser { UserId = id, Username = User, DisplayName = User, IsActive = true, AllowTnfs = true });
        await _users.SetTnfsPasswordAsync(id, Password);
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddSingleton<IFileSystemBackend, LocalFileSystemBackend>();
                services.AddSingleton<SessionManager>(sp => new SessionManager(sp.GetRequiredService<ILogger<SessionManager>>(), TimeSpan.FromMinutes(10), maxSessionsPerIP: 50));
                services.AddSingleton<SessionCommandHandler>(sp =>
                {
                    SessionCommandHandler handler = new SessionCommandHandler(sp.GetRequiredService<SessionManager>(), sp.GetRequiredService<ILogger<SessionCommandHandler>>(), _root, sp.GetRequiredService<IFileSystemBackend>());
                    TnfsServerExtensions.UseUserStore(handler, new RetroIDPAuthenticationProvider(_users));
                    return handler;
                });
                services.AddSingleton<DirectoryCommandHandler>(sp => new DirectoryCommandHandler(sp.GetRequiredService<SessionManager>(), sp.GetRequiredService<ILogger<DirectoryCommandHandler>>(), sp.GetRequiredService<IFileSystemBackend>()));
                services.AddSingleton<FileCommandHandler>(sp => new FileCommandHandler(sp.GetRequiredService<SessionManager>(), sp.GetRequiredService<ILogger<FileCommandHandler>>(), sp.GetRequiredService<IFileSystemBackend>()));
                services.AddSingleton<ITransport>(sp => new TcpTransport(Port, sp.GetRequiredService<ILogger<TcpTransport>>()));
                services.AddHostedService<TnfsServerService>();
                services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
            })
            .Build();
        await _host.StartAsync();
    }

    [OneTimeTearDown]
    public async Task StopServer()
    {
        await _host.StopAsync();
        _host.Dispose();
        _users.Dispose();
        Directory.Delete(_root, recursive: true);
        Directory.Delete(_root + "-users", recursive: true);
    }

    [Test]
    public void TheList_IsRetroIOs_WithoutTheKindsNotForAFileManager()
    {
        FileSourceKindRegistry registry = RetroIO.Storage.Providers.FileSources.FileSourceKinds.AddTo(new FileSourceKindRegistry());
        RetroIO.Storage.Azure.AzureBlobFileSourceKind.AddTo(registry);
        FileSourceConnections connections = new FileSourceConnections(registry);

        int expected = 0;
        for (int i = 0; i < registry.Kinds.Count; i++)
        {
            if (registry.Kinds[i].OfferInFileManager)
                expected++;
        }

        Assert.That(connections.Offered, Has.Count.EqualTo(expected));
        Assert.That(connections.Find("azure"), Is.Null, "RetroIO marks Azure as not for a file manager");
        Assert.That(connections.Find("TNFS"), Is.Not.Null, "found ignoring case");
    }

    [Test]
    public void Check_NamesTheSetting_ThatIsWrong()
    {
        IFileSourceKind tnfs = new FileSourceConnections().Find("tnfs")!;
        string? problem = FileSourceConnections.Check(tnfs, new Dictionary<string, string> { ["host"] = "localhost", ["port"] = "99999" });
        Assert.That(problem, Does.StartWith("Port"));
        Assert.That(FileSourceConnections.Check(tnfs, new Dictionary<string, string> { ["host"] = "localhost" }), Is.Null);
    }

    [Test]
    public void Describe_NeverHoldsTheSecret()
    {
        IFileSourceKind sftp = new FileSourceConnections().Find("sftp")!;
        string text = FileSourceConnections.Describe(sftp, new Dictionary<string, string>
        {
            ["host"] = "server",
            ["user"] = "ronny",
            ["password"] = "hunter2",
            ["path"] = "/home",
        });
        Assert.That(text, Is.EqualTo("sftp://ronny@server:22/home"));
        Assert.That(text, Does.Not.Contain("hunter2"));
    }

    [Test]
    public void AnAddress_FillsRetroIOsSharedSettings_AndAnyOtherAfterTheQuestionMark()
    {
        FileSourceConnections connections = new FileSourceConnections();
        Assert.That(connections.TryParseAddress("sftp://ronny:p%40ss@server:2222/home/disks?host_key_check=accept-new", out IFileSourceKind? kind, out Dictionary<string, string> v), Is.True);
        Assert.That(kind!.Id, Is.EqualTo("sftp"));
        Assert.That(v["user"], Is.EqualTo("ronny"));
        Assert.That(v["password"], Is.EqualTo("p@ss"));
        Assert.That(v["host"], Is.EqualTo("server"));
        Assert.That(v["port"], Is.EqualTo("2222"));
        Assert.That(v["path"], Is.EqualTo("/home/disks"));
        Assert.That(v["host_key_check"], Is.EqualTo("accept-new"));
        Assert.That(FileSourceConnections.Check(kind, v), Is.Null);

        Assert.That(connections.TryParseAddress("local:///E:/Disks", out kind, out v), Is.True);
        Assert.That(v["path"], Is.EqualTo("E:/Disks"));
        Assert.That(v.ContainsKey("host"), Is.False);

        Assert.That(connections.TryParseAddress("azure://container", out _, out _), Is.False, "not offered");
        Assert.That(connections.TryParseAddress("game.d64", out _, out _), Is.False);
    }

    [Test]
    public void DescribeThenParse_GivesTheSameSettings()
    {
        FileSourceConnections connections = new FileSourceConnections();
        IFileSourceKind ftp = connections.Find("ftp")!;
        Dictionary<string, string> given = new() { ["host"] = "nd", ["user"] = "SYSTEM", ["port"] = "21", ["path"] = "/pub" };
        Assert.That(connections.TryParseAddress(FileSourceConnections.Describe(ftp, given), out _, out Dictionary<string, string> back), Is.True);
        Assert.That(back, Is.EquivalentTo(given));
    }

    [Test]
    public async Task ATnfsServer_WorksInAPanel_ListReadWriteRenameDelete()
    {
        IFileSourceKind tnfs = new FileSourceConnections().Find("tnfs")!;
        Dictionary<string, string> values = new() { ["host"] = "127.0.0.1", ["port"] = Port.ToString(), ["user"] = User, ["password"] = Password };

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(tnfs, values);
        Assert.That(panel.IsRemote, Is.True);
        Assert.That(Names(panel), Does.Contain("hello.txt").And.Contain("sub"));

        IFileSystemEntry hello = Find(panel, "hello.txt");
        using (Stream s = await hello.OpenReadAsync())
        using (StreamReader r = new StreamReader(s))
        {
            Assert.That(await r.ReadToEndAsync(), Is.EqualTo("Hello TNFS"));
        }

        using (MemoryStream content = new MemoryStream(Encoding.ASCII.GetBytes("new file")))
        {
            await panel.CreateFileAsync("new.txt", content);
        }

        Assert.That(File.ReadAllText(Path.Combine(_root, "new.txt")), Is.EqualTo("new file"), "the bytes reached the server's folder");

        await panel.RenameAsync(Find(panel, "new.txt"), "renamed.txt");
        Assert.That(File.Exists(Path.Combine(_root, "renamed.txt")), Is.True);

        await panel.DeleteAsync(Find(panel, "renamed.txt"));
        Assert.That(File.Exists(Path.Combine(_root, "renamed.txt")), Is.False);

        await panel.NavigateIntoAsync(Find(panel, "sub"));
        Assert.That(panel.CurrentPath, Is.EqualTo("/sub"));
        await panel.NavigateUpAsync();
        Assert.That(panel.CurrentPath, Is.EqualTo("/"));
    }

    // Without a name the server lets the panel in to read, never to change anything.
    [Test]
    public async Task AnAnonymousTnfsMount_Reads_ButAWriteIsRefused()
    {
        IFileSourceKind tnfs = new FileSourceConnections().Find("tnfs")!;
        Dictionary<string, string> values = new() { ["host"] = "127.0.0.1", ["port"] = Port.ToString() };

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(tnfs, values);
        Assert.That(Names(panel), Does.Contain("hello.txt"));
        using MemoryStream content = new MemoryStream(Encoding.ASCII.GetBytes("not allowed"));
        Assert.ThrowsAsync<FileSourceException>(() => panel.CreateFileAsync("anonymous.txt", content));
        Assert.That(File.Exists(Path.Combine(_root, "anonymous.txt")), Is.False);
    }

    [Test]
    public void AServerThatIsNotThere_FailsOnOpen_WithRetroIOsError()
    {
        IFileSourceKind tnfs = new FileSourceConnections().Find("tnfs")!;
        Dictionary<string, string> values = new() { ["host"] = "127.0.0.1", ["port"] = "16721" };
        Assert.That(async () => await FileSourceConnections.OpenAsync(tnfs, values), Throws.InstanceOf<FileSourceException>());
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
