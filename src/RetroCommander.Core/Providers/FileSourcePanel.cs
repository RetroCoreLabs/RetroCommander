//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroCommander.Core.Abstractions;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Providers;

/// <summary>
/// A panel over any RetroIO file source: a file server (FTP, SFTP, TNFS, Econet, ...) or a folder.
/// </summary>
/// <remarks>
/// <para>
/// The panel names no kind of source. Everything it shows and every change it makes goes through
/// <see cref="IFileSource"/>, so a server kind added to RetroIO appears here without a change.
/// </para>
/// <para>
/// The panel owns the source: disposing the panel closes the connection.
/// </para>
/// </remarks>
public sealed class FileSourcePanel : IFileSystemPanel, IDisposable
{
    private readonly IFileSource _source;
    private readonly FileSourceDescription _description;
    private readonly List<IFileSystemEntry> _entries = new();
    private readonly List<IFileSystemEntry> _selectedEntries = new();
    private string _currentPath = "/";
    private int _selectedIndex;

    /// <summary>
    /// Creates a panel over an open file source, starting at its top folder.
    /// </summary>
    /// <param name="id">
    /// The panel ID.
    /// </param>
    /// <param name="source">
    /// The open source. The panel owns it from now on.
    /// </param>
    /// <param name="volumeUrn">
    /// A text that names where the panel's files are, shown to the user. It holds no password.
    /// </param>
    /// <param name="isRemote">
    /// True when the source is a server (RetroIO's kind group says so).
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="source"/> is null.
    /// </exception>
    public FileSourcePanel(string id, IFileSource source, string volumeUrn, bool isRemote)
    {
        IsRemote = isRemote;
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _description = source.Describe();
        Id = id;
        VolumeUrn = volumeUrn;
    }

    /// <summary>
    /// Gets the file source the panel shows.
    /// </summary>
    public IFileSource Source => _source;

    /// <inheritdoc/>
    public string Id { get; }

    /// <inheritdoc/>
    public string VolumeUrn { get; }

    /// <inheritdoc/>
    public string CurrentPath => _currentPath;

    /// <summary>
    /// Gets the panel title: the source's name and the current folder.
    /// </summary>
    public string DisplayName => _description.Name + " - " + _currentPath;

    /// <summary>
    /// Gets the kind of source, as RetroIO names it (for example <c>sftp</c>).
    /// </summary>
    public string FileSystemType => _description.Kind;

    /// <inheritdoc/>
    public IReadOnlyList<IFileSystemEntry> Entries => _entries;

    /// <summary>
    /// Gets or sets the entry at <see cref="SelectedIndex"/>, or null if the index is outside the list.
    /// </summary>
    /// <remarks>
    /// Setting an entry that is not in <see cref="Entries"/>, or null, leaves the selection unchanged.
    /// </remarks>
    public IFileSystemEntry? SelectedEntry
    {
        get => _selectedIndex >= 0 && _selectedIndex < _entries.Count ? _entries[_selectedIndex] : null;
        set
        {
            if (value != null)
            {
                int index = _entries.IndexOf(value);
                if (index >= 0)
                    _selectedIndex = index;
            }
        }
    }

    /// <summary>
    /// Gets or sets all selected entries. Setting copies the given entries; null clears the list.
    /// </summary>
    public IReadOnlyList<IFileSystemEntry> SelectedEntries
    {
        get => _selectedEntries;
        set
        {
            _selectedEntries.Clear();
            if (value != null)
            {
                for (int i = 0; i < value.Count; i++)
                {
                    _selectedEntries.Add(value[i]);
                }
            }
        }
    }

