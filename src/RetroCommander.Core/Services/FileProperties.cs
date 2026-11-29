//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Services
{
    /// <summary>
    /// One property of one file: its value as text and the description RetroIO gives for it.
    /// </summary>
    public sealed class FilePropertyRow
    {
        /// <summary>
        /// Gets the property key, as the driver names it.
        /// </summary>
        public required string Key { get; init; }

        /// <summary>
        /// Gets the description RetroIO gives for the key, or null when the driver has none.
        /// </summary>
        /// <remarks>
        /// RetroIO's own rule test makes every driver describe every key it declares, so null means
        /// a driver broke that rule; the value is then still shown, under its key.
        /// </remarks>
        public OptionDescription? Description { get; init; }

        /// <summary>
        /// Gets the value in RetroIO's one text form (<see cref="OptionDescription.ToText(object)"/>),
        /// empty when the file has no value for the key.
        /// </summary>
        public required string Value { get; init; }

        /// <summary>
        /// Gets the label to show: the description's label, or the key when there is no description.
        /// </summary>
        public string Label => Description?.Label ?? Key;

        /// <summary>
        /// Gets a value indicating whether the property can be changed in place.
        /// </summary>
        public bool CanChange => Description != null && Description.CanChange;

        /// <summary>
        /// Gets the value as a person reads it; see <see cref="FileProperties.Show"/>.
        /// </summary>
        public string Shown => FileProperties.Show(Description, Value);
    }

    /// <summary>
    /// Reads, shows and changes the properties of a file, using only the descriptions RetroIO gives.
    /// </summary>
    /// <remarks>
    /// <para><b>Nothing here knows a format</b></para>
    /// Which properties exist, what they are called, what kind of value each takes, the allowed
    /// values of a choice and whether a property can be changed all come from
    /// <see cref="FileSourceDescription.Properties"/>. The window and the command line build their
    /// view and their editor from the rows this class gives. A property RetroIO describes badly is
    /// fixed in RetroIO, not here.
    /// <para><b>Changing</b></para>
    /// Changes go through <see cref="IFileSource.SetPropertiesAsync"/>, RetroIO's one general call,
    /// which changes the file in place. Each new value is checked against its own description first,
    /// and a key that cannot be changed is refused, so nothing is sent unless every change is allowed.
    /// </remarks>
    public static class FileProperties
    {
        /// <summary>
        /// Reads the properties of one file, in the order RetroIO describes them.
        /// </summary>
        /// <param name="source">
        /// The open disk or server the file is on.
        /// </param>
        /// <param name="path">
        /// The file, as a path within <paramref name="source"/>.
        /// </param>
        /// <param name="cancellationToken">
        /// Stops the read.
        /// </param>
        /// <returns>
        /// One row per described key the file has a value for, plus every changeable key (so a value
        /// the file does not have yet, such as a password, can be set), then any key the driver gave
        /// a value for without describing it.
        /// </returns>
        /// <exception cref="FileSourceException">
        /// Thrown when the file cannot be read.
        /// </exception>
        public static async Task<FilePropertyRow[]> ReadAsync(IFileSource source, string path, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            IReadOnlyList<OptionDescription> described = source.Describe().Properties.PropertyDescriptions;
            IReadOnlyDictionary<string, string> values = await source.GetPropertiesAsync(path, cancellationToken).ConfigureAwait(false);

            List<FilePropertyRow> rows = new List<FilePropertyRow>(described.Count);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < described.Count; i++)
            {
                OptionDescription d = described[i];
                bool has = values.TryGetValue(d.Id, out string? value);
                if (!has && !d.CanChange)
                {
                    continue;
                }

                seen.Add(d.Id);
                rows.Add(new FilePropertyRow { Key = d.Id, Description = d, Value = value ?? string.Empty });
            }

            List<string> rest = new List<string>();
            using (IEnumerator<KeyValuePair<string, string>> e = values.GetEnumerator())
            {
                while (e.MoveNext())
                {
                    if (!seen.Contains(e.Current.Key))
                    {
                        rest.Add(e.Current.Key);
                    }
                }
            }

            rest.Sort(StringComparer.Ordinal);
            for (int i = 0; i < rest.Count; i++)
            {
                rows.Add(new FilePropertyRow { Key = rest[i], Description = null, Value = values[rest[i]] });
            }

            return rows.ToArray();
        }

        /// <summary>
        /// Gives a value as a person reads it, from its description.
        /// </summary>
        /// <param name="description">
        /// The description of the property, or null when there is none.
        /// </param>
        /// <param name="value">
        /// The value in RetroIO's one text form.
        /// </param>
        /// <returns>
        /// "yes" or "no" for a flag, the label of a choice, "(set)" or "(none)" for a secret (a
        /// password is never shown), "(not set)" for an empty value, otherwise the value itself.
        /// </returns>
        public static string Show(OptionDescription? description, string value)
        {
            if (description != null && description.Secret)
            {
                return value.Length == 0 ? "(none)" : "(set)";
            }

            if (value.Length == 0)
            {
                return "(not set)";
            }

            if (description == null)
            {
                return value;
            }

            switch (description.Kind)
            {
                case OptionKind.Flag:
                    return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ? "yes" : "no";
                case OptionKind.Choice:
                    return description.ChoiceLabel(value);
                default:
                    return value;
            }
        }

        /// <summary>
        /// Checks a set of changes against the descriptions, without changing anything.
        /// </summary>
        /// <param name="rows">
        /// The file's rows, from <see cref="ReadAsync"/>.
        /// </param>
        /// <param name="changes">
        /// New values by key, in RetroIO's one text form.
        /// </param>
        /// <returns>
        /// Null when every change is allowed; otherwise what is wrong, naming the property.
        /// </returns>
        public static string? Check(FilePropertyRow[] rows, IReadOnlyDictionary<string, string> changes)
        {
            ArgumentNullException.ThrowIfNull(rows);
            ArgumentNullException.ThrowIfNull(changes);
            using IEnumerator<KeyValuePair<string, string>> e = changes.GetEnumerator();
            while (e.MoveNext())
            {
                FilePropertyRow? row = Find(rows, e.Current.Key);
                if (row == null)
                {
                    return e.Current.Key + ": this file has no such property";
                }

                if (!row.CanChange)
                {
                    return row.Label + " (" + row.Key + "): cannot be changed";
                }

                string? problem = row.Description!.Check(e.Current.Value);
                if (problem != null)
                {
                    return row.Label + " (" + row.Key + "): " + problem;
                }
            }

            return null;
        }

        /// <summary>
        /// Checks a set of changes and, when every one is allowed, applies them to the file in place.
        /// </summary>
        /// <param name="source">
        /// The open disk or server the file is on.
        /// </param>
        /// <param name="path">
        /// The file, as a path within <paramref name="source"/>.
        /// </param>
        /// <param name="changes">
        /// New values by key, in RetroIO's one text form. Empty changes nothing.
        /// </param>
        /// <param name="cancellationToken">
        /// Stops the change.
        /// </param>
        /// <exception cref="ArgumentException">
        /// Thrown when a change is not allowed; the message names the property, and nothing is changed.
        /// </exception>
        /// <exception cref="FileSourceException">
        /// Thrown when the source refuses the change, for example because it is open read-only.
        /// </exception>
        public static async Task ChangeAsync(IFileSource source, string path, IReadOnlyDictionary<string, string> changes, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (changes.Count == 0)
            {
                return;
            }

            FilePropertyRow[] rows = await ReadAsync(source, path, cancellationToken).ConfigureAwait(false);
            string? problem = Check(rows, changes);
            if (problem != null)
            {
                throw new ArgumentException(problem, nameof(changes));
            }

            await source.SetPropertiesAsync(path, changes, cancellationToken).ConfigureAwait(false);
        }

        private static FilePropertyRow? Find(FilePropertyRow[] rows, string key)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                if (string.Equals(rows[i].Key, key, StringComparison.Ordinal))
                {
                    return rows[i];
                }
            }

            return null;
        }
    }
}
