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
using RetroCommander.Core.Services;

namespace RetroCommander.Core.Operations;

/// <summary>
/// Copies a folder of a disk, a server or this computer, with everything in it, into a folder on this computer.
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
    private readonly HashSet<string> _written = new HashSet<string>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Something to wait for between two files.
    /// </summary>
    /// <returns>
    /// A task that ends when the copy can go on.
    /// </returns>
    public delegate Task BetweenFiles();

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
    /// Gets or sets whether a name that this computer does not allow, or that an earlier file of the copy has already, is an error
    /// for that file or folder. When false, the characters that are not allowed are changed.
    /// </summary>
    public bool KeepNames { get; set; }

    /// <summary>
    /// Gets or sets what to wait for after each file, or null. A window lets its own work go on here.
    /// </summary>
    public BetweenFiles? Pause { get; set; }

    /// <summary>
    /// Makes a second panel on the same disk, server or folder, for reading the folders while the first stays where it is.
    /// </summary>
    /// <param name="panel">
    /// The panel the user sees.
    /// </param>
    /// <returns>
    /// The second panel. It is not to be disposed: what it reads from belongs to the first.
    /// </returns>
    public static IFileSystemPanel SecondPanel(IFileSystemPanel panel) => panel switch
    {
        DriverAdapterFileSystemPanel disk => new DriverAdapterFileSystemPanel(disk.Id, disk.Driver, disk.VolumeUrn),
        FileSourcePanel source => new FileSourcePanel(source.Id, source.Source, source.VolumeUrn, source.IsRemote),
        NativeFileSystemPanel host => new NativeFileSystemPanel(host.Id, host.CurrentPath),
        _ => throw new NotSupportedException("folders of a " + PanelAbilities.FileSystemName(panel) + " panel cannot be copied"),
    };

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
            string given = _options.TargetNames != null && _options.TargetNames.TryGetValue(folder.FullPath, out string? other) ? other : folder.Name;
            string name = NativeFileSystemPanel.SanitizeWindowsFileName(given);
            if (name.Length == 0 || name == "." || name == "..")
            {
                throw new InvalidDataException("a folder cannot be called '" + folder.Name + "'");
            }

            CheckName(given);
            if (depth == 1 && folder is NativeFileSystemEntry && IsInside(Path.Combine(hostFolder, name), folder.FullPath))
            {
                throw new InvalidDataException("a folder cannot be copied into itself");
            }

            await panel.NavigateAsync(folder.FullPath, cancellationToken);
            await panel.RefreshAsync(cancellationToken);
            inside = new List<IFileSystemEntry>(panel.Entries);
            IFileSystemEntry made = await new NativeFileSystemPanel("host", hostFolder).CreateDirectoryAsync(name, cancellationToken);
            host = new NativeFileSystemPanel("host", made.FullPath);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _done(folder, CopyResult.Failure(ex.Message));
            return;
        }

        // What the disk still has of the folder is copied, but the copy must not pass for a whole one.
        if (panel is DriverAdapterFileSystemPanel { Damage.Count: > 0 } damaged)
        {
            _done(folder, CopyResult.Failure("files are missing from it, because the disk is damaged: " + string.Join("; ", damaged.Damage)));
        }

        // The files first, while the disk is still at this folder.
        for (int i = 0; i < inside.Count; i++)
        {
            if (!inside[i].IsDirectory)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _done(inside[i], await CopyFileAsync(inside[i], host, cancellationToken));
                if (Pause != null)
                {
                    await Pause();
                }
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

    private async Task<CopyResult> CopyFileAsync(IFileSystemEntry file, NativeFileSystemPanel host, CancellationToken cancellationToken)
    {
        if (KeepNames)
        {
            try
            {
                string name = await CopyName.ForAsync(file, host, cancellationToken);
                CheckName(name);

                // An archive or a UNIX disk can have README and readme in one folder. The second must not take the place of the first.
                if (!_written.Add(Path.Combine(host.CurrentPath, NativeFileSystemPanel.HostName(name))))
                {
                    return CopyResult.Failure("another file of this copy has the same name here");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return CopyResult.Failure(ex.Message);
            }
        }

        return await _files.CopyAsync(file, host, _options, cancellationToken);
    }

    private void CheckName(string name)
    {
        string? problem = KeepNames ? NativeFileSystemPanel.NameProblem(NativeFileSystemPanel.HostName(name)) : null;
        if (problem != null)
        {
            throw new InvalidDataException(problem);
        }
    }

    // True for the folder itself too.
    private static bool IsInside(string path, string folder)
    {
        string end = Path.DirectorySeparatorChar.ToString();
        string outer = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + end;
        return (Path.GetFullPath(path) + end).StartsWith(outer, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
    }
}
