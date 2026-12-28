//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

namespace RetroCommander.Core.Abstractions;

/// <summary>
/// Changes a file's bytes on the way through a copy, such as a driver's text conversion.
/// </summary>
/// <param name="content">
/// The whole file as read from the source.
/// </param>
/// <returns>
/// The bytes to write to the target.
/// </returns>
public delegate byte[] ContentConversion(byte[] content);

/// <summary>
/// Options for copy operations
/// </summary>
public class CopyOptions
{
    /// <summary>
    /// Gets or sets new names for some of the copied files, by the source file's full path, or null.
    /// A file not named here keeps its own name. The window fills this in when a name cannot be used
    /// in the target folder and the user gives another (see NativeFileSystemPanel.NameProblem).
    /// </summary>
    public System.Collections.Generic.IReadOnlyDictionary<string, string>? TargetNames { get; set; }

    /// <summary>
    /// Gets or sets a conversion applied to the file's bytes between reading and writing, or null
    /// to copy the bytes as they are (the default). The conversions a disk offers come from its
    /// driver (RetroIO ITransferConversionProvider); see Services.TransferConversions.
    /// </summary>
    public ContentConversion? Convert { get; set; }

    /// <summary>
    /// When false (the default), the copy fails if a file with the same name already exists
    /// in the target folder. When true, the existing file is not treated as an error.
    /// </summary>
    public bool Overwrite { get; set; } = false;

    /// <summary>
    /// When true (the default), the source file's properties are mapped onto the new file and
    /// the result lists which properties were kept and which were lost.
    /// </summary>
    public bool PreserveProperties { get; set; } = true;

    /// <summary>
    /// When copying a file off a disk whose driver says its files keep properties (NDFS, CP/M,
    /// Commodore, FAT, DragonDOS, DECB, OS-9, UNIX ...) into a place that keeps none (a folder on
    /// this computer), write those properties into the side file NAME.EXT.xat beside the copy
    /// instead of dropping them. Between two disks there is no side file: the target keeps what it
    /// understands. RetroIO's FileCopy writes the file. See SmartFileOperations.CopyAsync.
    /// </summary>
    /// <remarks>
    /// The name still says NDFS because it was the first filesystem this was made for; the option
    /// covers every driver that declares file properties.
    /// </remarks>
    public bool PreserveNdfsMetadataOnExport { get; set; } = true;

    /// <summary>
    /// When copying a file from a place that keeps no properties (a folder on this computer) onto a
    /// disk that does, and a ".xat" side file (see <see cref="PreserveNdfsMetadataOnExport"/>) sits
    /// beside the source, read it and set its properties on the new file, with the disk's own
    /// checks. The side file itself is not copied as a file of its own; it is used for the file
    /// beside it. Has no effect when the target keeps no properties, or the source has no side
    /// file. See SmartFileOperations.CopyAsync.
    /// </summary>
    public bool UseXatMetadataOnImport { get; set; } = true;

    /// <summary>
    /// When true, copying a file out of a file system that stores text with even parity in bit 7
    /// (one that declares RetroIO's <c>FileSystemCapabilities.TextParityKey</c>, an NDFS disk image)
    /// into a place that keeps no file properties (a host folder) takes bit 7 off a text file, so
    /// normal PC tools can read it. Passed to RetroIO as <c>FileCopyOptions.StripTextParity</c>.
    /// Off by default.
    /// </summary>
    /// <remarks>
    /// Only a file where every byte has even parity is changed; the ".xat" side file then holds the
    /// parity key, and a later copy back onto the disk puts bit 7 back (RetroIO acts on the key; no
    /// option is needed for that direction). A mixed file is copied as it is and
    /// <see cref="CopyResult.ParityNote"/> says so. The side file is written whenever parity is
    /// taken off, even with <see cref="PreserveNdfsMetadataOnExport"/> off, because without the key
    /// the copy back could not put the parity back.
    /// </remarks>
    public bool StripTextParity { get; set; } = false;

