//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using NUnit.Framework;
using RetroCommander.Core.Caching;
using RetroCommander.Core.Configuration;
using RetroCommander.Core.Logging;

namespace RetroCommander.Core.Tests;

/// <summary>
/// A new user on Linux has no folder for programs' own files yet. Nothing may then land in the folder the program was
/// started from.
/// </summary>
/// <remarks>
/// The folders are moved with the two environment variables .NET reads for them on Linux, so the user's real ones are
/// not touched.
/// </remarks>
[TestFixture]
[Platform(Include = "Linux")]
[NonParallelizable] // the environment variables are process-wide
public class UserDataFoldersTests
{
    private static readonly string[] s_names = { "XDG_DATA_HOME", "XDG_CONFIG_HOME" };
    private readonly string?[] _before = new string?[2];
    private string _home = null!;
    private string _data = null!;
    private string _config = null!;

    [SetUp]
    public void ANewHomeFolder()
    {
        _home = Path.Combine(Path.GetTempPath(), "rc-new-home-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_home);
        _data = Path.Combine(_home, ".local", "share");
        _config = Path.Combine(_home, ".config");
        for (int i = 0; i < s_names.Length; i++)
            _before[i] = Environment.GetEnvironmentVariable(s_names[i]);
        Environment.SetEnvironmentVariable(s_names[0], _data);
        Environment.SetEnvironmentVariable(s_names[1], _config);
    }

    [TearDown]
    public void PutBack()
    {
        for (int i = 0; i < s_names.Length; i++)
            Environment.SetEnvironmentVariable(s_names[i], _before[i]);
        Directory.Delete(_home, recursive: true);
    }

    [Test]
    public void LogAndCache_AreInTheUsersFolder_AlsoBeforeItExists()
    {
        Assert.That(new LoggingConfiguration().LogFilePath, Does.StartWith(Path.Combine(_data, "RetroCommander", "Logs") + "/"));
        Assert.That(new CacheConfiguration().CacheDirectory, Is.EqualTo(Path.Combine(_data, "RetroCommander", "Cache")));
    }

    [Test]
    public void Make_MakesBothFolders_ForTheUserOnly_SoEveryLibraryFindsThem()
    {
        UserDataFolders.Make();

        Assert.That(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Is.EqualTo(_data));
        Assert.That(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Is.EqualTo(_config));
        const UnixFileMode onlyTheUser = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        if (!OperatingSystem.IsWindows())
        {
            Assert.That(File.GetUnixFileMode(_data), Is.EqualTo(onlyTheUser));
            Assert.That(File.GetUnixFileMode(_config), Is.EqualTo(onlyTheUser));
        }
    }

    [Test]
    public void Make_InAFolderThatCannotBeWritten_DoesNotStopTheProgram()
    {
        // A file in the way, and not a folder without write rights: those do not stop a test run by root.
        File.WriteAllText(Path.Combine(_home, ".local"), "in the way");
        File.WriteAllText(_config + "-file", string.Empty);
        Environment.SetEnvironmentVariable(s_names[1], Path.Combine(_config + "-file", "config"));

        Assert.That(() => UserDataFolders.Make(), Throws.Nothing);
    }
}
