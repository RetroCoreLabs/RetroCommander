//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using System.Threading.Tasks;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;

namespace RetroCommander.Cli
{
    /// <summary>
    /// A disk named on the command line, with an optional path inside it: <c>disk.d64</c>,
    /// <c>disk.d64:HELLO</c>, <c>disk.img:/USER1/FILE.TXT</c>, or a URN such as <c>tnfs://host/</c>.
    /// </summary>
    /// <remarks>
    /// The split between the disk and the path is the first colon whose left part is an existing
    /// file, so a Windows drive letter (<c>C:\disks\a.d64:HELLO</c>) is not taken for one. A URN
    /// (anything with <c>://</c>) is the disk as a whole and is opened at its root.
    /// </remarks>
    internal sealed class DiskTarget : IDisposable
    {
        // The kinds of server and folder RetroIO offers; made once, they hold no connection.
        private static readonly FileSourceConnections Connections = new FileSourceConnections();

        // The image file this target opened itself (for --as), closed in Dispose.
        private FileStream? _stream;

        private DiskTarget(string disk, string path)
        {
            Disk = disk;
            Path = path;
        }

        /// <summary>
        /// Gets the disk image file or URN.
        /// </summary>
        public string Disk { get; }

        /// <summary>
        /// Gets the path inside the disk; <c>/</c> for its root.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Gets a value indicating whether the disk is a URN rather than a file.
        /// </summary>
        public bool IsUrn => Disk.Contains("://", StringComparison.Ordinal);

        /// <summary>
        /// Splits a command-line argument into the disk and the path inside it.
        /// </summary>
        /// <param name="arg">
        /// The argument as typed.
        /// </param>
        /// <returns>
        /// The disk and path.
        /// </returns>
        public static DiskTarget Parse(string arg)
        {
            if (arg.Contains("://", StringComparison.Ordinal))
            {
                // A kind with no folder setting of its own (COSMOS) reaches a folder by moving into it,
                // as a disk does: the address's path becomes the path inside, so cosmos:///D100 opens
                // the top level and the command moves into D100. A kind that has one keeps it.
                if (Connections.TryParseAddress(arg, out RetroIO.Storage.Core.FileSources.IFileSourceKind? kind, out System.Collections.Generic.Dictionary<string, string> values)
                    && values.TryGetValue(RetroIO.Storage.Core.FileSources.ConnectionSettings.PathId, out string? inside)
                    && !HasSetting(kind!, RetroIO.Storage.Core.FileSources.ConnectionSettings.PathId))
                {
                    int sep = arg.IndexOf("://", StringComparison.Ordinal) + 3;
                    int slash = arg.IndexOf('/', sep);
                    int question = arg.IndexOf('?', sep);
                    string top = question < 0 ? arg.Substring(0, slash) : arg.Substring(0, slash) + arg.Substring(question);
                    return new DiskTarget(top, inside.Length == 0 ? "/" : inside);
                }

                return new DiskTarget(arg, "/");
            }

            for (int i = 0; i < arg.Length; i++)
            {
                if (arg[i] != ':' || i == 0)
                {
                    continue;
                }
                string left = arg.Substring(0, i);
                if (File.Exists(left))
                {
                    string inside = arg.Substring(i + 1);
                    return new DiskTarget(left, inside.Length == 0 ? "/" : inside);
                }
            }

            return new DiskTarget(arg, "/");
        }

