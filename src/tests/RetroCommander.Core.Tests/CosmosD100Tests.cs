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
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Tests;

/// <summary>
/// The COSMOS kind, used through RetroCommander's general parts only, against a real SINTRAN
/// machine: D100 run by RetroCore, reached over its HDLC line.
/// </summary>
/// <remarks>
/// <para><b>What it needs, and why it is explicit</b></para>
/// Since 2026-12-09 (Ronny) the D100 used is this repository's own copy, never the real D100 (whose line 2 is
/// TCP 10362): PLAN.md says how it is made, on port block 20600. The two Ethernet tests below still need a hub
/// or a network setup of their own; the copy has its Ethernet line switched off, so ask the retroserver session
/// for a private hub port before running them.
/// It runs only when asked for by name: D100 must be running (its HDLC line 2 listens on TCP 20662
/// on this computer; that is this repository's own copy of D100, never the real one, see PLAN.md) and must know our system number 19999. When asked for and D100 is not there,
/// it fails; it never skips.
/// <para><b>What it proves</b></para>
/// Every step goes through what any kind would use: the shared settings kept in a store (in the
/// test's own folder, never the user's), the Open path of <see cref="FileSourceConnections"/>, a
/// panel, and <see cref="FolderLogin"/>. Only the kind's id, "cosmos", is named.
/// </remarks>
[TestFixture]
[Explicit("needs D100 running in RetroCore, HDLC line 2 on TCP 20662")]
[Category("RealNetwork")]
public class CosmosD100Tests
{
    private string _dir = null!;

