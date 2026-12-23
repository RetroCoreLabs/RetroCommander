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
        _host = Host.CreateDefaultBuilder()
            // The server logs in detail to the console, which the test runner shows only for a
            // failed test. On GitHub (Windows) the server once stopped answering mid-save: a resend to
            // a client socket already closed made Windows fail the server's next receive, fixed in
            // RetroIO c0c6750.
            .ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning).AddFilter("RetroIO", LogLevel.Debug))
            .ConfigureServices(services =>
            {
                services.AddSingleton<IFileSystemBackend>(files);
                services.AddSingleton(context);
                services.AddSingleton(sessions);
                services.AddSingleton<FileServerCommandHandler>();
                services.AddSingleton<BulkTransferHandler>();
                services.AddSingleton<ITransport>(sp => new UdpAunTransport(_port, new AunAddressMapper(network: 1), sp.GetRequiredService<ILogger<UdpAunTransport>>()));
                services.AddHostedService(sp => new EconetFileServerService(
                    new ITransport[] { sp.GetRequiredService<ITransport>() },
                    sp.GetRequiredService<FileServerCommandHandler>(),
                    sp.GetRequiredService<BulkTransferHandler>(),
                    sp.GetRequiredService<FileServerSessionManager>(),
                    sp.GetRequiredService<ILogger<EconetFileServerService>>()));
            })
            .Build();
        await _host.StartAsync();
        UdpAunTransport transport = (UdpAunTransport)ServiceProviderServiceExtensions.GetRequiredService<ITransport>(_host.Services);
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

    // What the connection said during a test. Printed when the test fails, so the first error is kept
    // (BUGS.md B18: a folder could not be made once on GitHub, and only the reconnect after it was seen).
    private readonly ConnectionLog _log = new();

    [SetUp]
    public void ClearLog() => _log.Clear();

    [TearDown]
    public void PrintLogIfFailed()
    {
        if (TestContext.CurrentContext.Result.Outcome.Status != NUnit.Framework.Interfaces.TestStatus.Passed)
        {
            TestContext.Out.WriteLine("The connection's log:");
            TestContext.Out.WriteLine(_log.Text());
        }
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

        // Like Acorn's Level 3, the server locks a new folder: it is refused until it is unlocked
        // (econet.locked, RetroIO's Econet property, the call the properties window makes).
        Assert.ThrowsAsync<RetroIO.Storage.Core.FileSources.FileSourceException>(() => panel.DeleteAsync(Find(panel, "D")), "a locked folder is not deleted");
        await FileProperties.ChangeAsync(panel.Source, Find(panel, "D").FullPath, new Dictionary<string, string> { ["econet.locked"] = "false" });
        await panel.DeleteAsync(Find(panel, "D"));
        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain("RENAMED").And.Not.Contain("F").And.Not.Contain("D"));
    }

    // Our own Econet address and the UDP port we send from are settings of the kind; a server
    // that knows its stations by address and port (Acorn's Level 3 in BeebEm does) needs them.
    [Test]
    public async Task OurOwnStationAndPort_AreUsed_WhenGiven()
    {
        int ours = FreeUdpPort();
        using FileSourcePanel panel = await OpenAsync(new Dictionary<string, string>
        {
            ["local_net"] = "0",
            ["local_station"] = "101",
            ["local_port"] = ours.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });
        // A user's home starts empty (RetroIO bd58fbb), so write a file and see it listed.
        using (MemoryStream content = new MemoryStream(new byte[] { 0x4F, 0x4B }))
        {
            await panel.CreateFileAsync("OWNPORT", content);
        }

        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Contain("OWNPORT"), "logged in, wrote and listed from our own port");
        await panel.DeleteAsync(Find(panel, "OWNPORT"));
    }

    private async Task<FileSourcePanel> OpenAsync(Dictionary<string, string>? more = null)
    {
        IFileSourceKind kind = new FileSourceConnections().Find("econet")!;
        Dictionary<string, string> values = new()
        {
            ["host"] = "127.0.0.1",
            ["port"] = _port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["user"] = "SYST",
            ["password"] = string.Empty,

            // The port we send from. Left out, RetroIO uses a fixed one (50000), and this test then
            // depends on that port being free on the machine running it: on a Windows machine that
            // reserves it (netsh interface ipv4 show excludedportrange protocol=udp) the bind is
            // refused with "forbidden by its access permissions", as on a GitHub runner on
            // 2026-12-20. A test that gives its own port below overrides this one.
            ["local_port"] = FreeUdpPort().ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        if (more != null)
        {
            foreach (KeyValuePair<string, string> pair in more)
                values[pair.Key] = pair.Value;
        }

        Assert.That(FileSourceConnections.Check(kind, values), Is.Null);
        return await FileSourceConnections.OpenAsync(kind, values, _log);
    }

    // Keeps every line the connection logs, with its error, in order.
    private sealed class ConnectionLog : RetroCommander.Core.Logging.IRetroCommanderLogger
    {
        private readonly List<string> _lines = new();

        public void Clear()
        {
            lock (_lines)
                _lines.Clear();
        }

        public string Text()
        {
            lock (_lines)
                return string.Join(Environment.NewLine, _lines);
        }

        public void Log(RetroCommander.Core.Logging.LogLevel level, string message, Exception? ex = null)
        {
            lock (_lines)
                _lines.Add(DateTime.Now.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture) + " " + level + " " + message + (ex == null ? string.Empty : Environment.NewLine + ex));
        }

        public void LogTrace(string message) => Log(RetroCommander.Core.Logging.LogLevel.Trace, message);

        public void LogDebug(string message) => Log(RetroCommander.Core.Logging.LogLevel.Debug, message);

        public void LogInfo(string message) => Log(RetroCommander.Core.Logging.LogLevel.Info, message);

        public void LogWarning(string message, Exception? ex = null) => Log(RetroCommander.Core.Logging.LogLevel.Warning, message, ex);

        public void LogError(string message, Exception? ex = null) => Log(RetroCommander.Core.Logging.LogLevel.Error, message, ex);

        public void LogCritical(string message, Exception? ex = null) => Log(RetroCommander.Core.Logging.LogLevel.Critical, message, ex);

        public void LogOperation(string operation, string details, RetroCommander.Core.Logging.LogLevel level = RetroCommander.Core.Logging.LogLevel.Info) => Log(level, operation + ": " + details);

        public void LogFileOperation(string operation, string filePath, RetroCommander.Core.Logging.LogLevel level = RetroCommander.Core.Logging.LogLevel.Info) => Log(level, operation + ": " + filePath);

        public void LogTransfer(string source, string destination, long bytesTransferred, bool success) => Log(RetroCommander.Core.Logging.LogLevel.Info, source + " -> " + destination + ": " + bytesTransferred + " bytes, " + (success ? "done" : "failed"));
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

/// <summary>
/// Acorn's own Level 3 file server, run in the BeebEm emulator on this computer, works in a panel:
/// folders are told from small files, and files are written, read, renamed and deleted.
/// </summary>
/// <remarks>
/// <para><b>What it needs, and why it is explicit</b></para>
/// It runs only when asked for by name: BeebEm 4.19 with the Level 3 server running as station
/// 0.254 at 127.0.0.1:32768, set up as RetroIO's docs say (docfx/econet/level3-beebem-setup.md in
/// the RetroIO repository). BeebEm knows stations by address and port from its AUNMap, so this
/// test is station 0.101 sending from UDP port 10101. It logs in as SYST with no password.
/// <para><b>Small files only</b></para>
/// BeebEm 4.19 crashes when a 300-byte file is saved to it, so every file here is short.
/// </remarks>
[TestFixture]
[Explicit("needs Acorn's Level 3 file server running in BeebEm at 127.0.0.1:32768, with 0.101 = 127.0.0.1:10101 in its AUNMap")]
[Category("NeedsRealAcornServer")]
public class EconetLevel3Tests
{
    [Test]
    public async Task AcornsLevel3Server_WorksInAPanel()
    {
        IFileSourceKind kind = new FileSourceConnections().Find("econet")!;
        Dictionary<string, string> values = new()
        {
            ["host"] = "127.0.0.1",
            ["port"] = "32768",
            ["user"] = "SYST",
            ["password"] = string.Empty,
            ["local_net"] = "0",
            ["local_station"] = "101",
            ["local_port"] = "10101",
        };
        Assert.That(FileSourceConnections.Check(kind, values), Is.Null);
        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, values);

        string folder = "RCD" + (Environment.ProcessId % 100000).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await panel.CreateDirectoryAsync(folder);
        await panel.RefreshAsync();
        string top = panel.CurrentPath;
        await panel.NavigateIntoAsync(Find(panel, folder));
        try
        {
            await panel.CreateDirectoryAsync("D");
            using (MemoryStream two = new MemoryStream(new byte[] { 0x41, 0x42 }))
            {
                await panel.CreateFileAsync("F", two);
            }

            using (MemoryStream content = new MemoryStream(Encoding.ASCII.GetBytes("Hello Level 3")))
            {
                await panel.CreateFileAsync("HELLO", content);
            }

            await panel.RefreshAsync();
            Assert.That(Find(panel, "D").IsDirectory, Is.True, "a folder is listed as a folder");
            Assert.That(Find(panel, "F").IsDirectory, Is.False, "a 2-byte file is listed as a file");
            Assert.That(Find(panel, "F").Size, Is.EqualTo(2));

            using (Stream s = await Find(panel, "HELLO").OpenReadAsync())
            using (StreamReader r = new StreamReader(s))
            {
                Assert.That(await r.ReadToEndAsync(), Is.EqualTo("Hello Level 3"));
            }

            await panel.RenameAsync(Find(panel, "HELLO"), "RENAMED");
            await panel.RefreshAsync();
            Assert.That(Find(panel, "RENAMED").IsDirectory, Is.False);

            // Level 3 locks every new folder: a locked one cannot be deleted until it is unlocked,
            // which goes through the same call the properties window uses.
            Assert.ThrowsAsync<RetroIO.Storage.Core.FileSources.FileSourceException>(() => panel.DeleteAsync(Find(panel, "D")), "a locked folder is not deleted");
        }
        finally
        {
            await panel.RefreshAsync();
            List<IFileSystemEntry> inside = new List<IFileSystemEntry>(panel.Entries);
            for (int i = 0; i < inside.Count; i++)
            {
                if (inside[i].Name != "..")
                    await UnlockAndDeleteAsync(panel, inside[i]);
            }

            await panel.NavigateAsync(top);
            await panel.RefreshAsync();
            await UnlockAndDeleteAsync(panel, Find(panel, folder));
            await panel.RefreshAsync();
            Assert.That(Names(panel), Does.Not.Contain(folder), "the test's folder is gone again");
        }
    }

    // Unlocks an entry (econet.locked, RetroIO's Econet property, sent as *ACCESS) and deletes it.
    private static async Task UnlockAndDeleteAsync(FileSourcePanel panel, IFileSystemEntry entry)
    {
        await FileProperties.ChangeAsync(panel.Source, entry.FullPath, new Dictionary<string, string> { ["econet.locked"] = "false" });
        await panel.DeleteAsync(entry);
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
