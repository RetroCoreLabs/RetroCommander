//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroCommander.Core.Abstractions;
using RetroCommander.Core.PropertyBags;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Providers;

/// <summary>
/// One file or folder on a RetroIO file source (a folder on this computer or a file server).
/// </summary>
/// <remarks>
/// Nothing here knows which kind of source it is: the name, size, dates and properties come from
/// the source's own listing, and reads and writes go back through the same source.
/// </remarks>
public sealed class FileSourceEntry : IFileSystemEntry
{
    private readonly IFileSource _source;
    private readonly FileMetadata _metadata;
    private readonly PropertyBag _properties = new();

    /// <summary>
    /// Wraps one entry of a listing.
    /// </summary>
    /// <param name="source">
    /// The file source the entry is on.
    /// </param>
    /// <param name="metadata">
    /// The source's description of the entry.
    /// </param>
    public FileSourceEntry(IFileSource source, FileMetadata metadata)
    {
        _source = source;
        _metadata = metadata;

        _properties.SetProperty(StandardProperties.FileName, metadata.Name);
        _properties.SetProperty(StandardProperties.FileSize, metadata.Size);
        _properties.SetProperty(StandardProperties.IsDirectory, metadata.IsDirectory);
        _properties.SetProperty(StandardProperties.CreatedDate, metadata.CreatedTime);
        _properties.SetProperty(StandardProperties.ModifiedDate, metadata.ModifiedTime);
        _properties.SetProperty(StandardProperties.AccessedDate, metadata.AccessedTime);
        using IEnumerator<KeyValuePair<string, object>> e = metadata.Properties.GetEnumerator();
        while (e.MoveNext())
        {
            _properties.SetProperty(e.Current.Key, e.Current.Value);
        }
    }

    /// <summary>
    /// Gets the file source the entry is on.
    /// </summary>
    public IFileSource Source => _source;

    /// <inheritdoc/>
    public string Name => _metadata.Name;

    /// <inheritdoc/>
    public string FullPath => _metadata.Path;

    /// <inheritdoc/>
    public long Size => _metadata.Size;

    /// <inheritdoc/>
    public bool IsDirectory => _metadata.IsDirectory;

    /// <inheritdoc/>
    public DateTime? CreatedDate => _metadata.CreatedTime;

    /// <inheritdoc/>
    public DateTime? ModifiedDate => _metadata.ModifiedTime;

    /// <inheritdoc/>
    public DateTime? AccessedDate => _metadata.AccessedTime;

    /// <inheritdoc/>
    public IPropertyBag Properties => _properties;

    /// <summary>
    /// Opens the file for reading through its source.
    /// </summary>
    /// <param name="cancellationToken">
    /// Token to cancel the open.
    /// </param>
    /// <returns>
    /// A stream with the file's content; the caller disposes it.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the entry is a folder.
    /// </exception>
    public Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        if (IsDirectory)
            throw new InvalidOperationException("Cannot open a folder for reading");

        return _source.OpenReadAsync(_metadata.Path, cancellationToken);
    }

    /// <summary>
    /// Replaces the file's content through its source.
    /// </summary>
    /// <param name="content">
    /// The new content, read from its current position to the end.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the write.
    /// </param>
    /// <returns>
    /// A task that completes when the source has written the file.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the entry is a folder.
    /// </exception>
    public Task WriteAsync(Stream content, CancellationToken cancellationToken = default)
    {
        if (IsDirectory)
            throw new InvalidOperationException("Cannot write to a folder");

        return _source.WriteAsync(_metadata.Path, content, null, cancellationToken);
    }
}
