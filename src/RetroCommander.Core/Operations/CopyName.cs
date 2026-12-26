//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;
using RetroIO.Storage.Local.Drivers;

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
    /// copy is named for what it holds.
    /// </remarks>
    /// <param name="source">
    /// The file to copy.
    /// </param>
    /// <param name="target">
    /// The panel it goes to.
    /// </param>
    /// <returns>
    /// The file's own name, with .CVT after it when the copy is a .CVT file.
    /// </returns>
    public static string For(IFileSystemEntry source, IFileSystemPanel target)
    {
        bool geos = source.Properties.GetAllProperties().TryGetValue(CommodoreDiskDriver.GeosKey, out object? value) && value is true;
        if (!geos || KeepsGeosFiles(target) || source.Name.EndsWith(GeosConvertExtension, StringComparison.OrdinalIgnoreCase))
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