        /// <summary>
        /// Opens the disk as a panel, the way the window opens it.
        /// </summary>
        /// <param name="options">
        /// The global options: read-only, a layout to open an empty disk as, a partition.
        /// </param>
        /// <param name="write">
        /// True when the command changes the disk; a command that only reads opens it read-only,
        /// so it never takes the write lock another program may need.
        /// </param>
        /// <returns>
        /// The panel, at the disk's root.
        /// </returns>
        /// <exception cref="CliException">
        /// Thrown when the disk does not exist or no driver can open it.
        /// </exception>
        public async Task<IFileSystemPanel> OpenAsync(GlobalOptions options, bool write)
        {
            bool readOnly = options.ReadOnly || !write;
            if (write && options.ReadOnly)
            {
                throw new CliException("this command changes the disk, and --ro was given");
            }

            if (!IsUrn && !File.Exists(Disk))
            {
                throw new CliException("no such disk image: " + Disk);
            }

            if (options.Values.TryGetValue("--layout", out System.Collections.Generic.List<string>? typed))
            {
                return OpenTypedLayout(typed, options.Layout, readOnly);
            }

            if (options.Layout != null)
            {
                return OpenAsLayout(options.Layout, readOnly);
            }

            // A server or folder: the address names one of RetroIO's kinds (FileSourceConnections).
            // RetroIO checks the settings and connects; its message is the CLI's message.
            if (IsUrn && Connections.TryParseAddress(Disk, out RetroIO.Storage.Core.FileSources.IFileSourceKind? kind, out System.Collections.Generic.Dictionary<string, string> values))
            {
                if (readOnly && !values.ContainsKey(RetroIO.Storage.Core.FileSources.ConnectionSettings.ReadOnlyId)
                    && HasSetting(kind!, RetroIO.Storage.Core.FileSources.ConnectionSettings.ReadOnlyId))
                {
                    values[RetroIO.Storage.Core.FileSources.ConnectionSettings.ReadOnlyId] = "true";
                }

                // A kind whose connections share settings (COSMOS: the link to the network of
                // machines) takes them from --link KEY=VALUE, the way the window takes them from its
                // settings dialog; --state names the folder for the small state file it keeps.
                ApplyLinkSettings(kind!, options);

                string? problem = FileSourceConnections.Check(kind!, values);
                if (problem != null)
                {
                    throw new CliException(problem);
                }

                try
                {
                    return await FileSourceConnections.OpenAsync(kind!, values);
                }
                catch (RetroIO.Storage.Core.FileSources.FileSourceException ex)
                {
                    throw new CliException("cannot open " + Disk + ": " + ex.Message);
                }
            }

            string urn = IsUrn ? Disk : "file:///" + System.IO.Path.GetFullPath(Disk).Replace('\\', '/');
            if (options.Partition != null)
            {
                urn += "#" + options.Partition;
            }

            VolumeProviderFactory factory = new VolumeProviderFactory(null, DriverFactoryBuilder.CreateWithAllDrivers());
            try
            {
                return await factory.CreatePanelAsync(urn, readOnly ? MountMode.ReadOnly : MountMode.ReadWrite);
            }
            catch (NotSupportedException ex)
            {
                throw new CliException(ex.Message);
            }
        }

        // --link KEY=VALUE...: the settings a kind shares between all its connections, by RetroIO's
        // ids. A setting not given takes RetroIO's default, as in the window's settings dialog. The
        // kind's own check decides; its message, with the ids it takes, is the CLI's message. Never
        // read from or written to the window's kept settings: the command line says it all.
        private static void ApplyLinkSettings(RetroIO.Storage.Core.FileSources.IFileSourceKind kind, GlobalOptions options)
        {
            string? state = options.Value("--state");
            if (state != null)
            {
                if (kind is not RetroIO.Storage.Core.FileSources.IStatefulKind stateful)
                {
                    throw new CliException("--state is for a source that keeps state; " + kind.Id + " keeps none", usage: true);
                }

                stateful.StateFolder = System.IO.Path.GetFullPath(state);
            }

            options.Values.TryGetValue("--link", out System.Collections.Generic.List<string>? typed);
            if (kind is not RetroIO.Storage.Core.FileSources.ISharedSettingsKind shared)
            {
                if (typed != null)
                {
                    throw new CliException("--link is for a source whose connections share settings; " + kind.Id + " has none", usage: true);
                }

                return;
            }

            System.Collections.Generic.IReadOnlyList<RetroIO.Storage.Core.OptionDescription> known = shared.SharedSettingsOptions;
            string ids = string.Empty;
            for (int i = 0; i < known.Count; i++)
            {
                ids += (i > 0 ? ", " : string.Empty) + known[i].Id;
            }

            System.Collections.Generic.Dictionary<string, string> values = new(StringComparer.Ordinal);
            for (int i = 0; typed != null && i < typed.Count; i++)
            {
                int eq = typed[i].IndexOf('=');
                if (eq <= 0)
                {
                    throw new CliException("--link takes KEY=VALUE, not '" + typed[i] + "'", usage: true);
                }

                string key = typed[i].Substring(0, eq);
                bool found = false;
                for (int k = 0; k < known.Count && !found; k++)
                {
                    found = known[k].Id == key;
                }

                if (!found)
                {
                    throw new CliException("--link has no setting '" + key + "' for " + kind.Id + "; it takes: " + ids, usage: true);
                }

                values[key] = typed[i].Substring(eq + 1);
            }

            for (int i = 0; i < known.Count; i++)
            {
                if (!values.ContainsKey(known[i].Id) && known[i].Default != null)
                {
                    values[known[i].Id] = known[i].Default!;
                }
            }

            string? problem = shared.CheckSharedSettings(values);
            if (problem != null)
            {
                throw new CliException(shared.SharedSettingsName + ": " + problem + " (give them with --link KEY=VALUE; " + kind.Id + " takes: " + ids + ")");
            }

            shared.ApplySharedSettings(values);
        }

