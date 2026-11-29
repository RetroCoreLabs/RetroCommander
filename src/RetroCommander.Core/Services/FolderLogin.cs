//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Threading;
using System.Threading.Tasks;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Services;

/// <summary>
/// Logging in as another user for one part of a source, where the source allows it.
/// </summary>
/// <remarks>
/// A source that keeps a login per part of its tree says so through RetroIO's
/// <see cref="IUserLogin"/>: which folder a login covers, who is logged in there, and how to log in
/// as someone else. The program offers "log in as" wherever a folder is covered, and asks for a user
/// and password when the source refuses one (<see cref="FileSourceError.LoginRefused"/>). No source
/// is named here.
/// </remarks>
public static class FolderLogin
{
    /// <summary>
    /// Gets the folder a login covers for a path in a panel.
    /// </summary>
    /// <param name="panel">
    /// The panel.
    /// </param>
    /// <param name="path">
    /// A path in it: the current folder or an entry.
    /// </param>
    /// <returns>
    /// The folder, or null when the panel's source keeps no such login or the path is outside every one.
    /// </returns>
    public static string? FolderFor(IFileSystemPanel? panel, string path)
    {
        return LoginOf(panel)?.LoginFolder(path);
    }

    /// <summary>
    /// Gets the user logged in for a path, when the source says.
    /// </summary>
    /// <param name="panel">
    /// The panel.
    /// </param>
    /// <param name="path">
    /// A path in it.
    /// </param>
    /// <returns>
    /// The user, or null.
    /// </returns>
    public static string? UserFor(IFileSystemPanel? panel, string path)
    {
        return LoginOf(panel)?.LoginUser(path);
    }

    /// <summary>
    /// Logs in as a user for the folder a path is in.
    /// </summary>
    /// <param name="panel">
    /// The panel.
    /// </param>
    /// <param name="path">
    /// A path in the folder.
    /// </param>
    /// <param name="user">
    /// The user.
    /// </param>
    /// <param name="password">
    /// The password, or null for none.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the operation.
    /// </param>
    /// <returns>
    /// True when the source took the login; false when it keeps no login for that path. A wrong
    /// password shows on the next operation there, as RetroIO's LoginRefused.
    /// </returns>
    public static async Task<bool> LogInAsync(IFileSystemPanel? panel, string path, string user, string? password, CancellationToken cancellationToken = default)
    {
        IUserLogin? login = LoginOf(panel);
        string? folder = login?.LoginFolder(path);
        if (login == null || folder == null)
        {
            return false;
        }

        await login.LogInAsync(folder, user, password, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static IUserLogin? LoginOf(IFileSystemPanel? panel)
    {
        return panel is FileSourcePanel p ? p.Source as IUserLogin : null;
    }
}
