//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using Moq;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Managers;
using RetroCommander.Core.Providers;

namespace RetroCommander.Core.Tests;

/// <summary>
/// A panel a pane stops showing is closed only when nothing else uses it (BUGS.md B5, fixed).
/// </summary>
[TestFixture]
public class PaneCloseTests
{
    private static Mock<IFileSystemPanel> Panel(string id)
    {
        Mock<IFileSystemPanel> m = new();
        m.Setup(p => p.Id).Returns(id);
        m.As<IDisposable>();
        return m;
    }

    [Test]
    public void APanelNoPaneShows_IsClosed()
    {
        PanelManager manager = new PanelManager(new Mock<IVolumeProviderFactory>().Object);
        Mock<IFileSystemPanel> old = Panel("server");
        Assert.That(manager.CloseIfUnused(old.Object, Panel("new").Object, null), Is.True);
        old.As<IDisposable>().Verify(d => d.Dispose(), Times.Once);
    }

    [Test]
    public void APanelStillShownOrMounted_IsKept()
    {
        PanelManager manager = new PanelManager(new Mock<IVolumeProviderFactory>().Object);
        Mock<IFileSystemPanel> shared = Panel("both");
        Mock<IFileSystemPanel> mounted = Panel("mount");
        manager.RegisterPanel(mounted.Object);

        Assert.That(manager.CloseIfUnused(shared.Object, null, shared.Object), Is.False, "the other pane shows it");
        Assert.That(manager.CloseIfUnused(shared.Object, shared.Object, null), Is.False, "the same panel put back");
        Assert.That(manager.CloseIfUnused(mounted.Object, null, null), Is.False, "a mount closes on unmount");
        shared.As<IDisposable>().Verify(d => d.Dispose(), Times.Never);
        mounted.As<IDisposable>().Verify(d => d.Dispose(), Times.Never);
    }
}
