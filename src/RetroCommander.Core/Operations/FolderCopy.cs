//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;

namespace RetroCommander.Core.Operations;

/// <summary>
/// Copies a folder off a disk, with everything in it, into a folder on this computer.
/// </summary>
/// <remarks>
/// Each file goes through <see cref="SmartFileOperations"/>, so its properties are kept as for a single file.
/// </remarks>
public sealed class FolderCopy
{
    // A damaged disk can hold a folder that is inside itself. No real tree is this deep.
    private const int DeepestFolder = 64;

    private readonly SmartFileOperations _files = new SmartFileOperations();
    private readonly CopyOptions _options;
    private readonly Action<IFileSystemEntry, CopyResult> _done;

    /// <summary>
    /// Initializes a new instance of the <see cref="FolderCopy"/> class.
    /// </summary>
    /// <param name="options">
    /// How each file is copied.
    /// </param>
    /// <param name="done">
    /// Called after each file, and for a folder that could not be read or made.
    /// </param>
    public FolderCopy(CopyOptions options, Action<IFileSystemEntry, CopyResult> done)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _done = done ?? throw new ArgumentNullException(nameof(done));
    }

    /// <summary>
    /// Copies the folder. A file or folder that fails is reported and the rest goes on.
    /// </summary>
    /// <param name="panel">
    /// The open disk; it is moved to the folders as they are read.
    /// </param>
    /// <param name="folder">
    /// The folder to copy.
    /// </param>
    /// <param name="hostFolder">
    /// Full path of the folder on this computer that gets it.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the copy.
    /// </param>
    /// <returns>
    /// A task that ends when everything has been tried.
    /// </returns>
    public Task CopyAsync(IFileSystemPanel panel, IFileSystemEntry folder, string hostFolder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(folder);
        return CopyAsync(panel, folder, hostFolder, 1, cancellationToken);
    }

    private async Task CopyAsync(IFileSystemPanel panel, IFileSystemEntry folder, string hostFolder, int depth, CancellationToken cancellationToken)
    {
        List<IFileSystemEntry> inside;
        NativeFileSystemPanel host;
        try
        {
            if (depth > DeepestFolder)
            {
                throw new InvalidDataException("folders are more than " + DeepestFolder + " deep; the disk may be damaged");
            }

            // These would put the files outside the chosen folder. "::" is one of them too: a ':' becomes a '.'.
            string name = NativeFileSystemPanel.SanitizeWindowsFileName(folder.Name);
            if (name.Length == 0 || name == "." || name == "..")
            {
                throw new InvalidDataException("a folder cannot be called '" + folder.Name + "'");
            }

            await panel.NavigateAsync(folder.FullPath, cancellationToken);
            await panel.RefreshAsync(cancellationToken);
            inside = new List<IFileSystemEntry>(panel.Entries);
            IFileSystemEntry made = await new NativeFileSystemPanel("host", hostFolder).CreateDirectoryAsync(folder.Name, cancellationToken);
            host = new NativeFileSystemPanel("host", made.FullPath);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _done(folder, CopyResult.Failure(ex.Message));
            return;
        }

        // The files first, while the disk is still at this folder.
        for (int i = 0; i < inside.Count; i++)
        {
            if (!inside[i].IsDirectory)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _done(inside[i], await _files.CopyAsync(inside[i], host, _options, cancellationToken));
            }
        }

        for (int i = 0; i < inside.Count; i++)
        {
            if (inside[i].IsDirectory)
            {
                await CopyAsync(panel, inside[i], host.CurrentPath, depth + 1, cancellationToken);
            }
        }
    }
}
