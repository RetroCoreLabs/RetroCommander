//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Tests;

/// <summary>
/// Saved connections: kept under a name, the password left out or kept encrypted, read back.
/// The store lives in the test's own folder, never the user's settings.
/// </summary>
[TestFixture]
public class SavedConnectionStoreTests
{
    private string _dir = null!;

    [SetUp]
    public void MakeFolder()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retrocommander-saved-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TearDown]
    public void RemoveFolder() => Directory.Delete(_dir, recursive: true);

    private string File1 => Path.Combine(_dir, "connections.json");

    private static IFileSourceKind Sftp() => new FileSourceConnections().Find("sftp")!;

    private static Dictionary<string, string> Values() => new()
    {
        ["host"] = "server",
        ["user"] = "test1",
        ["password"] = "very-secret",
    };

    [Test]
    public void WithoutThePassword_ItIsNotInTheFile_AndNotGivenBack()
    {
        new SavedConnectionStore(File1).Save(Sftp(), "Lab box", Values(), keepSecrets: false);

        Assert.That(File.ReadAllText(File1), Does.Not.Contain("very-secret").And.Not.Contain("password"));
        SavedConnection back = new SavedConnectionStore(File1).Find("lab box")!;
        Assert.That(back.KeepsSecrets, Is.False);
        Assert.That(back.Values.ContainsKey("password"), Is.False);
        Assert.That(back.Values["host"], Is.EqualTo("server"));
    }

    [Test]
    public void WithThePassword_ItIsEncryptedInTheFile_AndGivenBack()
    {
        new SavedConnectionStore(File1).Save(Sftp(), "Lab box", Values(), keepSecrets: true);

        Assert.That(File.ReadAllText(File1), Does.Not.Contain("very-secret"), "never as plain text");
        SavedConnection back = new SavedConnectionStore(File1).All()[0];
        Assert.That(back.Values["password"], Is.EqualTo("very-secret"));
    }

    [Test]
    public void WithoutTheKeyFile_AKeptPasswordFailsAndSaysWhat()
    {
        new SavedConnectionStore(File1).Save(Sftp(), "Lab box", Values(), keepSecrets: true);
        File.Delete(Path.ChangeExtension(File1, ".key"));

        InvalidDataException? e = Assert.Throws<InvalidDataException>(() => new SavedConnectionStore(File1).All());
        Assert.That(e!.Message, Does.Contain("Lab box"));
    }

    [Test]
    public void ASameName_Replaces_AndRemoveRemoves()
    {
        SavedConnectionStore store = new SavedConnectionStore(File1);
        store.Save(Sftp(), "Lab box", Values(), keepSecrets: false);
        Dictionary<string, string> changed = Values();
        changed["host"] = "other";
        store.Save(Sftp(), "LAB BOX", changed, keepSecrets: false);

        List<SavedConnection> all = new SavedConnectionStore(File1).All();
        Assert.That(all.Count, Is.EqualTo(1));
        Assert.That(all[0].Values["host"], Is.EqualTo("other"));

        Assert.That(store.Remove("lab box"), Is.True);
        Assert.That(new SavedConnectionStore(File1).All(), Is.Empty);
    }
}
