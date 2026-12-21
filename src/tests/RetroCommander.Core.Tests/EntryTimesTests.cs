//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;

namespace RetroCommander.Core.Tests;

/// <summary>
/// An entry's time is shown in local time when it is UTC, and as it is otherwise.
/// </summary>
[TestFixture]
public class EntryTimesTests
{
    private static readonly DateTime Utc = new DateTime(2026, 12, 20, 20, 31, 0, DateTimeKind.Utc);

    [Test]
    public void AUtcTime_IsShownInLocalTime()
    {
        DateTime shown = EntryTimes.Shown(Utc)!.Value;
        Assert.That(shown, Is.EqualTo(TimeZoneInfo.ConvertTimeFromUtc(Utc, TimeZoneInfo.Local)));
        Assert.That(shown.Kind, Is.EqualTo(DateTimeKind.Local));
    }

    [Test]
    public void ATimeWithNoZone_IsShownAsItIs()
    {
        // A disk image's own date (CP/M, SINTRAN) is the machine's wall clock; it is not moved.
        DateTime wall = new DateTime(1986, 3, 4, 10, 0, 0, DateTimeKind.Unspecified);
        Assert.That(EntryTimes.Shown(wall), Is.EqualTo(wall));
    }

    [Test]
    public void ALocalTime_IsShownAsItIs_AndNullStaysNull()
    {
        DateTime local = new DateTime(2026, 12, 20, 21, 31, 0, DateTimeKind.Local);
        Assert.That(EntryTimes.Shown(local), Is.EqualTo(local));
        Assert.That(EntryTimes.Shown(null), Is.Null);
    }
}
