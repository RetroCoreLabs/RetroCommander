//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Core.Operations;

/// <summary>
/// The name a copied file gets, before the target's own rules for names.
/// </summary>
/// <remarks>
/// The copy itself and the window's "already exists" question both ask here, so the question is
/// about the file that is really written.
/// </remarks>
public static class CopyName
{
    private const string GeosConvertExtension = ".CVT";

    /// <summary>
    /// Gets the name for a copy of a file.
    /// </summary>
    /// <remarks>
    /// A GEOS file is more than one chain of blocks, so RetroIO gives it as one .CVT file, the form
    /// of the GEOS program CONVERT. Anywhere but on a disk that makes a GEOS file of it again, the
    /// copy is named for what it holds. The other way, .CVT comes off when the disk makes a GEOS file
    /// of it: GEOS names have no .CVT, and 16 characters is all a name can hold. A damaged .CVT file
    /// is stored as it is, so it keeps its name; RetroIO tells which it is.
    /// </remarks>
    /// <param name="source">
    /// The file to copy.
    /// </param>
    /// <param name="target">
    /// The panel it goes to.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the reading of a .CVT file.
    /// </param>
    /// <returns>
    /// The file's own name, with .CVT added when the copy is a .CVT file, or taken off when the copy is a GEOS file.
    /// </returns>
    public static async Task<string> ForAsync(IFileSystemEntry source, IFileSystemPanel target, CancellationToken cancellationToken = default)
    {
        bool geos = source.Properties.GetAllProperties().TryGetValue(CommodoreDiskDriver.GeosKey, out object? value) && value is true;
        bool named = source.Name.EndsWith(GeosConvertExtension, StringComparison.OrdinalIgnoreCase);
        bool keepsGeos = KeepsGeosFiles(target);
        if (named && keepsGeos && !geos && !source.IsDirectory && source.Name.Length > GeosConvertExtension.Length)
        {
            using Stream content = await source.OpenReadAsync(cancellationToken);
            using MemoryStream all = new MemoryStream();
            await content.CopyToAsync(all, cancellationToken);
            return CommodoreDiskDriver.IsGeosConvertFile(all.ToArray())
                ? source.Name.Substring(0, source.Name.Length - GeosConvertExtension.Length)
                : source.Name;
        }

        if (!geos || keepsGeos || named)
        {
            return source.Name;
        }

        return source.Name + GeosConvertExtension;
    }

    private static bool KeepsGeosFiles(IFileSystemPanel target)
    {
        return target is DriverAdapterFileSystemPanel { Driver: IExtendedAttributeSupport driver }
            && Array.IndexOf(driver.GetCapabilities().SupportedPropertyKeys, CommodoreDiskDriver.GeosKey) >= 0;
    }
}
