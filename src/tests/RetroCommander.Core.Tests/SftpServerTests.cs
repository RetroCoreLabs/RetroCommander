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
using RetroCommander.Core.Operations;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Tests;

/// <summary>
/// An SFTP server opened through RetroIO's kind works in a panel: list, read, write, rename,
/// delete and folders, against a real Linux SSH server on the local network.
/// </summary>
/// <remarks>
/// <para><b>What it needs, and why it is explicit</b></para>
/// It runs only when asked for by name, since it needs a real server and a real login:
///  - the Linux test machine on the network (192.168.1.239), with its user test1;
///  - test1's password in the environment variable RETROCOMMANDER_SFTP_PASSWORD; the password
///    is never written to a file.
/// When asked for and any of that is missing, it fails and says what; it never skips.
/// <para><b>The host key</b></para>
/// The server's ED25519 key fingerprint is pinned below, so the key check is real and nothing is
/// saved to the user's known-hosts file. A new key on that machine makes the test fail.
/// <para><b>Where it writes</b></para>
/// A new folder in test1's home folder, made and removed through the panel itself.
/// </remarks>
[TestFixture]
[Explicit("needs the Linux test machine 192.168.1.239 and test1's password in RETROCOMMANDER_SFTP_PASSWORD")]
[Category("RealNetwork")]
public class SftpServerTests
{
    private const string Host = "192.168.1.239";
    private const string User = "test1";
    private const string PasswordVariable = "RETROCOMMANDER_SFTP_PASSWORD";

    // From ssh-keyscan -t ed25519 192.168.1.239, read with ssh-keygen -l (2026-11-30).
    private const string HostKey = "SHA256:Q1otyP3iy0gZ0cp0Lz6nv0gwbsRD9eBCbraJpPETrWQ";

