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

namespace RetroCommander.Core.Tests;

/// <summary>
/// The list of this computer's disks holds disks, each once, with a name that tells them apart.
/// </summary>
[TestFixture]
public class HostDisksTests
{
    [TestCase("/", true)]
    [TestCase("/home", true)]
    [TestCase("/mnt/data", true)]
    [TestCase("/media/user/STICK", true)]
    [TestCase("/run/media/user/STICK", true)]
    [TestCase("/snapshots", true, Description = "only starts with the same letters as /snap")]
    [TestCase(@"C:\", true)]
    [TestCase("/snap/firefox/8763", false)]
    [TestCase("/sys/firmware/efi/efivars", false)]
    [TestCase("/proc/sys/fs/binfmt_misc", false)]
    [TestCase("/run/snapd/ns/discord.mnt", false)]
    [TestCase("/dev/shm", false)]
    [TestCase("/boot/efi", false)]
    public void TheSystemsOwnPlaces_AreNotDisks(string path, bool shown)
    {
        Assert.That(HostDisks.IsForTheUser(path), Is.EqualTo(shown));
    }

    [TestCase("/", "/")]
    [TestCase("/mnt/data", "data")]
    [TestCase("/mnt/data/", "data")]
    [TestCase(@"C:\", "C:")]
    public void EachDisk_HasItsOwnName(string path, string name)
    {
        Assert.That(HostDisks.NameOf(path), Is.EqualTo(name));
    }

    [Test]
    public void TheDisksOfThisComputer_AreFoundOnce()
    {
        List<string> disks = HostDisks.Find();

        Assert.That(disks, Is.Unique);
        Assert.That(disks, Has.None.StartsWith("/snap/").And.None.StartsWith("/sys/").And.None.StartsWith("/run/snapd"));
        for (int i = 0; i < disks.Count; i++)
            Assert.That(Directory.Exists(disks[i]), Is.True, disks[i]);
    }
}
