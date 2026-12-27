//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroCommander.Core.Services;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Logging;
using RetroCommander.Core.Providers;

namespace RetroCommander.Core.Managers;

/// <summary>
/// Describes a mounted volume
/// </summary>
public class MountPoint
{
    /// <summary>
    /// Gets or sets the mount ID. <see cref="MountManager"/> sets it to the ID of the panel created for the volume; a new GUID string by default.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Gets or sets the URN the volume was mounted from.
    /// </summary>
    public string Urn { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name shown for the volume.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the file system type name, taken from the panel.
    /// </summary>
    public string FileSystemType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets whether the volume is reached over a network, taken from the panel.
    /// </summary>
    public bool IsRemote { get; set; }

    /// <summary>
    /// Gets or sets whether the volume can only be read, taken from the panel.
    /// </summary>
    public bool IsReadOnly { get; set; }

    /// <summary>
    /// Gets or sets when the mount point was created, in UTC.
    /// </summary>
    public DateTime MountedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets an optional free-text description, taken from <see cref="MountOptions.Description"/>.
    /// </summary>
    public string? Description { get; set; }
}

/// <summary>
/// Options for mounting a volume
/// </summary>
public class MountOptions
{
    /// <summary>
    /// Gets or sets the name to show for the volume. When null, the panel's own display name is used.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets an optional free-text description stored on the mount point.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets whether the new panel moves to <see cref="InitialPath"/> after mounting. Defaults to true.
    /// </summary>
    public bool AutoNavigateToPath { get; set; } = true;

    /// <summary>
    /// Gets or sets the path to open after mounting. Ignored when null or empty, or when <see cref="AutoNavigateToPath"/> is false.
    /// </summary>
    public string? InitialPath { get; set; }
}

/// <summary>
/// Manages filesystem mounts
/// </summary>
public class MountManager
{
    private readonly Dictionary<string, MountPoint> _mountPoints = new();
    private readonly IVolumeProviderFactory _providerFactory;
    private readonly PanelManager _panelManager;
    private readonly IRetroCommanderLogger? _logger;

    /// <summary>
    /// Creates a mount manager.
    /// </summary>
    /// <param name="providerFactory">
    /// Factory that opens a panel for a URN.
    /// </param>
    /// <param name="panelManager">
    /// Panel manager that new panels are registered with and removed from on unmount.
    /// </param>
    /// <param name="logger">
    /// Optional logger; when null nothing is logged.
    /// </param>
    public MountManager(
        IVolumeProviderFactory providerFactory,
        PanelManager panelManager,
        IRetroCommanderLogger? logger = null)
    {
        _providerFactory = providerFactory;
        _panelManager = panelManager;
        _logger = logger;
    }

    /// <summary>
    /// All mounted volumes
    /// </summary>
    public IReadOnlyDictionary<string, MountPoint> MountPoints => _mountPoints;

    /// <summary>
    /// Mount a volume and create a panel for it
    /// </summary>
    public async Task<(MountPoint MountPoint, IFileSystemPanel Panel)?> MountAsync(
        string urn,
        MountOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger?.LogOperation("Mount", $"Mounting: {urn}", LogLevel.Info);

            options ??= new MountOptions();

            // Check if already mounted - but only return if panel is valid
            // Use case-insensitive comparison and log all existing mounts for debugging
            _logger?.LogOperation("Mount", $"Checking for existing mounts. Current mount count: {_mountPoints.Count}", LogLevel.Debug);
            foreach (var mp in _mountPoints.Values)
            {
                _logger?.LogOperation("Mount", $"  Existing mount: {mp.Urn} (ID: {mp.Id}, Type: {mp.FileSystemType})", LogLevel.Debug);
            }

            var existing = _mountPoints.Values.FirstOrDefault(mp =>
                string.Equals(mp.Urn, urn, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                _logger?.LogWarning($"Volume already mounted: {urn} (found existing mount ID: {existing.Id})");
                var existingPanel = _panelManager.GetPanel(existing.Id);
                if (existingPanel != null)
                {
                    _logger?.LogInfo($"Returning existing mount: {existing.DisplayName} (ID: {existing.Id})");
                    return (existing, existingPanel);
                }
                else
                {
                    // Panel was removed but mount point still exists - remove stale mount point and continue
                    _logger?.LogWarning($"Panel for mount {existing.Id} not found, removing stale mount point and creating new mount");
                    _mountPoints.Remove(existing.Id);
                    // Continue to create new mount below
                }
            }

            // Create panel
            // The provider reads the whole image before it returns, over a second for a big archive, so the window's thread
            // must not do it. What follows is on the caller's thread again: the lists of mounts belong to it.
            var panel = await Task.Run(() => _providerFactory.CreatePanelAsync(urn, cancellationToken), cancellationToken);

            // Check if panel with same ID already exists (shouldn't happen, but safety check)
            var existingPanelWithId = _panelManager.GetPanel(panel.Id);
            if (existingPanelWithId != null && existingPanelWithId != panel)
            {
                _logger?.LogError($"Panel ID collision detected! Panel ID {panel.Id} already exists but is a different panel. This should not happen.");
                // This is a serious error - we can't have two panels with the same ID
                // Return null to indicate failure
                return null;
            }

            // Register panel with PanelManager if not already registered
            if (existingPanelWithId == null)
            {
                _panelManager.RegisterPanel(panel);
                _logger?.LogOperation("Mount", $"Registered panel with ID: {panel.Id}", LogLevel.Debug);
            }
            else
            {
                _logger?.LogOperation("Mount", $"Panel {panel.Id} already registered, skipping registration", LogLevel.Debug);
            }

            // Create mount point
            var mountPoint = new MountPoint
            {
                Id = panel.Id,
                Urn = urn,
                DisplayName = options.DisplayName ?? panel.DisplayName,
                FileSystemType = panel.FileSystemType,
                IsRemote = panel.IsRemote,
                IsReadOnly = panel.IsReadOnly,
                Description = options.Description
            };

            _mountPoints[mountPoint.Id] = mountPoint;

            // Navigate to initial path if specified
            if (options.AutoNavigateToPath && !string.IsNullOrEmpty(options.InitialPath))
            {
                await panel.NavigateAsync(options.InitialPath, cancellationToken);
            }

            _logger?.LogInfo($"Mounted: {mountPoint.DisplayName} ({mountPoint.FileSystemType})");

            return (mountPoint, panel);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Failed to mount: {urn}", ex);
            return null;
        }
    }

