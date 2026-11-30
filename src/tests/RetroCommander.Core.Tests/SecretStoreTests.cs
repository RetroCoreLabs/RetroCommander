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
/// A kept password goes to the computer's safe store when there is one: the list then holds only
/// its key, and removing or re-saving the connection removes it there. Tested with a stand-in
/// store; the real Windows Credential Manager has its own explicit test below.
/// </summary>
[TestFixture]
public class SecretStoreTests
{
    private string _dir = null!;

    [SetUp]
    public void MakeFolder()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retrocommander-secrets-" + Guid.NewGuid().ToString("N"));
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
    public void AKeptPassword_GoesToTheStore_AndTheListHoldsNoSecretAndNoKeyFile()
    {
        FakeStore store = new FakeStore();
        SavedConnectionStore saved = new SavedConnectionStore(File1, store);
        Assert.That(saved.SecretPlace, Is.EqualTo("stand-in store"));

        saved.Save(Sftp(), "Lab box", Values(), keepSecrets: true);

        Assert.That(store.Kept.Count, Is.EqualTo(1));
        Assert.That(File.ReadAllText(File1), Does.Not.Contain("very-secret").And.Contain("store:"));
        Assert.That(File.Exists(Path.ChangeExtension(File1, ".key")), Is.False, "no key file when the store took it");
        SavedConnection back = new SavedConnectionStore(File1, store).Find("lab box")!;
        Assert.That(back.Values["password"], Is.EqualTo("very-secret"));
        Assert.That(back.KeepsSecrets, Is.True);
    }

    [Test]
    public void SavingWithoutThePassword_OrRemoving_TakesItOutOfTheStore()
    {
        FakeStore store = new FakeStore();
        SavedConnectionStore saved = new SavedConnectionStore(File1, store);
        saved.Save(Sftp(), "Lab box", Values(), keepSecrets: true);
        saved.Save(Sftp(), "Lab box", Values(), keepSecrets: false);
        Assert.That(store.Kept, Is.Empty, "not kept any more");

        saved.Save(Sftp(), "Lab box", Values(), keepSecrets: true);
        Assert.That(saved.Remove("Lab box"), Is.True);
        Assert.That(store.Kept, Is.Empty, "removed with the connection");
    }

    [Test]
    public void APasswordGoneFromTheStore_IsAskedForAgain()
    {
        FakeStore store = new FakeStore();
        new SavedConnectionStore(File1, store).Save(Sftp(), "Lab box", Values(), keepSecrets: true);
        store.Kept.Clear();

        SavedConnection back = new SavedConnectionStore(File1, store).Find("Lab box")!;
        Assert.That(back.Values.ContainsKey("password"), Is.False);
        Assert.That(back.KeepsSecrets, Is.False, "so the Open window asks for it");
        Assert.That(back.Values["host"], Is.EqualTo("server"));
    }

    [Test]
    public void AStoreThatRefuses_FallsBackToTheEncryptedFile()
    {
        FakeStore store = new FakeStore { Refuses = true };
        new SavedConnectionStore(File1, store).Save(Sftp(), "Lab box", Values(), keepSecrets: true);

        Assert.That(File.ReadAllText(File1), Does.Contain("enc1:").And.Not.Contain("very-secret"));
        Assert.That(new SavedConnectionStore(File1, store).Find("Lab box")!.Values["password"], Is.EqualTo("very-secret"));
    }

    [Test]
    [Explicit("writes one entry to the real Windows Credential Manager of the user running it, and removes it")]
    [Platform("Win")]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public void TheWindowsCredentialManager_KeepsReadsAndRemovesASecret()
    {
        WindowsCredentialStore store = new WindowsCredentialStore();
        string key = "test:" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.That(store.TryWrite(key, "æøå very-secret"), Is.True);
            Assert.That(store.TryRead(key, out string back), Is.True);
            Assert.That(back, Is.EqualTo("æøå very-secret"));
            Assert.That(store.TryWrite(key, "changed"), Is.True);
            Assert.That(store.TryRead(key, out back), Is.True);
            Assert.That(back, Is.EqualTo("changed"));
        }
        finally
        {
            Assert.That(store.Delete(key), Is.True);
        }

        Assert.That(store.TryRead(key, out _), Is.False, "gone");
        Assert.That(store.TryWrite(key, new string('x', 2561)), Is.False, "over the store's 2560-byte limit");
    }

    [Test]
    [Explicit("writes one entry to the real login keychain of the Mac user running it, and removes it; needs a Mac")]
    [Platform("MacOsX")]
    [System.Runtime.Versioning.SupportedOSPlatform("macos")]
    public void TheMacKeychain_KeepsReadsAndRemovesASecret()
    {
        Assert.That(MacKeychainStore.IsLibraryThere(), Is.True, "Security.framework loads");
        MacKeychainStore store = new MacKeychainStore();
        string key = "test:" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.That(store.TryWrite(key, "æøå very-secret"), Is.True);
            Assert.That(store.TryRead(key, out string back), Is.True);
            Assert.That(back, Is.EqualTo("æøå very-secret"));
            Assert.That(store.TryWrite(key, "changed"), Is.True);
            Assert.That(store.TryRead(key, out back), Is.True);
            Assert.That(back, Is.EqualTo("changed"));
        }
        finally
        {
            Assert.That(store.Delete(key), Is.True);
        }

        Assert.That(store.TryRead(key, out _), Is.False, "gone");
    }

    private sealed class FakeStore : ISecretStore
    {
        public Dictionary<string, string> Kept { get; } = new();

        public bool Refuses { get; set; }

        public string Name => "stand-in store";

        public bool TryWrite(string key, string secret)
        {
            if (Refuses)
                return false;
            Kept[key] = secret;
            return true;
        }

        public bool TryRead(string key, out string secret)
        {
            bool found = Kept.TryGetValue(key, out string? s);
            secret = s ?? string.Empty;
            return found;
        }

        public bool Delete(string key) => Kept.Remove(key);
    }
}
