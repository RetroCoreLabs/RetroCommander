//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using RetroIO.Protocols.Tnfs.Server;
using RetroIO.Protocols.Tnfs.Server.Handlers;
using RetroIO.Protocols.Tnfs.Server.Transport;
using RetroIO.Server.Core.FileSystem;

namespace RetroCommander.Cli.Tests
{
    /// <summary>
    /// <c>ls</c> on a server asks for each folder once. Run against RetroIO's own TNFS server over TCP on
    /// loopback, counting the folder opens that reach it.
    /// </summary>
    [TestFixture]
    [Category("RealNetwork")]
    public class CliServerListingTests
    {
        // Distinct from the TNFS ports of the other RetroCommander tests.
        private const int Port = 16702;

        // A whole minute, as ls -l shows minutes.
        private static readonly DateTime KnownTime = new DateTime(2026, 12, 20, 20, 31, 0, DateTimeKind.Utc);

        private readonly List<byte> _received = new List<byte>();
        private IHost _host = null!;
        private string _root = null!;

        [OneTimeSetUp]
        public async Task StartServer()
        {
            _root = Path.Combine(Path.GetTempPath(), "retrocommander-cli-ls-" + Environment.ProcessId);
            Directory.CreateDirectory(Path.Combine(_root, "sub"));
            File.WriteAllText(Path.Combine(_root, "top.txt"), "top");
            File.WriteAllText(Path.Combine(_root, "sub", "inner.txt"), "inner");
            File.SetLastWriteTimeUtc(Path.Combine(_root, "top.txt"), KnownTime);
            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((context, services) =>
                {
                    services.AddSingleton<IFileSystemBackend, LocalFileSystemBackend>();
                    services.AddSingleton<SessionManager>(sp => new SessionManager(sp.GetRequiredService<ILogger<SessionManager>>(), TimeSpan.FromMinutes(10), maxSessionsPerIP: 50));
                    services.AddSingleton<SessionCommandHandler>(sp => new SessionCommandHandler(sp.GetRequiredService<SessionManager>(), sp.GetRequiredService<ILogger<SessionCommandHandler>>(), _root, sp.GetRequiredService<IFileSystemBackend>()));
                    services.AddSingleton<DirectoryCommandHandler>(sp => new DirectoryCommandHandler(sp.GetRequiredService<SessionManager>(), sp.GetRequiredService<ILogger<DirectoryCommandHandler>>(), sp.GetRequiredService<IFileSystemBackend>()));
                    services.AddSingleton<FileCommandHandler>(sp => new FileCommandHandler(sp.GetRequiredService<SessionManager>(), sp.GetRequiredService<ILogger<FileCommandHandler>>(), sp.GetRequiredService<IFileSystemBackend>()));
                    services.AddSingleton<ITransport>(sp => new TcpTransport(Port, sp.GetRequiredService<ILogger<TcpTransport>>()));
                    services.AddHostedService<TnfsServerService>();
                    services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
                })
                .Build();
            await _host.StartAsync();

            // Count what reaches the server, by command, next to the server's own handler.
            _host.Services.GetRequiredService<ITransport>().OnMessageReceived += message =>
            {
                lock (_received)
                {
                    _received.Add(message.Header.Command);
                }

                return ValueTask.CompletedTask;
            };
        }

        [OneTimeTearDown]
        public async Task StopServer()
        {
            await _host.StopAsync();
            _host.Dispose();
            Directory.Delete(_root, recursive: true);
        }

        [Test]
        public async Task LsLong_ShowsAServerTime_InLocalTime()
        {
            // TNFS carries seconds from 1970 UTC; the listing shows the computer's local time, as it does for
            // a file on the local disk.
            StringWriter output = new StringWriter();
            StringWriter errors = new StringWriter();
            int code = await new CliApp(output, errors).RunAsync(new[] { "ls", "-l", "tnfs://127.0.0.1:" + Port });
            Assert.That(code, Is.EqualTo(0), errors.ToString());
            string local = TimeZoneInfo.ConvertTimeFromUtc(KnownTime, TimeZoneInfo.Local).ToString("yyyy-MM-dd HH:mm");
            Assert.That(output.ToString(), Does.Contain(local + "  top.txt"), output.ToString());
        }

        [TestCase("", 1, "top.txt")]
        [TestCase("/sub", 2, "inner.txt")]
        public async Task Ls_OpensEachFolderOnce(string path, int opens, string shown)
        {
            lock (_received)
            {
                _received.Clear();
            }

            StringWriter output = new StringWriter();
            StringWriter errors = new StringWriter();
            int code = await new CliApp(output, errors).RunAsync(new[] { "ls", "tnfs://127.0.0.1:" + Port + path });
            Assert.That(code, Is.EqualTo(0), errors.ToString());
            Assert.That(output.ToString(), Does.Contain(shown));

            // A folder is opened with OPENDIRX (0x17) or, on a server without it, OPENDIR (0x10). Opening the
            // server lists its top folder; a folder below is listed once more when ls moves into it.
            int opened = 0;
            lock (_received)
            {
                for (int i = 0; i < _received.Count; i++)
                {
                    if (_received[i] == 0x17 || _received[i] == 0x10)
                    {
                        opened++;
                    }
                }
            }

            Assert.That(opened, Is.EqualTo(opens), "folders opened on the server");
        }
    }
}
