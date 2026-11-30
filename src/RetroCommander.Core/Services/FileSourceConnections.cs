//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;
using RetroIO.Storage.Providers.FileSources;

namespace RetroCommander.Core.Services;

/// <summary>
/// The kinds of file source RetroIO offers a file manager (a folder, FTP, SFTP, TNFS, Econet, ...)
/// and how to open one into a panel.
/// </summary>
/// <remarks>
/// RetroCommander names no kind here. The list, each kind's name and description, and the
/// settings each one needs all come from RetroIO's registry; a kind RetroIO marks as not for a
/// file manager is left out (Azure, Ronny 2026-11-29).
/// </remarks>
public sealed class FileSourceConnections
{
    private readonly List<IFileSourceKind> _offered = new();

    /// <summary>
    /// Creates the list from every kind RetroIO's file-source package registers.
    /// </summary>
    public FileSourceConnections()
        : this(FileSourceKinds.AddTo(new FileSourceKindRegistry()))
    {
    }

    /// <summary>
    /// Creates the list from the given registry, keeping only the kinds offered in a file manager.
    /// </summary>
    /// <param name="registry">
    /// The registry to take the kinds from.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="registry"/> is null.
    /// </exception>
    public FileSourceConnections(FileSourceKindRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        IReadOnlyList<IFileSourceKind> kinds = registry.Kinds;
        for (int i = 0; i < kinds.Count; i++)
        {
            if (kinds[i].OfferInFileManager)
            {
                _offered.Add(kinds[i]);
            }
        }
    }

    /// <summary>
    /// Gets the kinds to offer, in RetroIO's order.
    /// </summary>
    public IReadOnlyList<IFileSourceKind> Offered => _offered;