        private static bool HasSetting(RetroIO.Storage.Core.FileSources.IFileSourceKind kind, string id)
        {
            for (int i = 0; i < kind.ConnectionOptions.Count; i++)
            {
                if (kind.ConnectionOptions[i].Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        // --layout KEY=VALUE...: the disk opened with a layout typed in, through the form of the
        // driver that offers one (--as FORMAT picks it when several do). The driver checks the
        // image with the values and its refusal is the message.
        private IFileSystemPanel OpenTypedLayout(System.Collections.Generic.List<string> typed, string? format, bool readOnly)
        {
            System.Collections.Generic.List<CustomLayoutForm> forms = LayoutChooser.CustomForms();
            CustomLayoutForm? form = format != null ? LayoutChooser.FindForm(forms, format) : (forms.Count == 1 ? forms[0] : null);
            if (form == null)
            {
                string names = string.Empty;
                for (int i = 0; i < forms.Count; i++)
                {
                    names += (i > 0 ? ", " : string.Empty) + forms[i].FileSystemType;
                }

                throw new CliException(forms.Count == 0
                    ? "no format takes a typed-in layout"
                    : "give --as FORMAT with --layout; formats that take one: " + names);
            }

            System.Collections.Generic.Dictionary<string, string> values = new(StringComparer.Ordinal);
            for (int i = 0; i < typed.Count; i++)
            {
                int eq = typed[i].IndexOf('=');
                if (eq <= 0)
                {
                    throw new CliException("--layout takes KEY=VALUE, not '" + typed[i] + "'", usage: true);
                }

                values[typed[i].Substring(0, eq)] = typed[i].Substring(eq + 1);
            }

            try
            {
                return LayoutChooser.Open(Disk, form.Provider, null, values, readOnly);
            }
            catch (ArgumentException ex)
            {
                throw new CliException("cannot open " + Disk + " with that layout: " + ex.Message);
            }
        }

        // An empty disk whose bytes are the same on several machines cannot be told apart by
        // detection; --as names the layout to open it as, through the driver that describes it.
        private IFileSystemPanel OpenAsLayout(string layout, bool readOnly)
        {
            // First the layouts RetroIO's drivers say fit this disk (see: layouts DISK); they
            // include layouts no blank disk is made for. Then the blank-disk layouts.
            LayoutOffer? offer = LayoutChooser.FindOffer(LayoutChooser.Find(Disk), layout);
            if (offer != null)
            {
                try
                {
                    return LayoutChooser.Open(Disk, offer.Provider, offer.Candidate.Id, null, readOnly);
                }
                catch (ArgumentException ex)
                {
                    throw new CliException("cannot open " + Disk + " as " + layout + ": " + ex.Message);
                }
            }

            BlankImageChoice? choice = Catalogue.FindLayout(layout);
            if (choice == null)
            {
                throw new CliException("no disk layout '" + layout + "' fits this disk; see: layouts " + Disk);
            }

            FileStream stream = new FileStream(
                Disk,
                FileMode.Open,
                readOnly ? FileAccess.Read : FileAccess.ReadWrite,
                readOnly ? FileShare.ReadWrite : FileShare.Read);
            _stream = stream;
            try
            {
                IFileSystemDriver driver = choice.Provider.Mount(stream, readOnly, choice.Layout.Id);
                string urn = "file:///" + System.IO.Path.GetFullPath(Disk).Replace('\\', '/');
                return new DriverAdapterFileSystemPanel("cli", driver, urn);
            }
            catch
            {
                stream.Dispose();
                _stream = null;
                throw;
            }
        }

        /// <summary>
        /// Closes the panel, then the image file if this target opened it.
        /// </summary>
        /// <param name="panel">
        /// The panel <see cref="OpenAsync"/> returned.
        /// </param>
        /// <remarks>
        /// The file is closed here as well as by the driver: whoever opens a file closes it, and
        /// some RetroIO drivers do not close the stream they were given (BUGS.md B1).
        /// </remarks>
        public void Close(IFileSystemPanel panel)
        {
            (panel as IDisposable)?.Dispose();
            Dispose();
        }

        /// <summary>
        /// Closes the image file if this target opened it.
        /// </summary>
        public void Dispose()
        {
            _stream?.Dispose();
            _stream = null;
        }
    }
}