    /// <summary>
    /// Receives progress reports while the file content is copied, or null for no reports.
    /// </summary>
    public IProgress<TransferProgress>? Progress { get; set; }
}

/// <summary>
/// Options for move operations
/// </summary>
public class MoveOptions
{
    /// <summary>
    /// Passed on to the copy step of the move; see <see cref="CopyOptions.TargetNames"/>.
    /// </summary>
    public System.Collections.Generic.IReadOnlyDictionary<string, string>? TargetNames { get; set; }

    /// <summary>
    /// Passed on to the copy step of the move; see <see cref="CopyOptions.Overwrite"/>.
    /// </summary>
    public bool Overwrite { get; set; } = false;

    /// <summary>
    /// Passed on to the copy step of the move; see <see cref="CopyOptions.PreserveProperties"/>.
    /// </summary>
    public bool PreserveProperties { get; set; } = true;

    /// <summary>
    /// See <see cref="CopyOptions.PreserveNdfsMetadataOnExport"/> — a move is a copy-then-delete,
    /// so this flows through to the same sidecar-writing behavior.
    /// </summary>
    public bool PreserveNdfsMetadataOnExport { get; set; } = true;

    /// <summary>
    /// See <see cref="CopyOptions.UseXatMetadataOnImport"/>.
    /// </summary>
    public bool UseXatMetadataOnImport { get; set; } = true;

    /// <summary>
    /// Passed on to the copy step of the move; see <see cref="CopyOptions.StripTextParity"/>. Off by default.
    /// </summary>
    public bool StripTextParity { get; set; } = false;

    /// <summary>
    /// Passed on to the copy step of the move; see <see cref="CopyOptions.Progress"/>.
    /// </summary>
    public IProgress<TransferProgress>? Progress { get; set; }
}

/// <summary>
/// Transfer progress information
/// </summary>
public class TransferProgress
{
    /// <summary>
    /// Number of bytes of the current file transferred so far.
    /// </summary>
    public long BytesTransferred { get; set; }

    /// <summary>
    /// Total size of the current file in bytes.
    /// </summary>
    public long TotalBytes { get; set; }

    /// <summary>
    /// Share of the current file transferred so far, from 0 to 100. Returns 0 when
    /// <see cref="TotalBytes"/> is zero or less.
    /// </summary>
    public double PercentComplete => TotalBytes > 0 ? (BytesTransferred * 100.0 / TotalBytes) : 0;

    /// <summary>
    /// Name of the file being transferred.
    /// </summary>
    public string CurrentFile { get; set; } = string.Empty;
}

/// <summary>
/// Result of a copy operation
/// </summary>
public class CopyResult
{
    /// <summary>
    /// True when the copy finished, or the entry was skipped on purpose (see <see cref="Skipped"/>).
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Why the copy failed, or null when it did not fail.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Names of the source properties that the new file also has, or null when not recorded.
    /// </summary>
    public IReadOnlyList<string>? PreservedProperties { get; set; }

    /// <summary>
    /// Names of the source properties that the new file does not have, or null when not recorded.
    /// </summary>
    public IReadOnlyList<string>? LostProperties { get; set; }

    /// <summary>
    /// True when the entry was intentionally not copied as its own file — currently only for a
    /// ".xat" metadata sidecar consumed by <see cref="CopyOptions.UseXatMetadataOnImport"/> instead
    /// of being written as a separate object. Not a failure: <see cref="Success"/> is still true.
    /// </summary>
    public bool Skipped { get; set; }

    /// <summary>
    /// Why the entry was skipped, or null when <see cref="Skipped"/> is false.
    /// </summary>
    public string? SkipReason { get; set; }

    /// <summary>
    /// Gets or sets where the copy landed, as the target lists it (a driver may change the name
    /// or the folder); null when the copy did not happen.
    /// </summary>
    public string? TargetPath { get; set; }

