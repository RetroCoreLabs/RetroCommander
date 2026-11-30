//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using NUnit.Framework;
using RetroCommander.Core.Services;

namespace RetroCommander.Core.Tests;

/// <summary>
/// The free-space words under a pane.
/// </summary>
[TestFixture]
public class PanelSpaceTests
{
    [TestCase(0L, "0 bytes")]
    [TestCase(1023L, "1023 bytes")]
    [TestCase(1024L, "1 KB")]
    [TestCase(169984L, "166 KB")]
    [TestCase(1536L * 1024, "1.5 MB")]
    [TestCase(3L * 1024 * 1024 * 1024, "3 GB")]
    public void Size_IsInTheLargestFittingUnit(long bytes, string expected)
        => Assert.That(PanelSpace.Size(bytes), Is.EqualTo(expected));

    [Test]
    public void FreeAndTotal_FreeAlone_OrNothingWhenNotKnown()
    {
        Assert.That(PanelSpace.Describe(1024, 2048), Is.EqualTo("1 KB free of 2 KB"));
        Assert.That(PanelSpace.Describe(1024, null), Is.EqualTo("1 KB free"));
        Assert.That(PanelSpace.Describe(null, 2048), Is.Null);
        Assert.That(PanelSpace.Describe(null), Is.Null, "no panel");
    }
}
