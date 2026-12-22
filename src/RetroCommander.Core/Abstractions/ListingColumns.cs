//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Abstractions;

/// <summary>
/// The file properties a file list shows for one volume, and their text, as the volume's file system declares
/// them (<see cref="OptionDescription.Listing"/>).
/// </summary>
/// <remarks>
/// Nothing here names a file system: a UNIX disk gets a Mode column, a device's major and minor number in the
/// size column and a link's target after its name because RetroIO's UNIX drivers say so. The window's panes
/// and the command line's ls -l both use this, so they show the same.
/// </remarks>
public sealed class ListingColumns
{
    /// <summary>
    /// A volume whose file system shows nothing extra.
    /// </summary>
    public static readonly ListingColumns None = new ListingColumns(Array.Empty<OptionDescription>(), null, null, null);

    private readonly IPropertyTextForm? _form;

    private ListingColumns(IReadOnlyList<OptionDescription> columns, OptionDescription? inSize, OptionDescription? afterName, IPropertyTextForm? form)
    {
        Columns = columns;
        InSizeColumn = inSize;
        AfterName = afterName;
        _form = form;
    }

    /// <summary>
    /// Gets the properties shown as columns of their own, in the file system's order.
    /// </summary>
    public IReadOnlyList<OptionDescription> Columns { get; }

    /// <summary>
    /// Gets the property shown in the size column in place of the size, for the files that have it, or null.
    /// </summary>
    public OptionDescription? InSizeColumn { get; }

    /// <summary>
    /// Gets the property shown after the name as "name -> text", or null.
    /// </summary>
    public OptionDescription? AfterName { get; }

    /// <summary>
    /// Works out what a panel's file system shows in a file list.
    /// </summary>
    /// <param name="panel">
    /// The panel.
    /// </param>
    /// <returns>
    /// The columns; <see cref="None"/> for a panel whose file system declares none.
    /// </returns>
    public static ListingColumns For(IFileSystemPanel? panel)
    {
        if (panel is not DriverAdapterFileSystemPanel adapter || adapter.Driver is not IExtendedAttributeSupport xa)
        {
            return None;
        }

        FileSystemCapabilities capabilities = xa.GetCapabilities();
        if (!capabilities.SupportsExtendedAttributes)
        {
            return None;
        }

        List<OptionDescription> columns = new List<OptionDescription>();
        OptionDescription? inSize = null;
        OptionDescription? afterName = null;
        IReadOnlyList<OptionDescription> all = capabilities.PropertyDescriptions;
        for (int i = 0; i < all.Count; i++)
        {
            switch (all[i].Listing)
            {
                case ListingPlace.Column:
                    columns.Add(all[i]);
                    break;
                case ListingPlace.InSizeColumn:
                    inSize ??= all[i];
                    break;
                case ListingPlace.AfterName:
                    afterName ??= all[i];
                    break;
            }
        }

        if (columns.Count == 0 && inSize == null && afterName == null)
        {
            return None;
        }

        return new ListingColumns(columns, inSize, afterName, adapter.Driver as IPropertyTextForm);
    }

    /// <summary>
    /// Gives an entry's value of one property as the file system writes it, or an empty string when the entry
    /// does not have it.
    /// </summary>
    /// <param name="entry">
    /// The entry.
    /// </param>
    /// <param name="property">
    /// The property.
    /// </param>
    /// <returns>
    /// The text.
    /// </returns>
    public string Text(IFileSystemEntry entry, OptionDescription property)
    {
        IReadOnlyDictionary<string, object?> all = entry.Properties.GetAllProperties();
        if (!all.TryGetValue(property.Id, out object? value) || value == null)
        {
            return string.Empty;
        }

        if (_form != null)
        {
            Dictionary<string, object> bag = new Dictionary<string, object>();
            using IEnumerator<KeyValuePair<string, object?>> e = all.GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current.Value != null)
                {
                    bag[e.Current.Key] = e.Current.Value;
                }
            }

            string? shown = _form.PropertyText(property.Id, bag);
            if (shown != null)
            {
                return shown;
            }
        }

        return OptionDescription.ToText(value);
    }

    /// <summary>
    /// Gives the size column's text for an entry when a property takes its place, or null to show the size.
    /// </summary>
    /// <param name="entry">
    /// The entry.
    /// </param>
    /// <returns>
    /// The text (a device's "major, minor"), or null.
    /// </returns>
    public string? SizeText(IFileSystemEntry entry)
    {
        if (InSizeColumn == null)
        {
            return null;
        }

        string text = Text(entry, InSizeColumn);
        return text.Length == 0 ? null : text;
    }

    /// <summary>
    /// Gives the text to put after an entry's name (" -> target"), or an empty string.
    /// </summary>
    /// <param name="entry">
    /// The entry.
    /// </param>
    /// <returns>
    /// The text.
    /// </returns>
    public string NameSuffix(IFileSystemEntry entry)
    {
        if (AfterName == null)
        {
            return string.Empty;
        }

        string text = Text(entry, AfterName);
        return text.Length == 0 ? string.Empty : " -> " + text;
    }
}
