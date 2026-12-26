//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Text;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Logging;
using RetroCommander.Core.PropertyBags;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Transfer;
using RetroIO.Storage.Ndfs.PropertyBags;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;
using RetroIO.Storage.Providers.FileSources;

namespace RetroCommander.Core.Operations;

/// <summary>
/// Smart file operations with property preservation
/// </summary>
public class SmartFileOperations : IFileOperationsManager
{
    private readonly PropertyMapperRegistry _mapperRegistry;
    private readonly IRetroCommanderLogger? _logger;

    /// <summary>
    /// Creates the file operations service.
    /// </summary>
    /// <param name="mapperRegistry">
    /// Registry that picks the property mapper for a source and target file system type.
    /// When null, <see cref="PropertyMapperRegistry.CreateDefault"/> is used.
    /// </param>
    /// <param name="logger">
    /// Optional logger; when null nothing is logged.
    /// </param>
    public SmartFileOperations(PropertyMapperRegistry? mapperRegistry = null, IRetroCommanderLogger? logger = null)
    {
        _mapperRegistry = mapperRegistry ?? PropertyMapperRegistry.CreateDefault();
        _logger = logger;
    }

    /// <summary>
    /// Copies one file into the current folder of <paramref name="targetPanel"/>, mapping its properties to the target file system.
    /// </summary>
    /// <remarks>
    /// Steps, in order:
    ///  - A ".xat" side file going onto a disk that keeps file properties, with <see cref="CopyOptions.UseXatMetadataOnImport"/> set, is skipped, not copied.
    ///  - If a file with the target name already exists on the host disk and <see cref="CopyOptions.Overwrite"/> is false, the copy fails.
    ///  - When <see cref="CopyOptions.PreserveProperties"/> is set, the source properties are mapped and the kept and lost property names are recorded.
    ///  - Onto a disk that keeps file properties, from a place that keeps none, the properties in a ".xat" side file beside the source are set on the new file (RetroIO's FileCopy).
    ///  - The content is written with <see cref="IFileSystemPanel.CreateFileAsync"/>, reporting progress to <see cref="CopyOptions.Progress"/>.
    ///  - Off a disk that keeps file properties, into a place that keeps none, they are written to a ".xat" side file if <see cref="CopyOptions.PreserveNdfsMetadataOnExport"/> is set (RetroIO's FileCopy).
    /// Errors are caught and returned as a failed result, not thrown.
    /// </remarks>
    /// <param name="source">
    /// The file to copy.
    /// </param>
    /// <param name="targetPanel">
    /// The panel whose current folder receives the copy.
    /// </param>
    /// <param name="options">
    /// Copy settings; when null, a default <see cref="CopyOptions"/> is used.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the copy.
    /// </param>
    /// <returns>
    /// A result that says whether the copy worked, was skipped, or failed, and which properties were kept or lost.
    /// </returns>
    public async Task<CopyResult> CopyAsync(
        IFileSystemEntry source,
        IFileSystemPanel targetPanel,
        CopyOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new CopyOptions();

        try
        {
            // A ".xat" sidecar is metadata for its paired data file, not an independent file of its
            // own — when importing into NDFS with UseXatMetadataOnImport enabled, don't write it as
            // a separate NDFS object. Its content is consumed directly from disk by
            // TryReadNdfsMetadataSidecar for the paired data file's own copy below, so this is safe
            // regardless of which order the two entries appear in a batch.
            // Whether each side keeps file properties is its own declaration, read through RetroIO
            // (Describe().Properties). Between a place that keeps them and one that does not, they
            // travel in the side file NAME.EXT.xat; RetroIO's FileCopy decides and does it.
            bool targetHolds = Holds(TargetSourceOf(targetPanel));
            bool sourceHolds = Holds(SourceOf(source).Source);
            if (options.UseXatMetadataOnImport && targetHolds && !sourceHolds && SideFile.IsSideFile(source.Name))
            {
                return CopyResult.SkippedResult(
                    $"'{source.Name}' holds the properties of the file beside it, used for that file instead of copied separately");
            }

            _logger?.LogFileOperation("Copy Started", source.FullPath, LogLevel.Info);
            _logger?.LogInfo(
                $"CopyAsync diag: source.Name='{source.Name}' source.FullPath='{source.FullPath}' " +
                $"source.Size={source.Size} source.IsDirectory={source.IsDirectory} " +
                $"sourceType={source.GetType().Name} sourceHash={source.GetHashCode()} " +
                $"target.CurrentPath='{targetPanel.CurrentPath}' target.FileSystemType='{targetPanel.FileSystemType}'");

            // Check if target file exists. On a native Windows target, the visible file will be
            // written under the sanitized name (see NativeFileSystemPanel.SanitizeWindowsFileName —
            // e.g. NDFS's "NAME:TYPE" becomes "NAME.TYPE" because ':' is an NTFS ADS marker), so the
            // existence check must use that same name or it will never detect a real collision.
            // A new name given for this file (TargetNames) is used as it is, on the target too.
            string writeName = options.TargetNames != null && options.TargetNames.TryGetValue(source.FullPath, out string? given)
                ? given
                : options.Convert != null ? source.Name : await CopyName.ForAsync(source, targetPanel, cancellationToken);
            var targetName = targetPanel.FileSystemType == "Windows"
                ? NativeFileSystemPanel.SanitizeWindowsFileName(writeName)
                : writeName;
            var targetPath = Path.Combine(targetPanel.CurrentPath, targetName);
            if (File.Exists(targetPath) && !options.Overwrite)
            {
                return CopyResult.Failure($"File already exists: {source.Name}");
            }

            // 1. Get source properties
            var sourceProps = source.Properties;

            // 2. Get appropriate property mapper
            var sourceType = GetFileSystemType(source, null);
            var targetType = targetPanel.FileSystemType;
            var mapper = _mapperRegistry.GetMapper(sourceType, targetType);

            // 3. Create target property bag
            var targetProps = new PropertyBag();
            if (options.PreserveProperties)
            {
                mapper.MapProperties(sourceProps, targetProps);
            }

            // 4. Track which properties are preserved
            var preserved = new List<string>();
            var lost = new List<string>();

            if (options.PreserveProperties)
            {
                var allSourceProps = sourceProps.GetAllProperties();
                var allTargetProps = targetProps.GetAllProperties();

                foreach (var prop in allSourceProps)
                {
                    if (allTargetProps.ContainsKey(prop.Key))
                        preserved.Add(prop.Key);
                    else
                        lost.Add(prop.Key);
                }
            }

            // 5. Onto a disk that keeps properties, RetroIO refuses a file whose side file asks for
            // its text parity back but which already has a byte with bit 7 set. That is checked
            // here, before anything is written, so a refused file never reaches the disk.
            if (targetHolds && !sourceHolds && options.UseXatMetadataOnImport)
            {
                await CheckParityCanBePutBackAsync(source, targetPanel, cancellationToken);
            }

            // 6. Read source content
            long bytesTransferred = 0;
            string? landedPath = null;
            string? parityNote = null;
            using (var sourceStream = await OpenConvertedAsync(source, options.Convert, cancellationToken))
            {
                _logger?.LogInfo(
                    $"CopyAsync diag: opened source stream type={sourceStream.GetType().Name} " +
                    $"CanSeek={sourceStream.CanSeek} " +
                    $"Length={(sourceStream.CanSeek ? sourceStream.Length.ToString() : "n/a")} " +
                    $"Position={(sourceStream.CanSeek ? sourceStream.Position.ToString() : "n/a")}");

                // Report initial progress
                options.Progress?.Report(new TransferProgress
                {
                    BytesTransferred = 0,
                    TotalBytes = source.Size,
                    CurrentFile = source.Name
                });

                // Taking the text parity off is done here, in memory, before the one write: the copy
                // is never opened again to strip it (BUGS.md B10, Ronny 2026-12-06: a just-closed file
                // can be held for a moment by a program outside this process). RetroIO's rule is
                // kept: only when every byte has even parity in bit 7; RetroIO is then told what was
                // done (FileCopyOptions.CallerParity), so it writes only the side file.
                CallerTextParity callerParity = CallerTextParity.None;
                Stream content = sourceStream;
                MemoryStream? stripped = null;
                // The same test as the side-file step below (strip), so a copy stripped here always
                // gets the side file that lets the parity be put back.
                if (options.StripTextParity && !targetHolds && sourceHolds && CanStripTextParity(source, targetPanel))
                {
                    stripped = new MemoryStream();
                    await sourceStream.CopyToAsync(stripped, cancellationToken);
                    if (TextParity.IsEvenThroughout(stripped.GetBuffer().AsSpan(0, (int)stripped.Length)))
                    {
                        TextParity.Strip(stripped.GetBuffer().AsSpan(0, (int)stripped.Length));
                        callerParity = CallerTextParity.Stripped;
                    }
                    else
                    {
                        callerParity = CallerTextParity.NotEvenThroughout;
                    }

                    stripped.Position = 0;
                    content = stripped;
                }

                // Create wrapper stream for progress reporting
                using var strippedOwner = stripped;
                var progressStream = new ProgressStream(content, content.CanSeek ? content.Length : source.Size, options.Progress, source.Name);

                // 7. Create target file with mapped properties
                var targetEntry = await targetPanel.CreateFileAsync(
                    writeName,
                    progressStream,
                    targetProps,
                    cancellationToken);

                bytesTransferred = source.Size;
                landedPath = targetEntry.FullPath;

                _logger?.LogInfo(
                    $"CopyAsync diag: CreateFileAsync returned targetEntry.Name='{targetEntry.Name}' " +
                    $"targetEntry.FullPath='{targetEntry.FullPath}' targetEntry.Size={targetEntry.Size}");

                // 8. Between a place that keeps file properties and one that does not, RetroIO's
                // FileCopy carries them: off a disk they go into NAME.EXT.xat beside the copy, onto
                // a disk they are read from that side file and set with the disk's own checks. It is
                // given the path the file really landed under (a driver may rename or move it). A
                // copy between two disks carries them in targetProps above, as before.
                // Taking the text parity off also goes through FileCopy: the side file it writes
                // holds the parity key, which is what lets a copy back onto the disk put bit 7 back.
                bool export = !targetHolds && sourceHolds && options.PreserveProperties && options.PreserveNdfsMetadataOnExport;
                bool strip = !targetHolds && sourceHolds && options.StripTextParity;
                bool import = targetHolds && !sourceHolds && options.UseXatMetadataOnImport;
                if (export || strip || import)
                {
                    FileCopyOptions copyOptions = new FileCopyOptions { StripTextParity = options.StripTextParity, CallerParity = callerParity };
                    FileCopyResult? carried = await CarryPropertiesAsync(source, targetPanel, targetEntry, copyOptions, cancellationToken);
                    if (carried != null && carried.ParityNote.Length > 0)
                    {
                        parityNote = carried.ParityNote;
                        _logger?.LogInfo(parityNote);
                    }

                    if (targetPanel is NativeFileSystemPanel)
                    {
                        // The side file is new in the folder; list it.
                        await targetPanel.RefreshAsync(cancellationToken);
                    }
                }
            }

            _logger?.LogTransfer(source.FullPath, targetPath, bytesTransferred, true);

            var done = CopyResult.SuccessResult(preserved, lost);
            done.TargetPath = landedPath;
            done.ParityNote = parityNote;
            return done;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Copy failed: {source.FullPath} -> {targetPanel.CurrentPath}/{source.Name}", ex);
            return CopyResult.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Moves one file by copying it with <see cref="CopyAsync"/> and then deleting the source.
    /// </summary>
    /// <remarks>
    /// The source is deleted only if the copy succeeded. The result of the delete step is not checked.
    /// Errors are caught and returned as a failed result, not thrown.
    /// </remarks>
    /// <param name="source">
    /// The file to move.
    /// </param>
    /// <param name="sourcePanel">
    /// The panel the file is deleted from after the copy.
    /// </param>
    /// <param name="targetPanel">
    /// The panel whose current folder receives the file.
    /// </param>
    /// <param name="options">
    /// Move settings, passed on to the copy step; when null, a default <see cref="MoveOptions"/> is used.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the move.
    /// </param>
    /// <returns>
    /// A result that says whether the move worked, with the error message if it did not.
    /// </returns>
    public async Task<MoveResult> MoveAsync(
        IFileSystemEntry source,
        IFileSystemPanel sourcePanel,
        IFileSystemPanel targetPanel,
        MoveOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new MoveOptions();

        // Moving a file into the folder it is already in, on the same volume: the copy would land
        // on the file itself and the delete below would then remove the only copy. Found with
        // retrocommander-cli, where it emptied a disk image.
        if (!string.IsNullOrEmpty(targetPanel.VolumeUrn) &&
            string.Equals(sourcePanel.VolumeUrn, targetPanel.VolumeUrn, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(FolderOf(source.FullPath), FolderOf(targetPanel.CurrentPath + "/x"), StringComparison.OrdinalIgnoreCase))
        {
            return MoveResult.Failure($"'{source.Name}' is already in {targetPanel.CurrentPath}");
        }

        try
        {
            // Copy first
            var copyResult = await CopyAsync(
                source,
                targetPanel,
                new CopyOptions
                {
                    TargetNames = options.TargetNames,
                    Overwrite = options.Overwrite,
                    PreserveProperties = options.PreserveProperties,
                    PreserveNdfsMetadataOnExport = options.PreserveNdfsMetadataOnExport,
                    UseXatMetadataOnImport = options.UseXatMetadataOnImport,
                    StripTextParity = options.StripTextParity,
                    Progress = options.Progress
                },
                cancellationToken);

            if (!copyResult.Success)
                return MoveResult.Failure(copyResult.ErrorMessage!);

            // Then delete source
            await DeleteAsync(source, sourcePanel, cancellationToken);

            return MoveResult.SuccessResult();
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Move failed: {source.FullPath}", ex);
            return MoveResult.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Deletes one entry through <paramref name="panel"/>.
    /// </summary>
    /// <remarks>
    /// Errors are caught and returned as a failed result, not thrown.
    /// </remarks>
    /// <param name="entry">
    /// The entry to delete.
    /// </param>
    /// <param name="panel">
    /// The panel that holds the entry.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the delete.
    /// </param>
    /// <returns>
    /// A result that says whether the delete worked, with the error message if it did not.
    /// </returns>
    public async Task<DeleteResult> DeleteAsync(
        IFileSystemEntry entry,
        IFileSystemPanel panel,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger?.LogFileOperation("Delete", entry.FullPath, LogLevel.Info);
            await panel.DeleteAsync(entry, cancellationToken);
            return DeleteResult.SuccessResult();
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Delete failed: {entry.FullPath}", ex);
            return DeleteResult.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Renames one entry through <paramref name="panel"/>.
    /// </summary>
    /// <remarks>
    /// Errors are caught and returned as a failed result, not thrown.
    /// </remarks>
    /// <param name="entry">
    /// The entry to rename.
    /// </param>
    /// <param name="panel">
    /// The panel that holds the entry.
    /// </param>
    /// <param name="newName">
    /// The new name for the entry.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the rename.
    /// </param>
    /// <returns>
    /// A result that says whether the rename worked, with the error message if it did not.
    /// </returns>
    public async Task<RenameResult> RenameAsync(
        IFileSystemEntry entry,
        IFileSystemPanel panel,
        string newName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger?.LogFileOperation("Rename", $"{entry.FullPath} -> {newName}", LogLevel.Info);
            await panel.RenameAsync(entry, newName, cancellationToken);
            return RenameResult.SuccessResult();
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Rename failed: {entry.FullPath} -> {newName}", ex);
            return RenameResult.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Copies each entry in turn with <see cref="CopyAsync"/>, carrying on past failures.
    /// </summary>
    /// <param name="sources">
    /// The files to copy, in the order they are copied.
    /// </param>
    /// <param name="targetPanel">
    /// The panel whose current folder receives the copies.
    /// </param>
    /// <param name="options">
    /// Copy settings used for every entry; when null, defaults are used.
    /// </param>
    /// <param name="cancellationToken">
    /// Token passed to each copy.
    /// </param>
    /// <returns>
    /// The number copied, plus the names and error messages of those that failed and the names of those skipped.
    /// </returns>
    public async Task<BatchOperationResult> CopyManyAsync(
        IReadOnlyList<IFileSystemEntry> sources,
        IFileSystemPanel targetPanel,
        CopyOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var batchResult = new BatchOperationResult();
        for (int i = 0; i < sources.Count; i++)
        {
            var copyResult = await CopyAsync(sources[i], targetPanel, options, cancellationToken);
            if (copyResult.Skipped)
            {
                batchResult.SkippedNames.Add(sources[i].Name);
            }
            else if (copyResult.Success)
            {
                batchResult.SucceededCount++;
                if (!string.IsNullOrEmpty(copyResult.ParityNote))
                    batchResult.ParityNotes.Add(copyResult.ParityNote);
            }
            else
            {
                batchResult.FailedNames.Add(sources[i].Name);
                batchResult.ErrorMessages.Add(copyResult.ErrorMessage ?? "Unknown error");
            }
        }
        return batchResult;
    }

    /// <summary>
    /// Moves each entry in turn with <see cref="MoveAsync"/>, carrying on past failures.
    /// </summary>
    /// <param name="sources">
    /// The files to move, in the order they are moved.
    /// </param>
    /// <param name="sourcePanel">
    /// The panel the files are deleted from after each copy.
    /// </param>
    /// <param name="targetPanel">
    /// The panel whose current folder receives the files.
    /// </param>
    /// <param name="options">
    /// Move settings used for every entry; when null, defaults are used.
    /// </param>
    /// <param name="cancellationToken">
    /// Token passed to each move.
    /// </param>
    /// <returns>
    /// The number moved, plus the names and error messages of those that failed.
    /// </returns>
    public async Task<BatchOperationResult> MoveManyAsync(
        IReadOnlyList<IFileSystemEntry> sources,
        IFileSystemPanel sourcePanel,
        IFileSystemPanel targetPanel,
        MoveOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var batchResult = new BatchOperationResult();
        for (int i = 0; i < sources.Count; i++)
        {
            var moveResult = await MoveAsync(sources[i], sourcePanel, targetPanel, options, cancellationToken);
            if (moveResult.Success)
            {
                batchResult.SucceededCount++;
            }
            else
            {
                batchResult.FailedNames.Add(sources[i].Name);
                batchResult.ErrorMessages.Add(moveResult.ErrorMessage ?? "Unknown error");
            }
        }
        return batchResult;
    }

    /// <summary>
    /// Deletes each entry in turn with <see cref="DeleteAsync"/>, carrying on past failures.
    /// </summary>
    /// <param name="entries">
    /// The entries to delete, in the order they are deleted.
    /// </param>
    /// <param name="panel">
    /// The panel that holds the entries.
    /// </param>
    /// <param name="cancellationToken">
    /// Token passed to each delete.
    /// </param>
    /// <returns>
    /// The number deleted, plus the names and error messages of those that failed.
    /// </returns>
    public async Task<BatchOperationResult> DeleteManyAsync(
        IReadOnlyList<IFileSystemEntry> entries,
        IFileSystemPanel panel,
        CancellationToken cancellationToken = default)
    {
        var batchResult = new BatchOperationResult();
        for (int i = 0; i < entries.Count; i++)
        {
            var deleteResult = await DeleteAsync(entries[i], panel, cancellationToken);
            if (deleteResult.Success)
            {
                batchResult.SucceededCount++;
            }
            else
            {
                batchResult.FailedNames.Add(entries[i].Name);
                batchResult.ErrorMessages.Add(deleteResult.ErrorMessage ?? "Unknown error");
            }
        }
        return batchResult;
    }

    /// <summary>
    /// Opens a file for copying: as it is, or, with a conversion, its whole content converted.
    /// </summary>
    private static async Task<Stream> OpenConvertedAsync(IFileSystemEntry source, ContentConversion? convert, CancellationToken cancellationToken)
    {
        Stream raw = await source.OpenReadAsync(cancellationToken);
        if (convert == null)
            return raw;

        using (raw)
        {
            using var all = new MemoryStream();
            await raw.CopyToAsync(all, cancellationToken);
            return new MemoryStream(convert(all.ToArray()), writable: false);
        }
    }
    /// <summary>
    /// Carries a copied file's properties through RetroIO's one rule (<see cref="FileCopy.CarryPropertiesAsync(IFileSource, string, IFileSource, string, FileCopyOptions, CancellationToken)"/>),
    /// with the copy's choices such as <see cref="FileCopyOptions.StripTextParity"/>:
    /// from the file or its side file, onto the copy or into a side file beside it.
    /// </summary>
    /// <remarks>
    /// A side file that is there but cannot be read fails the copy (RetroIO's FileSourceException):
    /// copying the file without the properties it says it has would lose them without a word.
    /// </remarks>
    // RetroIO's check before a copy onto a disk (FileCopy.CheckParityCanBePutBackAsync), for the
    // name the file will have in the target panel's folder. It throws RetroIO's FileSourceException.
    private static async Task CheckParityCanBePutBackAsync(IFileSystemEntry source, IFileSystemPanel targetPanel, CancellationToken cancellationToken)
    {
        (IFileSource? from, string fromPath, bool ownFrom) = SourceOf(source);
        IFileSource? to = targetPanel switch
        {
            DriverAdapterFileSystemPanel d => d.FileSource,
            FileSourcePanel f => f.Source,
            _ => null,
        };
        try
        {
            if (from != null && to != null)
            {
                string folder = targetPanel.CurrentPath.Replace('\\', '/').TrimEnd('/');
                await FileCopy.CheckParityCanBePutBackAsync(from, fromPath, to, folder + "/" + source.Name, cancellationToken);
            }
        }
        finally
        {
            if (ownFrom)
                from?.Dispose();
        }
    }

    private static async Task<FileCopyResult?> CarryPropertiesAsync(
        IFileSystemEntry source, IFileSystemPanel targetPanel, IFileSystemEntry landed, FileCopyOptions copyOptions, CancellationToken cancellationToken)
    {
        (IFileSource? from, string fromPath, bool ownFrom) = SourceOf(source);
        (IFileSource? to, string toPath, bool ownTo) = TargetOf(targetPanel, landed);
        try
        {
            if (from != null && to != null)
            {
                return await FileCopy.CarryPropertiesAsync(from, fromPath, to, toPath, copyOptions, cancellationToken);
            }

            return null;
        }
        finally
        {
            if (ownFrom)
                from?.Dispose();
            if (ownTo)
                to?.Dispose();
        }
    }

    /// <summary>
    /// Whether copying <paramref name="source"/> into <paramref name="targetPanel"/> can take the
    /// text parity off (<see cref="CopyOptions.StripTextParity"/>): the source's file system says it
    /// stores text with parity (RetroIO's <see cref="FileSystemCapabilities.TextParityKey"/> is set)
    /// and the target keeps no file properties, so a side file can carry the key.
    /// </summary>
    /// <param name="source">
    /// The file to be copied.
    /// </param>
    /// <param name="targetPanel">
    /// The panel the copy goes into.
    /// </param>
    /// <returns>
    /// True when the option applies to this copy.
    /// </returns>
    public static bool CanStripTextParity(IFileSystemEntry source, IFileSystemPanel targetPanel)
    {
        if (Holds(TargetSourceOf(targetPanel)))
            return false;

        (IFileSource? from, _, bool own) = SourceOf(source);
        try
        {
            return from != null && from.Describe().Properties.TextParityKey.Length > 0;
        }
        finally
        {
            if (own)
                from?.Dispose();
        }
    }

    // True when a source keeps the properties of other file systems on its files itself, by its own
    // declaration, so no side file is needed. A folder on this computer declares only its own
    // properties (read-only, hidden, the dates; HostPropertiesOnly) and so does NOT count: a disk
    // file's properties still travel in a side file there. RetroIO says this as
    // HoldsForeignProperties; asking it rather than rebuilding the rule here keeps the two in step.
    private static bool Holds(IFileSource? source)
    {
        if (source == null)
            return false;

        return source.Describe().Properties.HoldsForeignProperties;
    }

    // The file source a copied file is read from, and its path there. A host file gets a source
    // over its own folder (made here, so disposed by the caller); a disk file a view on its driver
    // (not disposed: disposing it would close the driver, which its panel owns).
    private static (IFileSource? Source, string Path, bool Own) SourceOf(IFileSystemEntry entry)
    {
        switch (entry)
        {
            case FileSourceEntry s:
                return (s.Source, s.FullPath, false);
            case DriverAdapterFileSystemEntry d:
                return (new DriverFileSource(d.Driver, string.Empty, string.Empty, readOnly: true), d.FullPath, false);
            case NativeFileSystemEntry n:
                string? folder = Path.GetDirectoryName(n.FullPath);
                return folder == null ? (null, string.Empty, false) : (new LocalFolderFileSource(folder, readOnly: false), "/" + n.Name, true);
            default:
                return (null, string.Empty, false);
        }
    }

    // The file source a panel writes into, with nothing written yet (for its declaration).
    private static IFileSource? TargetSourceOf(IFileSystemPanel panel)
    {
        switch (panel)
        {
            case DriverAdapterFileSystemPanel d:
                return d.FileSource;
            case FileSourcePanel s:
                return s.Source;
            default:
                // A host folder keeps no properties on its files.
                return null;
        }
    }

    // The file source a copy landed on, and the path it was really stored under.
    private static (IFileSource? Source, string Path, bool Own) TargetOf(IFileSystemPanel panel, IFileSystemEntry landed)
    {
        switch (panel)
        {
            case DriverAdapterFileSystemPanel d:
                return (d.FileSource, landed.FullPath, false);
            case FileSourcePanel s:
                return (s.Source, landed.FullPath, false);
            case NativeFileSystemPanel:
                string? folder = Path.GetDirectoryName(landed.FullPath);
                return folder == null ? (null, string.Empty, false) : (new LocalFolderFileSource(folder, readOnly: false), "/" + Path.GetFileName(landed.FullPath), true);
            default:
                return (null, string.Empty, false);
        }
    }

    // The folder part of a path inside a volume, with forward slashes: "/SUB/A" -> "/SUB", "/A" -> "/".
    private static string FolderOf(string path)
    {
        string p = path.Replace('\\', '/');
        int slash = p.LastIndexOf('/');
        if (slash <= 0)
            return "/";
        return p.Substring(0, slash).TrimEnd('/') is { Length: > 0 } folder ? folder : "/";
    }

    private string GetFileSystemType(IFileSystemEntry entry, IFileSystemPanel? panel)
    {
        // A file on a mounted disk: its driver says what it is. The property checks below are
        // only for entries that have no driver behind them.
        if (entry is DriverAdapterFileSystemEntry onDisk)
            return onDisk.Driver.FileSystemType;

        // Try to determine from entry properties first
        if (entry.Properties.HasProperty(NdfsProperties.UserId))
            return "NDFS";

        if (entry.Properties.HasProperty(AzureProperties.ETag))
            return "Azure";

        if (entry.Properties.HasProperty(CbmProperties.FileType))
            return "CBM";

        if (entry.Properties.HasProperty(WindowsProperties.Attributes))
            return "Windows";

        // Fallback to panel type if available
        return panel?.FileSystemType ?? "Unknown";
    }
}

/// <summary>
/// Stream wrapper that reports progress
/// </summary>
internal class ProgressStream : Stream
{
    private readonly Stream _innerStream;
    private readonly long _totalBytes;
    private readonly IProgress<TransferProgress>? _progress;
    private readonly string _fileName;
    private long _bytesRead;

    public ProgressStream(Stream innerStream, long totalBytes, IProgress<TransferProgress>? progress, string fileName)
    {
        _innerStream = innerStream;
        _totalBytes = totalBytes;
        _progress = progress;
        _fileName = fileName;
    }

    public override bool CanRead => _innerStream.CanRead;
    public override bool CanSeek => _innerStream.CanSeek;
    public override bool CanWrite => _innerStream.CanWrite;
    public override long Length => _innerStream.Length;
    public override long Position
    {
        get => _innerStream.Position;
        set => _innerStream.Position = value;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var bytesRead = _innerStream.Read(buffer, offset, count);
        _bytesRead += bytesRead;

        _progress?.Report(new TransferProgress
        {
            BytesTransferred = _bytesRead,
            TotalBytes = _totalBytes,
            CurrentFile = _fileName
        });

        return bytesRead;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var bytesRead = await _innerStream.ReadAsync(buffer, offset, count, cancellationToken);
        _bytesRead += bytesRead;

        _progress?.Report(new TransferProgress
        {
            BytesTransferred = _bytesRead,
            TotalBytes = _totalBytes,
            CurrentFile = _fileName
        });

        return bytesRead;
    }

    public override void Flush() => _innerStream.Flush();
    public override long Seek(long offset, SeekOrigin origin) => _innerStream.Seek(offset, origin);
    public override void SetLength(long value) => _innerStream.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count) => _innerStream.Write(buffer, offset, count);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _innerStream?.Dispose();
        }
        base.Dispose(disposing);
    }
}
