//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Text.Json;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;
using RetroIO.Storage.Local;

namespace RetroCommander.Core.Services;

/// <summary>
/// One machine layout a disk image may be: RetroIO's candidate, and the driver that offered it.
/// </summary>
public sealed class LayoutOffer
{
    /// <summary>
    /// Gets the driver provider that lists the layout and opens the image with it.
    /// </summary>
    public required ILayoutChoice Provider { get; init; }

    /// <summary>
    /// Gets the provider's format name, for example <c>CPM</c>.
    /// </summary>
    public required string FileSystemType { get; init; }

    /// <summary>
    /// Gets RetroIO's description of the layout: id, machine, name, how sure, and why.
    /// </summary>
    public required LayoutCandidate Candidate { get; init; }
}

/// <summary>
/// One driver's form for typing a layout in: the driver, its format name and its own description.
/// </summary>
public sealed class CustomLayoutForm
{
    /// <summary>
    /// Gets the driver that describes the settings and opens the image with them.
    /// </summary>
    public required ILayoutChoice Provider { get; init; }

    /// <summary>
    /// Gets the driver's format name, for example <c>CPM</c>.
    /// </summary>
    public required string FileSystemType { get; init; }

    /// <summary>
    /// Gets the driver's own description of its format.
    /// </summary>
    public required string Description { get; init; }
}

