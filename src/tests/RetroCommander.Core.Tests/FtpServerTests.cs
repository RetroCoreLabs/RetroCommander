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
/// FTP and FTPS servers opened through RetroIO's kinds work in a panel: list, read, write, rename,
/// delete, folders, and a copy to the server and back, against a real FTP server on the network.
/// </summary>
/// <remarks>
/// <para><b>What it needs, and why it is explicit</b></para>
/// It runs only when asked for by name, since it needs a real server and a real login:
///  - a Linux machine with an FTP server on port 21 that offers TLS on the same port (AUTH TLS,
///    which is what RetroIO's FTPS kind asks for), named in RETROCOMMANDER_SFTP_HOST;
///  - a user on it, in RETROCOMMANDER_SFTP_USER, whose home folder is /home/ and the user's name;
///  - that user's password in RETROCOMMANDER_SFTP_PASSWORD, which is never written to a file.
/// They are the same environment variables as the SFTP test's.
/// When asked for and any of that is missing, it fails and says what; it never skips.
/// <para><b>The certificate</b></para>
/// The machine's FTPS certificate is its own (self-signed), which no computer trusts, so the FTPS
/// case turns on RetroIO's "Accept any certificate" setting. The connection is still encrypted;
/// the server is not proved to be who it says. RetroIO has no way yet to pin one certificate.
/// <para><b>Where it writes</b></para>
/// A new folder in that user's home folder, made and removed through the panel itself.
/// </remarks>
[TestFixture]
[Explicit("needs an FTP server; set RETROCOMMANDER_SFTP_HOST, _USER and _PASSWORD")]
[Category("RealNetwork")]
public class FtpServerTests
{
    private static string Host => ServerTestSetting.Get("RETROCOMMANDER_SFTP_HOST");
    private static string User => ServerTestSetting.Get("RETROCOMMANDER_SFTP_USER");
    private const string PasswordVariable = "RETROCOMMANDER_SFTP_PASSWORD";

    [TestCase("ftp")]
    [TestCase("ftps")]
    public async Task AServer_WorksInAPanel_AndAFileCopiesThereAndBack(string kindId)
    {
        string folder = "retrocommander-" + kindId + "-" + Environment.ProcessId;
        string local = Path.Combine(Path.GetTempPath(), "retrocommander-" + kindId + "-copy-" + Environment.ProcessId);
        Directory.CreateDirectory(local);
        byte[] bytes = new byte[200_000];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)(i * 7);
        File.WriteAllBytes(Path.Combine(local, "out.bin"), bytes);

        using FileSourcePanel panel = await OpenHomeAsync(kindId);
        Assert.That(panel.IsRemote, Is.True);
        Assert.That(panel.FileSystemType, Is.EqualTo(kindId));
        try
        {
            await panel.CreateDirectoryAsync(folder);
            await panel.RefreshAsync();
            await panel.NavigateIntoAsync(Find(panel, folder));
            Assert.That(panel.CurrentPath, Does.EndWith("/" + folder));

            using (MemoryStream content = new MemoryStream(Encoding.ASCII.GetBytes("Hello " + kindId)))
            {
                await panel.CreateFileAsync("hello.txt", content);
            }

            await panel.CreateDirectoryAsync("sub");
            await panel.RefreshAsync();
            Assert.That(Names(panel), Does.Contain("hello.txt").And.Contain("sub"));

            using (Stream s = await Find(panel, "hello.txt").OpenReadAsync())
            using (StreamReader r = new StreamReader(s))
            {
                Assert.That(await r.ReadToEndAsync(), Is.EqualTo("Hello " + kindId), "the bytes came back from the server");
            }

            await panel.RenameAsync(Find(panel, "hello.txt"), "renamed.txt");
            await panel.RefreshAsync();
            Assert.That(Names(panel), Does.Contain("renamed.txt").And.Not.Contain("hello.txt"));
            await panel.DeleteAsync(Find(panel, "renamed.txt"));
            await panel.RefreshAsync();
            Assert.That(Names(panel), Does.Not.Contain("renamed.txt"));

            // This computer to the server and back, byte for byte.
            SmartFileOperations copy = new SmartFileOperations();
            NativeFileSystemPanel here = new NativeFileSystemPanel("local", local);
            await here.RefreshAsync();
            CopyResult up = await copy.CopyAsync(Find(here, "out.bin"), panel);
            Assert.That(up.Success, Is.True, up.ErrorMessage);
            await panel.RefreshAsync();
            Assert.That(Find(panel, "out.bin").Size, Is.EqualTo(bytes.Length));

            File.Delete(Path.Combine(local, "out.bin"));
            await here.RefreshAsync();
            CopyResult down = await copy.CopyAsync(Find(panel, "out.bin"), here);
            Assert.That(down.Success, Is.True, down.ErrorMessage);
            Assert.That(File.ReadAllBytes(Path.Combine(local, "out.bin")), Is.EqualTo(bytes), "the file came back unchanged");
        }
        finally
        {
            Directory.Delete(local, recursive: true);
            await RemoveAsync(panel, folder);
        }

        await panel.RefreshAsync();
        Assert.That(Names(panel), Does.Not.Contain(folder), "the test's folder is gone again");
    }

    private static async Task<FileSourcePanel> OpenHomeAsync(string kindId)
    {
        string? password = Environment.GetEnvironmentVariable(PasswordVariable);
        if (string.IsNullOrEmpty(password))
            Assert.Fail("set " + PasswordVariable + " to the password of " + User + " on " + Host);

        IFileSourceKind kind = new FileSourceConnections().Find(kindId)!;
        Dictionary<string, string> values = new()
        {
            ["host"] = Host,
            ["user"] = User,
            ["password"] = password!,
            ["path"] = "/home/" + User,
        };
        if (kindId == "ftps")
            values["allow_invalid_certificate"] = "true";

        Assert.That(FileSourceConnections.Check(kind, values), Is.Null);
        return await FileSourceConnections.OpenAsync(kind, values);
    }

    // Removes the test's folder and everything in it, through the panel.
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

        // If opening the folder did not move the panel, going on would remove the same folder
        // again and again; stop and say so instead.
        if (panel.CurrentPath == back)
            throw new AssertionException("could not open " + folder.Name + " to empty it; the panel stayed at " + back);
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
