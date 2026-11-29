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
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Tests;

/// <summary>
/// Which machine a disk belongs to comes from RetroIO's drivers: a blank disk that several
/// machines share is offered with each of them, the choice opens it, and it is remembered.
/// </summary>
[TestFixture]
public class LayoutChooserTests
{
    private string _dir = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _dir = Path.Combine(Path.GetTempPath(), "rc-layout-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_dir, true);
    }

    [Test]
    public void ABlankDiskSeveralMachinesShare_IsOfferedForEach_AndNeedsAChoice()
    {
        string image = Blank("kaypro2");
        List<LayoutOffer> offers = LayoutChooser.Find(image);

        Assert.That(LayoutChooser.FindOffer(offers, "kaypro2"), Is.Not.Null);
        Assert.That(offers.Count, Is.GreaterThan(1), "RetroIO says several machines share this disk");
        Assert.That(LayoutChooser.NeedsChoice(offers), Is.True);
        for (int i = 1; i < offers.Count; i++)
        {
            Assert.That(offers[i].Candidate.Certainty, Is.GreaterThanOrEqualTo(offers[i - 1].Candidate.Certainty), "surest first");
        }
    }

    [Test]
    public async Task TheChosenLayout_OpensTheDisk_AndWritesStay()
    {
        string image = Blank("kaypro2");
        LayoutOffer offer = LayoutChooser.FindOffer(LayoutChooser.Find(image), "kaypro2")!;

        using (DriverAdapterFileSystemPanel panel = LayoutChooser.Open(image, offer.Provider, "kaypro2", null, readOnly: false))
        {
            using MemoryStream data = new MemoryStream(Encoding.ASCII.GetBytes("hi"));
            await panel.CreateFileAsync("HELLO.TXT", data);
        }

        using DriverAdapterFileSystemPanel again = LayoutChooser.Open(image, offer.Provider, "kaypro2", null, readOnly: true);
        await again.RefreshAsync();
        Assert.That(again.Entries, Has.Count.EqualTo(1));
        Assert.That(again.Entries[0].Name, Does.Contain("HELLO"));
    }

    [Test]
    public void AnUnknownLayout_IsRefusedByRetroIO()
    {
        string image = Blank("kaypro2");
        LayoutOffer offer = LayoutChooser.Find(image)[0];
        Assert.That(() => LayoutChooser.Open(image, offer.Provider, "no-such-layout", null, readOnly: true), Throws.InstanceOf<ArgumentException>());
        Assert.That(() => File.Delete(image), Throws.Nothing, "a refused open leaves the file closed");
    }

    [Test]
    public void TheChoice_IsRemembered_PerImage()
    {
        string file = Path.Combine(_dir, "memory", "layouts.json");
        string image = Path.Combine(_dir, "a.img");
        new LayoutMemory(file).Set(image, new RememberedLayout { FileSystemType = "CPM", LayoutId = "osborne1" });

        RememberedLayout? back = new LayoutMemory(file).Get(Path.Combine(_dir, ".", "a.img"));
        Assert.That(back, Is.Not.Null);
        Assert.That(back!.LayoutId, Is.EqualTo("osborne1"));
        Assert.That(new LayoutMemory(file).Get(Path.Combine(_dir, "b.img")), Is.Null);
    }

    private string Blank(string layoutId)
    {
        BlankImageChoice? choice = null;
        BlankImageChoice[] all = BlankImageCatalogue.List();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Layout.Id == layoutId)
                choice = all[i];
        }

        Assert.That(choice, Is.Not.Null, "RetroIO offers no blank disk " + layoutId);
        BlankImageChoice found = choice!;
        string path = Path.Combine(_dir, layoutId + found.Layout.Extension);
        BlankImageCatalogue.Create(found, new Dictionary<string, string>(), path);
        return path;
    }
}