    /// <summary>
    /// Finds an offered kind by its id, ignoring case.
    /// </summary>
    /// <param name="id">
    /// The kind's id, for example <c>sftp</c>.
    /// </param>
    /// <returns>
    /// The kind, or null when no offered kind has that id.
    /// </returns>
    public IFileSourceKind? Find(string id)
    {
        for (int i = 0; i < _offered.Count; i++)
        {
            if (string.Equals(_offered[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return _offered[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Checks every setting against its description before anything is sent.
    /// </summary>
    /// <param name="kind">
    /// The kind the settings are for.
    /// </param>
    /// <param name="values">
    /// The settings by id; one left out takes its default.
    /// </param>
    /// <returns>
    /// Null when every value is accepted; otherwise a message that names the setting.
    /// </returns>
    public static string? Check(IFileSourceKind kind, IReadOnlyDictionary<string, string> values)
    {
        IReadOnlyList<OptionDescription> options = kind.ConnectionOptions;
        for (int i = 0; i < options.Count; i++)
        {
            OptionDescription d = options[i];
            string value = values.TryGetValue(d.Id, out string? v) && v != null ? v : d.Default;
            string? problem = d.Check(value);
            if (problem != null)
            {
                return d.Label + ": " + problem;
            }
        }

        return null;
    }

    /// <summary>
    /// Opens a source of the given kind and puts it in a new panel, listing its top folder.
    /// </summary>
    /// <remarks>
    /// RetroIO connects at once, so a wrong host, port or password fails here, not on the first listing.
    /// </remarks>
    /// <param name="kind">
    /// The kind to open.
    /// </param>
    /// <param name="values">
    /// The settings by id.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel connecting.
    /// </param>
    /// <returns>
    /// The panel, which owns the open source.
    /// </returns>
    /// <exception cref="FileSourceException">
    /// Thrown when RetroIO refuses a setting or cannot connect.
    /// </exception>
    public static async Task<FileSourcePanel> OpenAsync(
        IFileSourceKind kind,
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken = default)
    {
        return await OpenAsync(kind, values, null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens a source of the given kind and puts it in a new panel, writing what happens to a log.
    /// </summary>
    /// <remarks>
    /// The source is kept as a <see cref="ConnectedFileSource"/>: it says whether it is connected,
    /// reconnects once with the same settings when the link is lost, and logs connect, disconnect,
    /// refusals and errors. The settings are copied and kept in memory only, to reconnect.
    /// </remarks>
    /// <param name="kind">
    /// The kind to open.
    /// </param>
    /// <param name="values">
    /// The settings by id.
    /// </param>
    /// <param name="log">
    /// The program's log, or null for none.
    /// </param>
    /// <param name="cancellationToken">
    /// Token to cancel connecting.
    /// </param>
    /// <returns>
    /// The panel, which owns the open source.
    /// </returns>
    /// <exception cref="FileSourceException">
    /// Thrown when RetroIO refuses a setting or cannot connect.
    /// </exception>
    public static async Task<FileSourcePanel> OpenAsync(
        IFileSourceKind kind,
        IReadOnlyDictionary<string, string> values,
        RetroCommander.Core.Logging.IRetroCommanderLogger? log,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> kept = new(values);
        ConnectedFileSource source = await ConnectedFileSource.OpenAsync(
            ct => kind.OpenAsync(kept, ct), Describe(kind, kept), log, cancellationToken).ConfigureAwait(false);
        FileSourcePanel panel;
        try
        {
            panel = new FileSourcePanel(
                Guid.NewGuid().ToString(), source, Describe(kind, values), kind.Group == FileSourceGroup.Server);
            await panel.RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            source.Dispose();
            throw;
        }

        return panel;
    }

    /// <summary>
    /// Builds the text that says where a source is, for the title and the status line.
    /// </summary>
    /// <remarks>
    /// Only RetroIO's shared settings are used (user, host, port, folder). A secret setting is never
    /// part of it.
    /// </remarks>
    /// <param name="kind">
    /// The kind of source.
    /// </param>
    /// <param name="values">
    /// The settings by id.
    /// </param>
    /// <returns>
    /// For example <c>sftp://ronny@server:22/home</c>, or <c>local:///E:/Disks</c> for a folder.
    /// </returns>
    public static string Describe(IFileSourceKind kind, IReadOnlyDictionary<string, string> values)
    {
        string user = Value(kind, values, ConnectionSettings.UserId);
        string host = Value(kind, values, ConnectionSettings.HostId);
        string port = Value(kind, values, ConnectionSettings.PortId);
        string path = Value(kind, values, ConnectionSettings.PathId).Replace('\\', '/');
        if (path.Length > 0 && path[0] != '/')
        {
            path = "/" + path;
        }

        string where = host;
        if (user.Length > 0 && host.Length > 0)
        {
            where = user + "@" + host;
        }

        if (port.Length > 0 && host.Length > 0)
        {
            where += ":" + port;
        }

        return kind.Id + "://" + where + path;
    }

    /// <summary>
    /// Reads an address such as <c>sftp://ronny@server:2222/home?host_key_check=accept-new</c> into
    /// a kind and its settings.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The part before <c>://</c> is RetroIO's id for the kind. The rest fills RetroIO's shared
    /// settings: user (and a password after a colon), host, port and folder. Any other setting the
    /// kind describes goes after <c>?</c> as <c>id=value</c>, several joined by an ampersand; a value may
    /// use %-escapes. Nothing here names a kind, so a kind RetroIO adds is reachable at once.
    /// </para>
    /// <para>
    /// A setting the kind does not have is left in for RetroIO to refuse with its own message.
    /// </para>
    /// </remarks>
    /// <param name="address">
    /// The address as typed.
    /// </param>
    /// <param name="kind">
    /// The kind, when the address names one that is offered.
    /// </param>
    /// <param name="values">
    /// The settings by id.
    /// </param>
    /// <returns>
    /// False when the address has no <c>://</c> or its kind is not offered.
    /// </returns>
    public bool TryParseAddress(string address, out IFileSourceKind? kind, out Dictionary<string, string> values)
    {
        values = new Dictionary<string, string>(StringComparer.Ordinal);
        kind = null;
        int sep = address.IndexOf("://", StringComparison.Ordinal);
        if (sep <= 0)
        {
            return false;
        }

        kind = Find(address.Substring(0, sep));
        if (kind == null)
        {
            return false;
        }

        string rest = address.Substring(sep + 3);
        int question = rest.IndexOf('?');
        if (question >= 0)
        {
            string[] pairs = rest.Substring(question + 1).Split('&', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < pairs.Length; i++)
            {
                int eq = pairs[i].IndexOf('=');
                string id = eq < 0 ? pairs[i] : pairs[i].Substring(0, eq);
                values[Uri.UnescapeDataString(id)] = eq < 0 ? string.Empty : Uri.UnescapeDataString(pairs[i].Substring(eq + 1));
            }

            rest = rest.Substring(0, question);
        }

        int slash = rest.IndexOf('/');
        string authority = slash < 0 ? rest : rest.Substring(0, slash);
        string path = slash < 0 ? string.Empty : rest.Substring(slash);

        int at = authority.LastIndexOf('@');
        if (at >= 0)
        {
            string userInfo = authority.Substring(0, at);
            authority = authority.Substring(at + 1);
            int colon = userInfo.IndexOf(':');
            values[ConnectionSettings.UserId] = Uri.UnescapeDataString(colon < 0 ? userInfo : userInfo.Substring(0, colon));
            if (colon >= 0)
            {
                values[ConnectionSettings.PasswordId] = Uri.UnescapeDataString(userInfo.Substring(colon + 1));
            }
        }

        int portColon = authority.LastIndexOf(':');
        if (portColon >= 0)
        {
            values[ConnectionSettings.PortId] = authority.Substring(portColon + 1);
            authority = authority.Substring(0, portColon);
        }

        if (authority.Length > 0)
        {
            values[ConnectionSettings.HostId] = authority;
        }

        // A folder on this computer is written local:///E:/Disks; the folder is then E:/Disks.
        if (authority.Length == 0 && path.Length > 2 && path[2] == ':')
        {
            path = path.Substring(1);
        }

        if (path.Length > 0)
        {
            values[ConnectionSettings.PathId] = Uri.UnescapeDataString(path);
        }

        return true;
    }

    // A setting's value as given, or its default; empty when the kind has no such setting.
    private static string Value(IFileSourceKind kind, IReadOnlyDictionary<string, string> values, string id)
    {
        IReadOnlyList<OptionDescription> options = kind.ConnectionOptions;
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i].Id == id)
            {
                if (options[i].Secret)
                {
                    return string.Empty;
                }

                return values.TryGetValue(id, out string? v) && !string.IsNullOrEmpty(v) ? v : options[i].Default;
            }
        }

        return string.Empty;
    }
}
