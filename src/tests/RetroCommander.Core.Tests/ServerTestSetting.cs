//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using NUnit.Framework;

namespace RetroCommander.Core.Tests;

/// <summary>
/// Reads what a test needs to know about a real server from the environment, so that no address,
/// user or key of anybody's own network stands in the code.
/// </summary>
internal static class ServerTestSetting
{
    /// <summary>
    /// Gets one setting, and fails the test when it is not set.
    /// </summary>
    /// <param name="variable">
    /// The name of the environment variable.
    /// </param>
    /// <returns>
    /// The value of the variable, never empty.
    /// </returns>
    public static string Get(string variable)
    {
        string? value = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(value))
            Assert.Fail("set the environment variable " + variable + "; the test's own description says what it holds");
        return value!;
    }
}