    /// <summary>
    /// Gets or sets what RetroIO had to say about the parity of this copy (<c>FileCopyResult.ParityNote</c>),
    /// for example that the file was copied unchanged because not every byte has even parity; null
    /// when there is nothing to say.
    /// </summary>
    public string? ParityNote { get; set; }

    /// <summary>
    /// Creates a result for a finished copy.
    /// </summary>
    /// <param name="preserved">
    /// Names of the source properties the new file also has, or null.
    /// </param>
    /// <param name="lost">
    /// Names of the source properties the new file does not have, or null.
    /// </param>
    /// <returns>
    /// A result with <see cref="Success"/> set to true and the two property lists filled in.
    /// </returns>
    public static CopyResult SuccessResult(List<string>? preserved = null, List<string>? lost = null) =>
        new() { Success = true, PreservedProperties = preserved, LostProperties = lost };

    /// <summary>
    /// Creates a result for an entry that was not copied on purpose.
    /// </summary>
    /// <param name="reason">
    /// Why the entry was skipped.
    /// </param>
    /// <returns>
    /// A result with <see cref="Success"/> and <see cref="Skipped"/> set to true and
    /// <see cref="SkipReason"/> set to <paramref name="reason"/>.
    /// </returns>
    public static CopyResult SkippedResult(string reason) =>
        new() { Success = true, Skipped = true, SkipReason = reason };

    /// <summary>
    /// Creates a result for a failed copy.
    /// </summary>
    /// <param name="error">
    /// Why the copy failed.
    /// </param>
    /// <returns>
    /// A result with <see cref="Success"/> set to false and <see cref="ErrorMessage"/> set to
    /// <paramref name="error"/>.
    /// </returns>
    public static CopyResult Failure(string error) =>
        new() { Success = false, ErrorMessage = error };
}

/// <summary>
/// Result of a move operation
/// </summary>
public class MoveResult
{
    /// <summary>
    /// True when the move finished.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Why the move failed, or null when it did not fail.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Creates a result for a finished move.
    /// </summary>
    /// <returns>
    /// A result with <see cref="Success"/> set to true.
    /// </returns>
    public static MoveResult SuccessResult() => new() { Success = true };

    /// <summary>
    /// Creates a result for a failed move.
    /// </summary>
    /// <param name="error">
    /// Why the move failed.
    /// </param>
    /// <returns>
    /// A result with <see cref="Success"/> set to false and <see cref="ErrorMessage"/> set to
    /// <paramref name="error"/>.
    /// </returns>
    public static MoveResult Failure(string error) => new() { Success = false, ErrorMessage = error };
}

/// <summary>
/// Result of a delete operation
/// </summary>
public class DeleteResult
{
    /// <summary>
    /// True when the delete finished.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Why the delete failed, or null when it did not fail.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Creates a result for a finished delete.
    /// </summary>
    /// <returns>
    /// A result with <see cref="Success"/> set to true.
    /// </returns>
    public static DeleteResult SuccessResult() => new() { Success = true };

    /// <summary>
    /// Creates a result for a failed delete.
    /// </summary>
    /// <param name="error">
    /// Why the delete failed.
    /// </param>
    /// <returns>
    /// A result with <see cref="Success"/> set to false and <see cref="ErrorMessage"/> set to
    /// <paramref name="error"/>.
    /// </returns>
    public static DeleteResult Failure(string error) => new() { Success = false, ErrorMessage = error };
}

/// <summary>
/// Result of a rename operation
/// </summary>
public class RenameResult
{
    /// <summary>
    /// True when the rename finished.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Why the rename failed, or null when it did not fail.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Creates a result for a finished rename.
    /// </summary>
    /// <returns>
    /// A result with <see cref="Success"/> set to true.
    /// </returns>
    public static RenameResult SuccessResult() => new() { Success = true };