    [Test]
    public async Task AnSftpServer_WorksInAPanel_ListReadWriteRenameDelete()
    {
        string? password = Environment.GetEnvironmentVariable(PasswordVariable);
        if (string.IsNullOrEmpty(password))
            Assert.Fail("set " + PasswordVariable + " to the password of " + User + " on " + Host);

        IFileSourceKind sftp = new FileSourceConnections().Find("sftp")!;
        Dictionary<string, string> values = new()
        {
            ["host"] = Host,
            ["user"] = User,
            ["password"] = password!,
            ["host_key_check"] = "strict",
            ["host_key"] = HostKey,
        };
        Assert.That(FileSourceConnections.Check(sftp, values), Is.Null);

        using FileSourcePanel panel = await FileSourceConnections.OpenAsync(sftp, values);
        Assert.That(panel.IsRemote, Is.True);

        // With no folder given the source starts at "/", where test1 may not write; its home is
        // /home/test1, which the listing of /home has to show before the test goes there.
        Assert.That(panel.CurrentPath, Is.EqualTo("/"));
        await panel.NavigateIntoAsync(Find(panel, "home"));
        await panel.NavigateIntoAsync(Find(panel, User));

        // A folder of the test's own, so nothing else in the home folder is touched.
        string folder = "retrocommander-test-" + Environment.ProcessId;
        IFileSystemEntry made = await panel.CreateDirectoryAsync(folder);
        try
        {
            await panel.RefreshAsync();
            await panel.NavigateIntoAsync(Find(panel, folder));
            Assert.That(panel.CurrentPath, Does.EndWith("/" + folder));

            using (MemoryStream content = new MemoryStream(Encoding.ASCII.GetBytes("Hello SFTP")))
            {
                await panel.CreateFileAsync("hello.txt", content);
            }

            await panel.CreateDirectoryAsync("sub");
            await panel.RefreshAsync();
            Assert.That(Names(panel), Does.Contain("hello.txt").And.Contain("sub"));

            using (Stream s = await Find(panel, "hello.txt").OpenReadAsync())
            using (StreamReader r = new StreamReader(s))
            {
                Assert.That(await r.ReadToEndAsync(), Is.EqualTo("Hello SFTP"), "the bytes came back from the server");
            }

            await panel.RenameAsync(Find(panel, "hello.txt"), "renamed.txt");
            await panel.RefreshAsync();
            Assert.That(Names(panel), Does.Contain("renamed.txt").And.Not.Contain("hello.txt"));

            await panel.DeleteAsync(Find(panel, "renamed.txt"));
            await panel.RefreshAsync();
            Assert.That(Names(panel), Does.Not.Contain("renamed.txt"));

            await panel.NavigateIntoAsync(Find(panel, "sub"));
            Assert.That(panel.CurrentPath, Does.EndWith("/" + folder + "/sub"));
            await panel.NavigateUpAsync();
            await panel.DeleteAsync(Find(panel, "sub"));
            await panel.NavigateUpAsync();
        }
        finally
        {
            await panel.RefreshAsync();
            for (int i = 0; i < panel.Entries.Count; i++)
            {
                if (panel.Entries[i].Name == folder)
                    await panel.DeleteAsync(panel.Entries[i]);
            }
        }

        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain(folder), "the test's folder is gone again");
        Assert.That(made, Is.Not.Null);
    }

    [Test]
    public async Task FilesCopy_BothWays_BetweenTheServerAndThisComputer_AndBetweenTwoServerPanels()
    {
        string local = Path.Combine(Path.GetTempPath(), "retrocommander-sftp-copy-" + Environment.ProcessId);
        Directory.CreateDirectory(local);
        string folder = "retrocommander-copy-" + Environment.ProcessId;
        byte[] bytes = new byte[200_000];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)(i * 7);
        File.WriteAllBytes(Path.Combine(local, "out.bin"), bytes);

        SmartFileOperations copy = new SmartFileOperations();
        using FileSourcePanel server = await OpenHomeAsync();
        using FileSourcePanel second = await OpenHomeAsync();
        try
        {
            await server.CreateDirectoryAsync(folder);
            await server.NavigateIntoAsync(Find(server, folder));
            await server.CreateDirectoryAsync("b");
            await server.RefreshAsync();

            // This computer to the server.
            NativeFileSystemPanel here = new NativeFileSystemPanel("local", local);
            await here.RefreshAsync();
            CopyResult up = await copy.CopyAsync(Find(here, "out.bin"), server);
            Assert.That(up.Success, Is.True, up.ErrorMessage);
            await server.RefreshAsync();
            Assert.That(Find(server, "out.bin").Size, Is.EqualTo(bytes.Length));

            // The server to the other server panel, in another folder there.
            // Listed when it was opened, before the folder was made.
            await second.RefreshAsync();
            await second.NavigateIntoAsync(Find(second, folder));
            await second.NavigateIntoAsync(Find(second, "b"));
            CopyResult across = await copy.CopyAsync(Find(server, "out.bin"), second);
            Assert.That(across.Success, Is.True, across.ErrorMessage);
            await second.RefreshAsync();

            // And back to this computer, under another name, byte for byte.
            File.Delete(Path.Combine(local, "out.bin"));
            await here.RefreshAsync();
            CopyResult down = await copy.CopyAsync(Find(second, "out.bin"), here);
            Assert.That(down.Success, Is.True, down.ErrorMessage);
            Assert.That(File.ReadAllBytes(Path.Combine(local, "out.bin")), Is.EqualTo(bytes), "the file came back unchanged through both server panels");
        }
        finally
        {
            Directory.Delete(local, recursive: true);
            await RemoveAsync(server, folder);
        }
    }

    private static async Task<FileSourcePanel> OpenHomeAsync()
    {
        string? password = Environment.GetEnvironmentVariable(PasswordVariable);
        if (string.IsNullOrEmpty(password))
            Assert.Fail("set " + PasswordVariable + " to the password of " + User + " on " + Host);

        IFileSourceKind sftp = new FileSourceConnections().Find("sftp")!;
        Dictionary<string, string> values = new()
        {
            ["host"] = Host,
            ["user"] = User,
            ["password"] = password!,
            ["host_key_check"] = "strict",
            ["host_key"] = HostKey,
            ["path"] = "/home/" + User,
        };
        return await FileSourceConnections.OpenAsync(sftp, values);
    }

    // Removes the test's folder in the home folder and everything in it, through the panel.
    private static async Task RemoveAsync(FileSourcePanel panel, string folder)
    {
        await panel.NavigateAsync("/");
        IFileSystemEntry? top = null;
        for (int i = 0; i < panel.Entries.Count; i++)
        {
            if (panel.Entries[i].Name == folder)
                top = panel.Entries[i];
        }

        if (top != null)
            await RemoveTreeAsync(panel, top);
    }

    private static async Task RemoveTreeAsync(FileSourcePanel panel, IFileSystemEntry folder)
    {
        string back = panel.CurrentPath;
        await panel.NavigateIntoAsync(folder);
        List<IFileSystemEntry> inside = new List<IFileSystemEntry>(panel.Entries);
        for (int i = 0; i < inside.Count; i++)
        {
            if (inside[i].IsDirectory)
                await RemoveTreeAsync(panel, inside[i]);
            else
                await panel.DeleteAsync(inside[i]);
        }

        await panel.NavigateAsync(back);
        await panel.DeleteAsync(folder);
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
