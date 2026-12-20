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
using RetroCommander.Core.Logging;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Services;

/// <summary>
/// Whether a source opened by RetroCommander can be used.
/// </summary>
public enum ConnectionState
{
    /// <summary>
    /// The source is open and its last operation reached it.
    /// </summary>
    Connected,

    /// <summary>
    /// The connection was lost and connecting again failed; nothing is tried until the user asks
    /// to reconnect.
    /// </summary>
    Disconnected,

    /// <summary>
    /// The user closed it, or its panel was replaced or closed.
    /// </summary>
    Closed,
}

/// <summary>
/// A RetroIO file source that RetroCommander can open again: it keeps how it was opened, says
/// whether it is connected, reconnects once when the link is lost, and logs what happens.
/// </summary>
/// <remarks>
/// <para><b>The reconnect rule (Ronny, 2026-11-30)</b></para>
/// When an operation fails because the connection or the protocol failed (RetroIO's
/// <see cref="FileSourceError.Protocol"/>), the source is closed and opened again once, with the
/// same settings:
///  - an operation that only reads (a listing, an entry, properties, opening a file to read) is then
///    done again, so the user sees nothing but a line in the log;
///  - an operation that changes something (a write, a delete, a rename, a new folder, a property
///    change) is NOT done again, since it may have reached the server before the link went; it is
///    reported as failed, and the next operation uses the new connection;
///  - when opening again fails, the state becomes <see cref="ConnectionState.Disconnected"/> and
///    every operation is refused until <see cref="ReconnectAsync"/> is asked for.
/// A login given for one folder (<see cref="IUserLogin"/>) is given again after a reconnect.
/// <para><b>No source is named</b></para>
/// It works the same for every kind: RetroIO's error says what failed, and the kind opens itself.
/// </remarks>
public sealed class ConnectedFileSource : IFileSource, IUserLogin
{
    private readonly SourceOpener _open;
    private readonly IRetroCommanderLogger? _log;
    private readonly string _name;
    private readonly List<FolderLoginRecord> _logins = new();
    private readonly SemaphoreSlim _reopen = new(1, 1);
    private IFileSource? _inner;
    private FileSourceDescription _description;
    private ConnectionState _state;

    /// <summary>
    /// Opens a source; called again to reconnect.
    /// </summary>
    /// <param name="cancellationToken">
    /// Stops connecting.
    /// </param>
    /// <returns>
    /// The open source.
    /// </returns>
    public delegate Task<IFileSource> SourceOpener(CancellationToken cancellationToken);

    /// <summary>
    /// Says that <see cref="State"/> changed.
    /// </summary>
    /// <param name="source">
    /// The source.
    /// </param>
    /// <param name="state">
    /// The new state.
    /// </param>
    /// <param name="reason">
    /// Why, in words for the user; null when asked for by the user.
    /// </param>
    public delegate void StateChangedHandler(ConnectedFileSource source, ConnectionState state, string? reason);

    /// <summary>
    /// Raised when <see cref="State"/> changes, on the thread that saw it.
    /// </summary>
    public event StateChangedHandler? StateChanged;

    private ConnectedFileSource(IFileSource first, SourceOpener open, string name, IRetroCommanderLogger? log)
    {
        _inner = first;
        _open = open;
        _name = name;
        _log = log;
        _description = first.Describe();
        _state = ConnectionState.Connected;
    }

    /// <summary>
    /// Gets whether the source can be used now.
    /// </summary>
    public ConnectionState State => _state;

    /// <summary>
    /// Gets the text that names the source in the log, such as <c>sftp://test1@host:22/</c>.
    /// </summary>
    public string Name => _name;

    /// <summary>
    /// Opens a source for the first time.
    /// </summary>
    /// <param name="open">
    /// Opens it; kept to reconnect.
    /// </param>
    /// <param name="name">
    /// The text that names it in the log; it holds no password.
    /// </param>
    /// <param name="log">
    /// The program's log, or null.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops connecting.
    /// </param>
    /// <returns>
    /// The connected source.
    /// </returns>
    /// <exception cref="FileSourceException">
    /// Thrown when RetroIO cannot open it; that is logged too.
    /// </exception>
    public static async Task<ConnectedFileSource> OpenAsync(SourceOpener open, string name, IRetroCommanderLogger? log, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(open);
        IFileSource first;
        try
        {
            first = await open(cancellationToken).ConfigureAwait(false);
        }
        catch (FileSourceException e)
        {
            log?.LogError("Could not connect to " + name + ": " + e.Message, e);
            throw;
        }

        log?.LogInfo("Connected to " + name);
        return new ConnectedFileSource(first, open, name, log);
    }