    [SetUp]
    public void MakeFolder()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retrocommander-cosmos-" + Environment.ProcessId);
        Directory.CreateDirectory(_dir);
    }

    [TearDown]
    public void RemoveFolder()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Test]
    public async Task D100_ListsWritesReadsDeletes_AndARefusedLoginIsAskedAgain()
    {
        FileSourceConnections connections = new FileSourceConnections();
        IFileSourceKind? kind = connections.Find("cosmos");
        Assert.That(kind, Is.Not.Null, "RetroIO offers COSMOS");
        Assert.That(kind, Is.InstanceOf<ISharedSettingsKind>(), "its link is a shared setting");

        // The link keeps a small state file (a message count per machine); by default in the
        // user's application data. The test keeps it in its own folder, through RetroIO's general
        // IStatefulKind, so no COSMOS type is named.
        Assert.That(kind, Is.InstanceOf<IStatefulKind>(), "the kind keeps state, and says so");
        ((IStatefulKind)kind!).StateFolder = Path.Combine(_dir, "cosmos-state");

        // The link, kept as the settings window keeps it.
        SharedSettingsStore store = new SharedSettingsStore(Path.Combine(_dir, "shared-settings.json"));
        Assert.That(store.Apply(kind!), Is.Not.Null, "with nothing kept, the link is not good yet");
        store.Set(kind!.Id, new Dictionary<string, string>
        {
            ["system"] = "19999",
            ["link"] = "hdlc",
            ["hdlc_mode"] = ((ISharedSettingsKind)kind).SharedSettingsOptions[FindIndex((ISharedSettingsKind)kind, "hdlc_mode")].Default,
            ["hdlc_host"] = "127.0.0.1",
            ["hdlc_port"] = "20662",
        });
        Assert.That(store.Apply(kind), Is.Null);

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, new Dictionary<string, string>());
        Assert.That(Names(panel), Does.Contain("D100"), "the machines are the top level");
        Assert.That(FolderLogin.FolderFor(panel, "/"), Is.Null, "no login covers the top level");

        await panel.NavigateIntoAsync(Find(panel, "D100"));
        Assert.That(panel.CurrentPath, Is.EqualTo("/D100"));
        Assert.That(FolderLogin.FolderFor(panel, "/D100"), Is.EqualTo("/D100"));
        Assert.That(FolderLogin.UserFor(panel, "/D100"), Is.EqualTo("SYSTEM"));

        // A file written, listed, read back and deleted. SINTRAN keeps NAME:TYPE.
        byte[] bytes = new byte[1500];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)('A' + (i % 26));
        using (MemoryStream content = new MemoryStream(bytes))
        {
            await panel.CreateFileAsync("RCTEST:DATA", content);
        }

        await panel.RefreshAsync();
        IFileSystemEntry written = Find(panel, "RCTEST:DATA");
        using (Stream s = await written.OpenReadAsync())
        using (MemoryStream back = new MemoryStream())
        {
            await s.CopyToAsync(back);
            Assert.That(back.ToArray(), Is.EqualTo(bytes));
        }

        await panel.DeleteAsync(written);
        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain("RCTEST:DATA"));

        // A wrong password: the next listing is refused as a login, and the panel stays where it was.
        await panel.NavigateUpAsync();
        Assert.That(await FolderLogin.LogInAsync(panel, "/D100", "SYSTEM", "NOT-THE-PASSWORD"), Is.True);
        FileSourceException? refused = null;
        try
        {
            await panel.NavigateIntoAsync(Find(panel, "D100"));
        }
        catch (FileSourceException ex)
        {
            refused = ex;
        }

        Assert.That(refused, Is.Not.Null, "a wrong password is refused");
        Assert.That(refused!.Error, Is.EqualTo(FileSourceError.LoginRefused), refused.Message);
        Assert.That(panel.CurrentPath, Is.EqualTo("/"), "a refused folder leaves the panel where it was");
        Assert.That(Names(panel), Does.Contain("D100"));

        // Logged in again as SYSTEM with no password, the machine opens.
        Assert.That(await FolderLogin.LogInAsync(panel, "/D100", "SYSTEM", null), Is.True);
        await panel.NavigateIntoAsync(Find(panel, "D100"));
        Assert.That(panel.CurrentPath, Is.EqualTo("/D100"));
    }

    /// <summary>
    /// The same machine over Ethernet on TCP: through the hub on 127.0.0.1:5010 that D100's Ethernet
    /// card dials (RetroServer runs it), as system 19999, with D100 (system 100) as the nearest machine.
    /// </summary>
    [Test]
    public async Task D100_OverEthernetOnTcp_ListsWritesReadsDeletes()
    {
        FileSourceConnections connections = new FileSourceConnections();
        IFileSourceKind kind = connections.Find("cosmos")!;
        ((IStatefulKind)kind).StateFolder = Path.Combine(_dir, "cosmos-state");
        ISharedSettingsKind shared = (ISharedSettingsKind)kind;
        Dictionary<string, string> link = new Dictionary<string, string>
        {
            ["system"] = "19999",
            ["link"] = "ethernet",
            ["ethernet_mode"] = "tcp_connect",
            ["ethernet_host"] = "127.0.0.1",
            ["ethernet_port"] = "5010",
            ["peer_system"] = "100",
        };
        Assert.That(shared.CheckSharedSettings(link), Is.Null);
        shared.ApplySharedSettings(link);

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, new Dictionary<string, string>());
        Assert.That(Names(panel), Does.Contain("D100"), "the machines are the top level");
        await panel.NavigateIntoAsync(Find(panel, "D100"));
        Assert.That(panel.CurrentPath, Is.EqualTo("/D100"));
        TestContext.Progress.WriteLine("D100 lists: " + string.Join(", ", Names(panel)));

        byte[] bytes = new byte[1500];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)('Z' - (i % 26));
        using (MemoryStream content = new MemoryStream(bytes))
        {
            await panel.CreateFileAsync("RCETH:DATA", content);
        }

        await panel.RefreshAsync();
        IFileSystemEntry written = Find(panel, "RCETH:DATA");
        using (Stream s = await written.OpenReadAsync())
        using (MemoryStream back = new MemoryStream())
        {
            await s.CopyToAsync(back);
            Assert.That(back.ToArray(), Is.EqualTo(bytes));
        }

        await panel.DeleteAsync(written);
        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain("RCETH:DATA"));
    }

    /// <summary>
    /// The same machine over Ethernet on UDP multicast: D100's card set to <c>--net=udp</c> in its
    /// RetroCore.ini, the group and port left at the kind's own defaults, as system 19999 with D100
    /// (system 100) as the nearest machine.
    /// </summary>
    [Test]
    public async Task D100_OverEthernetOnUdp_ListsWritesReadsDeletes()
    {
        FileSourceConnections connections = new FileSourceConnections();
        IFileSourceKind kind = connections.Find("cosmos")!;
        ((IStatefulKind)kind).StateFolder = Path.Combine(_dir, "cosmos-state");
        ISharedSettingsKind shared = (ISharedSettingsKind)kind;
        Dictionary<string, string> link = new Dictionary<string, string>
        {
            ["system"] = "19999",
            ["link"] = "ethernet",
            ["ethernet_mode"] = "udp",
            ["udp_group"] = shared.SharedSettingsOptions[FindIndex(shared, "udp_group")].Default,
            ["udp_port"] = shared.SharedSettingsOptions[FindIndex(shared, "udp_port")].Default,
            ["peer_system"] = "100",
        };
        Assert.That(shared.CheckSharedSettings(link), Is.Null);
        shared.ApplySharedSettings(link);

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, new Dictionary<string, string>());
        Assert.That(Names(panel), Does.Contain("D100"), "the machines are the top level");
        await panel.NavigateIntoAsync(Find(panel, "D100"));
        Assert.That(panel.CurrentPath, Is.EqualTo("/D100"));

        byte[] bytes = new byte[1500];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)('a' + (i % 26));
        using (MemoryStream content = new MemoryStream(bytes))
        {
            await panel.CreateFileAsync("RCUDP:DATA", content);
        }

        await panel.RefreshAsync();
        IFileSystemEntry written = Find(panel, "RCUDP:DATA");
        using (Stream s = await written.OpenReadAsync())
        using (MemoryStream back = new MemoryStream())
        {
            await s.CopyToAsync(back);
            Assert.That(back.ToArray(), Is.EqualTo(bytes));
        }

        await panel.DeleteAsync(written);
        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain("RCUDP:DATA"));
    }

    /// <summary>
    /// The same machine over Ethernet straight on a network adapter of this computer, through Npcap: the
    /// ND-Loopback adapter (192.168.199.1), with D100's card on it in its RetroCore.ini
    /// (<c>device add ETH 0 --net=select:192.168.199</c>), as system 19999 with D100 (system 100) as the
    /// nearest machine. The adapter is picked from the choices RetroIO lists, by its name, so no
    /// machine-specific adapter id is written here.
    /// </summary>
    [Test]
    public async Task D100_OverEthernetOnANetworkAdapter_ListsWritesReadsDeletes()
    {
        FileSourceConnections connections = new FileSourceConnections();
        IFileSourceKind kind = connections.Find("cosmos")!;
        ((IStatefulKind)kind).StateFolder = Path.Combine(_dir, "cosmos-state");
        ISharedSettingsKind shared = (ISharedSettingsKind)kind;
        OptionDescription adapters = shared.SharedSettingsOptions[FindIndex(shared, "ethernet_adapter")];
        string? adapter = null;
        for (int i = 0; i < adapters.Choices.Count && adapter == null; i++)
        {
            if (adapters.ChoiceLabels[i].Contains("ND-Loopback", StringComparison.Ordinal))
                adapter = adapters.Choices[i];
        }

        Assert.That(adapter, Is.Not.Null, "the ND-Loopback adapter is listed (Npcap installed, adapter present)");
        Dictionary<string, string> link = new Dictionary<string, string>
        {
            ["system"] = "19999",
            ["link"] = "ethernet",
            ["ethernet_mode"] = "adapter",
            ["ethernet_adapter"] = adapter!,
            ["peer_system"] = "100",
        };
        Assert.That(shared.CheckSharedSettings(link), Is.Null);
        shared.ApplySharedSettings(link);

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, new Dictionary<string, string>());
        Assert.That(Names(panel), Does.Contain("D100"), "the machines are the top level");
        await panel.NavigateIntoAsync(Find(panel, "D100"));
        Assert.That(panel.CurrentPath, Is.EqualTo("/D100"));

        byte[] bytes = new byte[1500];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)('0' + (i % 10));
        using (MemoryStream content = new MemoryStream(bytes))
        {
            await panel.CreateFileAsync("RCNIC:DATA", content);
        }

        await panel.RefreshAsync();
        IFileSystemEntry written = Find(panel, "RCNIC:DATA");
        using (Stream s = await written.OpenReadAsync())
        using (MemoryStream back = new MemoryStream())
        {
            await s.CopyToAsync(back);
            Assert.That(back.ToArray(), Is.EqualTo(bytes));
        }

        await panel.DeleteAsync(written);
        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain("RCNIC:DATA"));
    }

    /// <summary>
    /// A file kept in several versions: each version is its own entry, NAME:TYPE;N, and reads on its own.
    /// RCVER:DATA was made on D100 as SYSTEM with @CREATE-FILE RCVER:DATA;3,0, and versions 1 and 3 were
    /// filled with @COPY-FILE from RONNY:TXT (2026-12-05); version 2 was left empty.
    /// </summary>
    [Test]
    public async Task D100_EachVersionOfAFile_IsListedAndReads()
    {
        FileSourceConnections connections = new FileSourceConnections();
        IFileSourceKind kind = connections.Find("cosmos")!;
        ((IStatefulKind)kind).StateFolder = Path.Combine(_dir, "cosmos-state");
        ISharedSettingsKind shared = (ISharedSettingsKind)kind;
        Dictionary<string, string> link = new Dictionary<string, string>
        {
            ["system"] = "19999",
            ["link"] = "hdlc",
            ["hdlc_mode"] = shared.SharedSettingsOptions[FindIndex(shared, "hdlc_mode")].Default,
            ["hdlc_host"] = "127.0.0.1",
            ["hdlc_port"] = "20662",
        };
        Assert.That(shared.CheckSharedSettings(link), Is.Null);
        shared.ApplySharedSettings(link);

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, new Dictionary<string, string>());
        await panel.NavigateIntoAsync(Find(panel, "D100"));
        List<string> names = Names(panel);
        Assert.That(names, Does.Contain("RCVER:DATA;1"));
        Assert.That(names, Does.Contain("RCVER:DATA;2"));
        Assert.That(names, Does.Contain("RCVER:DATA;3"));

        byte[] original = await ReadAll(Find(panel, "RONNY:TXT"));
        Assert.That(original, Is.Not.Empty, "RONNY:TXT has text");
        Assert.That(await ReadAll(Find(panel, "RCVER:DATA;1")), Is.EqualTo(original));
        Assert.That(await ReadAll(Find(panel, "RCVER:DATA;3")), Is.EqualTo(original));

        // Version 2 has no pages on disc; D100 refuses a request for its block 0 with SINTRAN error 18,
        // "No such page", so RetroIO asks for no blocks and it reads as no bytes (RetroIO 0fcbbae).
        Assert.That(await ReadAll(Find(panel, "RCVER:DATA;2")), Is.Empty);
    }

    /// <summary>
    /// An empty file reads as no bytes (BUGS.md B8: RetroIO refused it until RetroIO 9657cbc, because D100
    /// sends a padded block for it). RONNY-R:TXT is empty on D100: its own @COPY-FILE from it answers
    /// SOURCE EMPTY.
    /// </summary>
    [Test]
    public async Task D100_AnEmptyFile_ReadsAsNoBytes()
    {
        FileSourceConnections connections = new FileSourceConnections();
        IFileSourceKind kind = connections.Find("cosmos")!;
        ((IStatefulKind)kind).StateFolder = Path.Combine(_dir, "cosmos-state");
        ISharedSettingsKind shared = (ISharedSettingsKind)kind;
        Dictionary<string, string> link = new Dictionary<string, string>
        {
            ["system"] = "19999",
            ["link"] = "hdlc",
            ["hdlc_mode"] = shared.SharedSettingsOptions[FindIndex(shared, "hdlc_mode")].Default,
            ["hdlc_host"] = "127.0.0.1",
            ["hdlc_port"] = "20662",
        };
        Assert.That(shared.CheckSharedSettings(link), Is.Null);
        shared.ApplySharedSettings(link);

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(kind, new Dictionary<string, string>());
        await panel.NavigateIntoAsync(Find(panel, "D100"));
        Assert.That(await ReadAll(Find(panel, "RONNY-R:TXT")), Is.Empty);
    }

    private static async Task<byte[]> ReadAll(IFileSystemEntry entry)
    {
        using Stream s = await entry.OpenReadAsync();
        using MemoryStream back = new MemoryStream();
        await s.CopyToAsync(back);
        return back.ToArray();
    }

    private static int FindIndex(ISharedSettingsKind kind, string id)
    {
        for (int i = 0; i < kind.SharedSettingsOptions.Count; i++)
        {
            if (kind.SharedSettingsOptions[i].Id == id)
                return i;
        }

        throw new AssertionException("no shared setting '" + id + "'");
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

        throw new AssertionException("'" + name + "' is not listed; listed: " + string.Join(", ", Names(panel)));
    }
}
