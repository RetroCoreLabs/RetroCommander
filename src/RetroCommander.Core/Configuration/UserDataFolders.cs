//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

namespace RetroCommander.Core.Configuration;

/// <summary>
/// The folders this computer gives a user for programs' own files.
/// </summary>
/// <remarks>
/// On Linux these folders (<c>~/.local/share</c> and <c>~/.config</c>) do not exist in a new home folder. .NET then
/// gives an empty text for them, and a path joined to an empty text is a path in the folder the program was started
/// from.
/// </remarks>
public static class UserDataFolders
{
    /// <summary>
    /// Gets the folder for logs and other data that stays on this computer, whether it exists yet or not.
    /// </summary>
    public static string Local =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);

    /// <summary>
    /// Makes the user's data and settings folders when they are missing. Call it first thing when a program starts.
    /// </summary>
    /// <remarks>
    /// The libraries RetroCommander uses (RetroFrame, RetroIO) ask .NET for the same folders themselves and get an empty
    /// text while they are missing, so it is not enough that RetroCommander's own code is careful. When a folder cannot
    /// be made (a home folder that is read-only) the program goes on without it.
    /// </remarks>
    public static void Make()
    {
        Make(Environment.SpecialFolder.LocalApplicationData);
        Make(Environment.SpecialFolder.ApplicationData);
    }

    private static void Make(Environment.SpecialFolder folder)
    {
        string path = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
        if (path.Length == 0 || Directory.Exists(path))
            return;

        try
        {
            // Only for the user, as the XDG Base Directory Specification asks for a folder that is made here.
            if (OperatingSystem.IsWindows())
                Directory.CreateDirectory(path);
            else
                Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing is set up yet that could show or log this; the first write into the folder reports it.
        }
    }
}