    /// <summary>
    /// Opens the source again after it was lost or closed.
    /// </summary>
    /// <param name="cancellationToken">
    /// Stops connecting.
    /// </param>
    /// <returns>
    /// A task that completes when the source is connected again.
    /// </returns>
    /// <exception cref="FileSourceException">
    /// Thrown when it cannot be opened; the state is then <see cref="ConnectionState.Disconnected"/>.
    /// </exception>
    public async Task ReconnectAsync(CancellationToken cancellationToken = default)
    {
        await _reopen.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await OpenAgainAsync(null, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _reopen.Release();
        }
    }

    /// <summary>
    /// Closes the connection, as asked for by the user; <see cref="ReconnectAsync"/> opens it again.
    /// </summary>
    public void Disconnect()
    {
        if (_state == ConnectionState.Closed)
            return;

        CloseInner();
        _log?.LogInfo("Disconnected from " + _name);
        SetState(ConnectionState.Closed, null);
    }

    /// <inheritdoc/>
    public FileSourceDescription Describe() => _description;

    /// <inheritdoc/>
    public Task<IReadOnlyList<FileMetadata>> ListAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(path, true, (s, ct) => s.ListAsync(path, ct), cancellationToken);

    /// <inheritdoc/>
    public Task<FileMetadata?> GetEntryAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(path, true, (s, ct) => s.GetEntryAsync(path, ct), cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<string, string>> GetPropertiesAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(path, true, (s, ct) => s.GetPropertiesAsync(path, ct), cancellationToken);

    /// <inheritdoc/>
    public Task<Stream> OpenReadAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(path, true, (s, ct) => s.OpenReadAsync(path, ct), cancellationToken);

    /// <inheritdoc/>
    public Task WriteAsync(string path, Stream content, IReadOnlyDictionary<string, string>? properties = null, CancellationToken cancellationToken = default)
        => RunAsync(path, false, async (s, ct) => { await s.WriteAsync(path, content, properties, ct).ConfigureAwait(false); return true; }, cancellationToken);

    /// <inheritdoc/>
    public Task DeleteAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(path, false, async (s, ct) => { await s.DeleteAsync(path, ct).ConfigureAwait(false); return true; }, cancellationToken);

    /// <inheritdoc/>
    public Task RenameAsync(string fromPath, string toPath, CancellationToken cancellationToken = default)
        => RunAsync(fromPath, false, async (s, ct) => { await s.RenameAsync(fromPath, toPath, ct).ConfigureAwait(false); return true; }, cancellationToken);

    /// <inheritdoc/>
    public Task CreateFolderAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(path, false, async (s, ct) => { await s.CreateFolderAsync(path, ct).ConfigureAwait(false); return true; }, cancellationToken);

    /// <inheritdoc/>
    public Task DeleteFolderAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(path, false, async (s, ct) => { await s.DeleteFolderAsync(path, ct).ConfigureAwait(false); return true; }, cancellationToken);

    /// <inheritdoc/>
    public Task SetPropertiesAsync(string path, IReadOnlyDictionary<string, string> changes, CancellationToken cancellationToken = default)
        => RunAsync(path, false, async (s, ct) => { await s.SetPropertiesAsync(path, changes, ct).ConfigureAwait(false); return true; }, cancellationToken);

    /// <inheritdoc/>
    public string? LoginFolder(string path) => (_inner as IUserLogin)?.LoginFolder(path);

    /// <inheritdoc/>
    public string? LoginUser(string path) => (_inner as IUserLogin)?.LoginUser(path);

    /// <inheritdoc/>
    public async Task LogInAsync(string path, string user, string? password, CancellationToken cancellationToken = default)
    {
        IUserLogin? login = Live() as IUserLogin;
        if (login == null)
            throw new FileSourceException(FileSourceError.NotSupported, path, "This source has no login per folder.");

        await login.LogInAsync(path, user, password, cancellationToken).ConfigureAwait(false);
        _log?.LogInfo("Logging in as " + user + " for " + path + " on " + _name);

        // Kept, so a reconnect logs in the same way again.
        for (int i = _logins.Count - 1; i >= 0; i--)
        {
            if (_logins[i].Path == path)
                _logins.RemoveAt(i);
        }

        _logins.Add(new FolderLoginRecord(path, user, password));
    }

    /// <summary>
    /// Closes the connection for good.
    /// </summary>
    public void Dispose()
    {
        if (_state != ConnectionState.Closed)
        {
            CloseInner();
            _log?.LogInfo("Closed " + _name);
            _state = ConnectionState.Closed;
        }

        _reopen.Dispose();
    }

    private IFileSource Live()
    {
        if (_inner != null && _state == ConnectionState.Connected)
            return _inner;

        string why = _state == ConnectionState.Closed
            ? "The connection to " + _name + " is closed. Reconnect to use it."
            : "The connection to " + _name + " is lost. Reconnect to use it.";
        throw new FileSourceException(FileSourceError.Protocol, string.Empty, why);
    }

    private async Task<T> RunAsync<T>(string path, bool canRepeat, Func<IFileSource, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        IFileSource source = Live();
        try
        {
            return await work(source, cancellationToken).ConfigureAwait(false);
        }
        catch (FileSourceException e) when (e.Error == FileSourceError.Protocol && _state == ConnectionState.Connected)
        {
            _log?.LogWarning("Lost the connection to " + _name + " at " + path + ": " + e.Message + "; connecting again");
            await _reopen.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Another operation may have opened it again while this one waited.
                if (ReferenceEquals(_inner, source) || _inner == null)
                    await OpenAgainAsync(e.Message, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _reopen.Release();
            }

            if (!canRepeat)
            {
                _log?.LogWarning("Not repeated after the reconnect, since it may have reached " + _name + ": the change at " + path);
                throw new FileSourceException(
                    FileSourceError.Protocol,
                    path,
                    "The connection was lost during the change at " + path + ". It is connected again, but the change was not repeated: check whether it was done.",
                    e.SourceCode,
                    e);
            }

            return await work(Live(), cancellationToken).ConfigureAwait(false);
        }
        catch (FileSourceException e)
        {
            _log?.LogWarning(_name + " refused " + path + ": " + e.Message);
            throw;
        }
    }

    // Called with _reopen held.
    private async Task OpenAgainAsync(string? reason, CancellationToken cancellationToken)
    {
        CloseInner();
        try
        {
            IFileSource fresh = await _open(cancellationToken).ConfigureAwait(false);
            for (int i = 0; i < _logins.Count; i++)
            {
                if (fresh is IUserLogin login)
                    await login.LogInAsync(_logins[i].Path, _logins[i].User, _logins[i].Password, cancellationToken).ConfigureAwait(false);
            }

            _inner = fresh;
            _description = fresh.Describe();
        }
        catch (FileSourceException e)
        {
            _log?.LogError("Could not connect to " + _name + " again: " + e.Message, e);
            SetState(ConnectionState.Disconnected, e.Message);
            throw;
        }

        _log?.LogInfo("Connected to " + _name + " again");
        SetState(ConnectionState.Connected, reason);
    }

    private void CloseInner()
    {
        IFileSource? old = _inner;
        _inner = null;
        if (old == null)
            return;

        try
        {
            old.Dispose();
        }
        catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is InvalidOperationException
                                  || e is System.Net.Sockets.SocketException)
        {
            // A connection that is already gone can fail to close; it is still gone, and the
            // failure is written down rather than lost. A socket error counts too: an Econet client
            // logs out when closed, and over a dead link its wait for the answer times out.
            _log?.LogDebug("Closing " + _name + " failed: " + e.Message);
        }
    }

    private void SetState(ConnectionState state, string? reason)
    {
        if (_state == state)
            return;

        _state = state;
        StateChanged?.Invoke(this, state, reason);
    }

    private sealed record FolderLoginRecord(string Path, string User, string? Password);
}