    /// <summary>
    /// Creates a result for a failed rename.
    /// </summary>
    /// <param name="error">
    /// Why the rename failed.
    /// </param>
    /// <returns>
    /// A result with <see cref="Success"/> set to false and <see cref="ErrorMessage"/> set to
    /// <paramref name="error"/>.
    /// </returns>
    public static RenameResult Failure(string error) => new() { Success = false, ErrorMessage = error };
}

/// <summary>
/// An entry that could not be copied, moved or deleted, with its reason. The two are kept together so that a reason can
/// never end up beside the wrong name.
/// </summary>
/// <param name="Name">
/// The entry's name.
/// </param>
/// <param name="Reason">
/// Why it failed, in words for the user.
/// </param>
public readonly record struct BatchFailure(string Name, string Reason);

/// <summary>
/// Summary result of a multi-entry copy/move/delete. Per-entry failures do not abort the batch —
/// remaining entries are still attempted, and each failure is recorded here.
/// </summary>
public class BatchOperationResult
{
    /// <summary>
    /// Number of entries that were handled without error.
    /// </summary>
    public int SucceededCount { get; set; }

    /// <summary>
    /// The entries that failed, each with its reason, in the order they were tried.
    /// </summary>
    public List<BatchFailure> Failures { get; } = new();

    /// <summary>
    /// Entries intentionally not copied as their own file (see <see cref="CopyResult.Skipped"/>).
    /// Excluded from <see cref="TotalCount"/> — they were never a user-visible transfer to begin
    /// with, so counting them would make "copied X of Y" status text misleading.
    /// </summary>
    public List<string> SkippedNames { get; } = new();

    /// <summary>
    /// Parity notes from the copies that had one (see <see cref="CopyResult.ParityNote"/>), one
    /// line per file, for example a file copied unchanged because it is not all even-parity text.
    /// </summary>
    public List<string> ParityNotes { get; } = new();

    /// <summary>
    /// <see cref="SucceededCount"/> plus the number of <see cref="Failures"/>. Skipped
    /// entries are not counted.
    /// </summary>
    public int TotalCount => SucceededCount + Failures.Count;

    /// <summary>
    /// True when <see cref="Failures"/> is empty.
    /// </summary>
    public bool AllSucceeded => Failures.Count == 0;
}

/// <summary>
/// Manages file operations with property preservation
/// </summary>
public interface IFileOperationsManager
{
    /// <summary>
    /// Copy file from source to target panel
    /// </summary>
    Task<CopyResult> CopyAsync(
        IFileSystemEntry source,
        IFileSystemPanel targetPanel,
        CopyOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Move file from source to target panel
    /// </summary>
    Task<MoveResult> MoveAsync(
        IFileSystemEntry source,
        IFileSystemPanel sourcePanel,
        IFileSystemPanel targetPanel,
        MoveOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete file
    /// </summary>
    Task<DeleteResult> DeleteAsync(
        IFileSystemEntry entry,
        IFileSystemPanel panel,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Rename file
    /// </summary>
    Task<RenameResult> RenameAsync(
        IFileSystemEntry entry,
        IFileSystemPanel panel,
        string newName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Copy multiple entries to the target panel. Continues past per-entry failures; check
    /// <see cref="BatchOperationResult.AllSucceeded"/> and <see cref="BatchOperationResult.Failures"/>
    /// to report which entries failed.
    /// </summary>
    Task<BatchOperationResult> CopyManyAsync(
        IReadOnlyList<IFileSystemEntry> sources,
        IFileSystemPanel targetPanel,
        CopyOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Move multiple entries to the target panel. Continues past per-entry failures.
    /// </summary>
    Task<BatchOperationResult> MoveManyAsync(
        IReadOnlyList<IFileSystemEntry> sources,
        IFileSystemPanel sourcePanel,
        IFileSystemPanel targetPanel,
        MoveOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete multiple entries. Continues past per-entry failures.
    /// </summary>
    Task<BatchOperationResult> DeleteManyAsync(
        IReadOnlyList<IFileSystemEntry> entries,
        IFileSystemPanel panel,
        CancellationToken cancellationToken = default);
}