    /// <summary>
    /// Mounts a disk image read-write as one given blank-disk layout, without detecting the format.
    /// </summary>
    /// <remarks>
    /// Used for a disk just made by File, New Image. Some freshly formatted disks are byte for byte
    /// the same on several machines (RetroIO lists them in <c>BlankImageLayout.SameBytesAs</c>), so
    /// detection cannot tell which machine the disk is for, and writing to it with another machine's
    /// layout would make a disk the chosen machine cannot read. The driver's own
    /// <c>IBlankImageProvider.Mount</c> opens it as the layout that was picked.
    /// </remarks>
    /// <param name="path">
    /// The disk image file.
    /// </param>
    /// <param name="provider">
    /// The driver provider that created the disk.
    /// </param>
    /// <param name="layoutId">
    /// The layout to open it as.
    /// </param>
    /// <returns>
    /// The mount point and panel, or null when the disk could not be opened (the reason is logged).
    /// </returns>
    public (MountPoint MountPoint, IFileSystemPanel Panel)? MountAsLayout(
        string path,
        RetroIO.Storage.Core.IBlankImageProvider provider,
        string layoutId)
    {
        string urn = FileUrn.FromPath(path);
        FileStream? stream = null;
        try
        {
            _logger?.LogOperation("Mount", $"Mounting {urn} as layout {layoutId}", LogLevel.Info);

            // FileShare.Read lets other readers look but blocks a second writer, as a normal mount does.
            stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
            RetroIO.Storage.Core.IFileSystemDriver driver = provider.Mount(stream, readOnly: false, layoutId);
            DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel(_panelManager.GetNextPanelId(), driver, urn);
            _panelManager.RegisterPanel(panel);

            MountPoint mountPoint = new MountPoint
            {
                Id = panel.Id,
                Urn = urn,
                DisplayName = panel.DisplayName,
                FileSystemType = panel.FileSystemType,
                IsRemote = panel.IsRemote,
                IsReadOnly = panel.IsReadOnly
            };
            _mountPoints[mountPoint.Id] = mountPoint;
            _logger?.LogInfo($"Mounted: {mountPoint.DisplayName} ({mountPoint.FileSystemType}, layout {layoutId})");
            return (mountPoint, panel);
        }
        catch (Exception ex)
        {
            // The driver did not take the stream, so it is ours to close.
            stream?.Dispose();
            _logger?.LogError($"Failed to mount {urn} as layout {layoutId}", ex);
            return null;
        }
    }

    /// <summary>
    /// Unmount a volume
    /// </summary>
    public bool Unmount(string mountPointId)
    {
        if (_mountPoints.TryGetValue(mountPointId, out var mountPoint))
        {
            _logger?.LogOperation("Unmount", $"Unmounting: {mountPoint.DisplayName}", LogLevel.Info);

            // Remove from panel manager
            _panelManager.RemovePanel(mountPointId);

            // Remove mount point
            _mountPoints.Remove(mountPointId);

            _logger?.LogInfo($"Unmounted: {mountPoint.DisplayName}");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Unmounts every mounted volume, so each image's pending changes are written back and its
    /// file is closed (see <see cref="PanelManager.RemovePanel"/>). Call it when the program closes.
    /// </summary>
    /// <returns>
    /// How many volumes were unmounted
    /// </returns>
    public int UnmountAll()
    {
        // Copy the ids first: Unmount removes from the collection being walked.
        string[] ids = new string[_mountPoints.Count];
        _mountPoints.Keys.CopyTo(ids, 0);

        int count = 0;
        for (int i = 0; i < ids.Length; i++)
        {
            if (Unmount(ids[i]))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Get mount point by ID
    /// </summary>
    public MountPoint? GetMountPoint(string mountPointId)
    {
        return _mountPoints.TryGetValue(mountPointId, out var mp) ? mp : null;
    }

    /// <summary>
    /// Get all mount points of a specific filesystem type
    /// </summary>
    public IEnumerable<MountPoint> GetMountPointsByType(string fileSystemType)
    {
        return _mountPoints.Values.Where(mp => mp.FileSystemType == fileSystemType);
    }

    /// <summary>
    /// Get recent mounts (for UI quick access)
    /// </summary>
    public IEnumerable<MountPoint> GetRecentMounts(int count = 10)
    {
        return _mountPoints.Values
            .OrderByDescending(mp => mp.MountedAt)
            .Take(count);
    }

    /// <summary>
    /// Check if URN is already mounted
    /// </summary>
    public bool IsMounted(string urn)
    {
        return _mountPoints.Values.Any(mp => mp.Urn == urn);
    }
}