    /// <summary>
    /// Gets or sets the index of the selected entry, kept inside the list and never below 0.
    /// </summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set => _selectedIndex = Math.Max(0, Math.Min(value, _entries.Count - 1));
    }

    /// <summary>
    /// Gets whether the source refuses changes, as the source itself says.
    /// </summary>
    public bool IsReadOnly => _description.IsReadOnly;

    /// <summary>
    /// Gets true when the source is a server rather than something on this computer, as the kind's group says.
    /// </summary>
    public bool IsRemote { get; }

    /// <summary>
    /// Gets the connection the panel's source keeps, when it was opened through
    /// <see cref="RetroCommander.Core.Services.FileSourceConnections"/>; null for a source given as it is.
    /// </summary>
    /// <remarks>
    /// It says whether the source is connected, and can disconnect and reconnect it.
    /// </remarks>
    public RetroCommander.Core.Services.ConnectedFileSource? Connection => _source as RetroCommander.Core.Services.ConnectedFileSource;

    /// <summary>
    /// Lists the current folder again.
    /// </summary>
    /// <param name="cancellationToken">
    /// Token to cancel the listing.
    /// </param>
    /// <returns>
    /// A task that completes when <see cref="Entries"/> holds the new listing.
    /// </returns>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<FileMetadata> list = await _source.ListAsync(_currentPath, cancellationToken).ConfigureAwait(false);
        _entries.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            _entries.Add(new FileSourceEntry(_source, list[i]));
        }

        if (_selectedIndex >= _entries.Count)
            _selectedIndex = Math.Max(0, _entries.Count - 1);
    }

    /// <summary>
    /// Makes <paramref name="path"/> the current folder and lists it.
    /// </summary>
    /// <param name="path">
    /// The folder to show; tidied to one spelling first (see <see cref="DriverAdapterFileSystemPanel"/>).
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the listing.
    /// </param>
    /// <returns>
    /// A task that completes when the folder is listed.
    /// </returns>
    public async Task NavigateAsync(string path, CancellationToken cancellationToken = default)
    {
        // A folder that cannot be listed (a refused login, a lost connection) leaves the panel
        // where it was, with its own entries, instead of naming the new folder over the old list.
        string before = _currentPath;
        int selected = _selectedIndex;
        _currentPath = DriverAdapterFileSystemPanel.Tidy(this, path);
        _selectedIndex = 0;
        try
        {
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            _currentPath = before;
            _selectedIndex = selected;
            throw;
        }
    }

    /// <summary>
    /// Tells whether there is a parent folder.
    /// </summary>
    /// <returns>
    /// False at the top folder; otherwise true.
    /// </returns>
    public bool CanNavigateUp() => _currentPath != "/";

    /// <summary>
    /// Goes up one folder and lists it.
    /// </summary>
    /// <param name="cancellationToken">
    /// Token to cancel the listing.
    /// </param>
    /// <returns>
    /// A task that completes when the parent folder is listed.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown at the top folder.
    /// </exception>
    public Task NavigateUpAsync(CancellationToken cancellationToken = default)
    {
        if (!CanNavigateUp())
            throw new InvalidOperationException("Already at the top folder");

        int lastSlash = _currentPath.LastIndexOf('/');
        _currentPath = lastSlash <= 0 ? "/" : _currentPath.Substring(0, lastSlash);
        return RefreshAsync(cancellationToken);
    }

    /// <summary>
    /// Opens a folder entry.
    /// </summary>
    /// <param name="entry">
    /// The folder to open.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the listing.
    /// </param>
    /// <returns>
    /// A task that completes when the folder is listed.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <paramref name="entry"/> is a file.
    /// </exception>
    public Task NavigateIntoAsync(IFileSystemEntry entry, CancellationToken cancellationToken = default)
    {
        if (!entry.IsDirectory)
            throw new InvalidOperationException("Cannot open a file as a folder");

        return NavigateAsync(entry.FullPath, cancellationToken);
    }

    /// <summary>
    /// Writes a new file into the current folder, then lists the folder again.
    /// </summary>
    /// <remarks>
    /// The file's own properties are not passed on here. Properties travel in .xat side files
    /// when copying to a source that has none (the rule for .xat side files).
    /// </remarks>
    /// <param name="name">
    /// The new file's name.
    /// </param>
    /// <param name="content">
    /// The content, streamed to the source from its current position to the end.
    /// </param>
    /// <param name="properties">
    /// Not passed on; see the remarks.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the write and the listing.
    /// </param>
    /// <returns>
    /// The new file as the source lists it.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the source does not list the file after writing it.
    /// </exception>
    public async Task<IFileSystemEntry> CreateFileAsync(
        string name,
        Stream content,
        IPropertyBag? properties = null,
        CancellationToken cancellationToken = default)
    {
        string path = Child(name);
        await _source.WriteAsync(path, content, null, cancellationToken).ConfigureAwait(false);
        FileMetadata? metadata = await _source.GetEntryAsync(path, cancellationToken).ConfigureAwait(false);
        if (metadata == null)
            throw new InvalidOperationException("The file '" + name + "' was written but the source does not list it.");

        await RefreshAsync(cancellationToken).ConfigureAwait(false);
        return new FileSourceEntry(_source, metadata);
    }

    /// <summary>
    /// Makes a folder in the current folder, then lists the folder again.
    /// </summary>
    /// <param name="name">
    /// The new folder's name.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the work.
    /// </param>
    /// <returns>
    /// The new folder as the source lists it.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the source does not list the folder after making it.
    /// </exception>
    public async Task<IFileSystemEntry> CreateDirectoryAsync(string name, CancellationToken cancellationToken = default)
    {
        string path = Child(name);
        await _source.CreateFolderAsync(path, cancellationToken).ConfigureAwait(false);
        FileMetadata? metadata = await _source.GetEntryAsync(path, cancellationToken).ConfigureAwait(false);
        if (metadata == null)
            throw new InvalidOperationException("The folder '" + name + "' was made but the source does not list it.");

        await RefreshAsync(cancellationToken).ConfigureAwait(false);
        return new FileSourceEntry(_source, metadata);
    }

    /// <summary>
    /// Deletes a file, or an empty folder. The listing is not refreshed.
    /// </summary>
    /// <param name="entry">
    /// The file or folder to delete.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the delete.
    /// </param>
    /// <returns>
    /// A task that completes when the source has deleted it.
    /// </returns>
    public Task DeleteAsync(IFileSystemEntry entry, CancellationToken cancellationToken = default)
    {
        return entry.IsDirectory
            ? _source.DeleteFolderAsync(entry.FullPath, cancellationToken)
            : _source.DeleteAsync(entry.FullPath, cancellationToken);
    }

    /// <summary>
    /// Renames an entry inside its own folder, then lists the folder again.
    /// </summary>
    /// <param name="entry">
    /// The entry to rename.
    /// </param>
    /// <param name="newName">
    /// The new name, without a folder.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel the work.
    /// </param>
    /// <returns>
    /// A task that completes when the folder is listed again.
    /// </returns>
    public async Task RenameAsync(IFileSystemEntry entry, string newName, CancellationToken cancellationToken = default)
    {
        string from = entry.FullPath;
        int lastSlash = from.LastIndexOf('/');
        string folder = lastSlash <= 0 ? "/" : from.Substring(0, lastSlash);
        string to = folder == "/" ? "/" + newName : folder + "/" + newName;
        await _source.RenameAsync(from, to, cancellationToken).ConfigureAwait(false);
        await RefreshAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Closes the source, and with it any connection to a server.
    /// </summary>
    public void Dispose() => _source.Dispose();

    private string Child(string name) => _currentPath == "/" ? "/" + name : _currentPath + "/" + name;
}
