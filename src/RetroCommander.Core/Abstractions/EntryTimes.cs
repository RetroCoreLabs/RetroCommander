//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;

namespace RetroCommander.Core.Abstractions;

/// <summary>
/// How an entry's time is shown to the user.
/// </summary>
/// <remarks>
/// An entry keeps a time as its source gave it, with the DateTime's Kind saying which clock it is on. The local
/// disk gives UTC (<see cref="Providers.NativeFileSystemEntry"/> reads LastWriteTimeUtc), and so do the servers
/// whose protocol carries UTC (TNFS sends seconds from 1970 UTC). A disk image's own format often has no zone at
/// all (a CP/M or SINTRAN date is the machine's wall clock), and comes as Unspecified. Writing a time back
/// (File.SetLastWriteTimeUtc) already takes the Kind into account; showing one did not, and a UTC time was printed
/// as it was, an hour early in Norway in winter.
/// </remarks>
public static class EntryTimes
{
    /// <summary>
    /// The time to show: a UTC time in the computer's local time, any other time as it is.
    /// </summary>
    /// <param name="time">
    /// The entry's time, or null.
    /// </param>
    /// <returns>
    /// The time to show, or null.
    /// </returns>
    public static DateTime? Shown(DateTime? time)
    {
        if (time.HasValue && time.Value.Kind == DateTimeKind.Utc)
        {
            return time.Value.ToLocalTime();
        }

        return time;
    }
}