/// <summary>
/// Asks every driver that can choose a layout which layouts fit a disk image, and opens the
/// image with the one chosen.
/// </summary>
/// <remarks>
/// <para>
/// Some disks look the same on several machines: a blank 200 KB CP/M disk can be a Kaypro, an
/// Osborne or a TIKI-100. RetroIO's drivers that know this implement <see cref="ILayoutChoice"/>;
/// the list, the names, the certainty and the reason all come from them. Nothing here names a
/// machine or a format.
/// </para>
/// <para>
/// The user is asked only when it is not clear: when there is more than one offer, or when the
/// only one is not <see cref="LayoutCertainty.Sure"/>.
/// </para>
/// </remarks>
public static class LayoutChooser
{
    /// <summary>
    /// Lists the layouts that fit an image, the surest first.
    /// </summary>
    /// <param name="imagePath">
    /// The image file. It is opened for reading only, and closed again.
    /// </param>
    /// <returns>
    /// The offers; empty when no driver that chooses layouts recognises the image.
    /// </returns>
    public static List<LayoutOffer> Find(string imagePath)
    {
        List<LayoutOffer> offers = new();
        DriverFactory factory = DriverFactoryBuilder.CreateWithAllDrivers();
        string[] types = factory.GetRegisteredTypes();
        for (int t = 0; t < types.Length; t++)
        {
            if (factory.GetProvider(types[t]) is not ILayoutChoice chooser)
            {
                continue;
            }

            IReadOnlyList<LayoutCandidate> found;
            using (FileStream stream = SharedFileRetry.Open(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                found = chooser.FindLayouts(stream);
            }

            for (int i = 0; i < found.Count; i++)
            {
                offers.Add(new LayoutOffer { Provider = chooser, FileSystemType = types[t], Candidate = found[i] });
            }
        }

        // Surest first; the order each driver gave is kept within one certainty.
        List<LayoutOffer> sorted = new(offers.Count);
        for (int c = (int)LayoutCertainty.Sure; c <= (int)LayoutCertainty.Possible; c++)
        {
            for (int i = 0; i < offers.Count; i++)
            {
                if ((int)offers[i].Candidate.Certainty == c)
                {
                    sorted.Add(offers[i]);
                }
            }
        }

        return sorted;
    }

    /// <summary>
    /// Lists every driver that lets a layout be typed in, for a disk no candidate fits.
    /// </summary>
    /// <remarks>
    /// No test is made of whether a form applies to an image: the driver checks the image itself
    /// when it is opened with the typed-in settings, and its refusal says why (RetroIO, 2026-11-29).
    /// </remarks>
    /// <returns>
    /// One form per such driver, with the driver's own name and description.
    /// </returns>
    public static List<CustomLayoutForm> CustomForms()
    {
        List<CustomLayoutForm> forms = new();
        DriverFactory factory = DriverFactoryBuilder.CreateWithAllDrivers();
        string[] types = factory.GetRegisteredTypes();
        for (int t = 0; t < types.Length; t++)
        {
            IFileSystemDriverProvider? provider = factory.GetProvider(types[t]);
            if (provider is ILayoutChoice chooser && chooser.CustomLayoutOptions.Count > 0)
            {
                forms.Add(new CustomLayoutForm { Provider = chooser, FileSystemType = types[t], Description = provider.Description });
            }
        }

        return forms;
    }

    /// <summary>
    /// Finds the form of a format, ignoring case.
    /// </summary>
    /// <param name="forms">
    /// The forms to look in.
    /// </param>
    /// <param name="fileSystemType">
    /// The format name.
    /// </param>
    /// <returns>
    /// The form, or null.
    /// </returns>
    public static CustomLayoutForm? FindForm(IReadOnlyList<CustomLayoutForm> forms, string fileSystemType)
    {
        for (int i = 0; i < forms.Count; i++)
        {
            if (string.Equals(forms[i].FileSystemType, fileSystemType, StringComparison.OrdinalIgnoreCase))
            {
                return forms[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Tells whether the user must choose.
    /// </summary>
    /// <param name="offers">
    /// The offers from <see cref="Find"/>.
    /// </param>
    /// <returns>
    /// True for two or more offers, or one that is not sure; false for none or one sure one.
    /// </returns>
    public static bool NeedsChoice(IReadOnlyList<LayoutOffer> offers)
    {
        return offers.Count > 1 || (offers.Count == 1 && offers[0].Candidate.Certainty != LayoutCertainty.Sure);
    }

    /// <summary>
    /// Finds the offer with a layout id, ignoring case.
    /// </summary>
    /// <param name="offers">
    /// The offers to look in.
    /// </param>
    /// <param name="layoutId">
    /// RetroIO's layout id.
    /// </param>
    /// <returns>
    /// The offer, or null.
    /// </returns>
    public static LayoutOffer? FindOffer(IReadOnlyList<LayoutOffer> offers, string layoutId)
    {
        for (int i = 0; i < offers.Count; i++)
        {
            if (string.Equals(offers[i].Candidate.Id, layoutId, StringComparison.OrdinalIgnoreCase))
            {
                return offers[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Opens the image with a chosen layout into a panel.
    /// </summary>
    /// <param name="imagePath">
    /// The image file.
    /// </param>
    /// <param name="provider">
    /// The driver that offered the layout.
    /// </param>
    /// <param name="layoutId">
    /// The layout's id; null to use <paramref name="custom"/> settings instead.
    /// </param>
    /// <param name="custom">
    /// The settings typed in the advanced part, by RetroIO's ids, when <paramref name="layoutId"/> is null.
    /// </param>
    /// <param name="readOnly">
    /// True to open without writing.
    /// </param>
    /// <returns>
    /// The panel; it closes the driver and the image file when disposed.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Thrown by RetroIO for an unknown layout or a bad custom setting; the message says which.
    /// </exception>
    public static DriverAdapterFileSystemPanel Open(
        string imagePath, ILayoutChoice provider, string? layoutId, IReadOnlyDictionary<string, string>? custom, bool readOnly)
    {
        FileStream stream = SharedFileRetry.Open(
            imagePath,
            FileMode.Open,
            readOnly ? FileAccess.Read : FileAccess.ReadWrite,
            readOnly ? FileShare.ReadWrite : FileShare.Read);
        try
        {
            IFileSystemDriver driver = layoutId != null
                ? provider.MountWithLayout(stream, readOnly, layoutId)
                : provider.MountWithCustomLayout(stream, readOnly, custom ?? new Dictionary<string, string>());
            string urn = "file:///" + Path.GetFullPath(imagePath).Replace('\\', '/');

            // The file is closed by the panel as well as by the driver: whoever opens a file
            // closes it, and some drivers do not close the stream they are given (BUGS.md B1).
            return new DriverAdapterFileSystemPanel(Guid.NewGuid().ToString(), driver, urn, stream);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }
}

/// <summary>
/// The layout chosen for each disk image, kept so the same image is not asked about again.
/// </summary>
/// <remarks>
/// Kept in its own small file, by the image's full path: a layout id, or the advanced settings.
/// A choice whose layout no longer fits the image is ignored and the user is asked again.
/// </remarks>
public sealed class LayoutMemory
{
    private readonly string _fixedFile;
    private readonly string? _settingsName;

    // The file written: the user's own looked up now, or the one a test gave.
    private string _file => _settingsName != null ? Configuration.RetroCommanderSettings.FilePath(_settingsName) : _fixedFile;
    private Dictionary<string, RememberedLayout> _choices;

    /// <summary>
    /// Opens the memory kept in the user's RetroCommander settings folder.
    /// </summary>
    public LayoutMemory()
        : this(Configuration.RetroCommanderSettings.FilePath("layouts.json"))
    {
        // The user's own file is looked up each time it is written, so a home folder moved while the program runs
        // (the Storage page) is used at once.
        _settingsName = "layouts.json";
    }

    /// <summary>
    /// Opens the memory kept in the given file.
    /// </summary>
    /// <param name="file">
    /// The file; it need not exist yet.
    /// </param>
    public LayoutMemory(string file)
    {
        _fixedFile = file;
        _choices = new Dictionary<string, RememberedLayout>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(file))
        {
            Dictionary<string, RememberedLayout>? read = JsonSerializer.Deserialize<Dictionary<string, RememberedLayout>>(File.ReadAllText(file));
            if (read != null)
            {
                _choices = new Dictionary<string, RememberedLayout>(read, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    /// <summary>
    /// Gets the choice kept for an image.
    /// </summary>
    /// <param name="imagePath">
    /// The image file.
    /// </param>
    /// <returns>
    /// The choice, or null when none is kept.
    /// </returns>
    public RememberedLayout? Get(string imagePath)
    {
        return _choices.TryGetValue(Path.GetFullPath(imagePath), out RememberedLayout? r) ? r : null;
    }

    /// <summary>
    /// Keeps a choice for an image and writes the file.
    /// </summary>
    /// <param name="imagePath">
    /// The image file.
    /// </param>
    /// <param name="choice">
    /// The choice.
    /// </param>
    public void Set(string imagePath, RememberedLayout choice)
    {
        _choices[Path.GetFullPath(imagePath)] = choice;
        string? dir = Path.GetDirectoryName(_file);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(_file, JsonSerializer.Serialize(_choices, new JsonSerializerOptions { WriteIndented = true }));
    }
}

/// <summary>
/// One kept choice: the format, and a layout id or the advanced settings.
/// </summary>
public sealed class RememberedLayout
{
    /// <summary>
    /// Gets or sets the format name of the driver that opened it.
    /// </summary>
    public string FileSystemType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the layout id, or null when advanced settings were used.
    /// </summary>
    public string? LayoutId { get; set; }

    /// <summary>
    /// Gets or sets the advanced settings by RetroIO's ids, or null when a layout id was used.
    /// </summary>
    public Dictionary<string, string>? Custom { get; set; }
}
