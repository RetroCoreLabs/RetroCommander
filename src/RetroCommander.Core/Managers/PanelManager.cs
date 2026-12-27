//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Threading;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;

namespace RetroCommander.Core.Managers;

/// <summary>
/// Manages filesystem panels
/// </summary>
public class PanelManager
{
    private readonly Dictionary<string, IFileSystemPanel> _panels = new();
    private readonly IVolumeProviderFactory _providerFactory;
    private int _nextPanelId = 0;

    /// <summary>
    /// Creates a panel manager.
    /// </summary>
    /// <param name="providerFactory">
    /// Factory used by <see cref="CreatePanelAsync"/> to open a panel for a URN.
    /// </param>
    public PanelManager(IVolumeProviderFactory providerFactory)
    {
        _providerFactory = providerFactory;
    }

    /// <summary>
    /// Left panel (primary)
    /// </summary>
    public IFileSystemPanel? LeftPanel { get; set; }

    /// <summary>
    /// Right panel (secondary)
    /// </summary>
    public IFileSystemPanel? RightPanel { get; set; }

    /// <summary>
    /// All managed panels
    /// </summary>
    public IReadOnlyDictionary<string, IFileSystemPanel> AllPanels => _panels;

    /// <summary>
    /// Create a new panel from URN
    /// </summary>
    public async Task<IFileSystemPanel> CreatePanelAsync(
        string urn,
        CancellationToken cancellationToken = default)
    {
        var panel = await _providerFactory.CreatePanelAsync(urn, cancellationToken);
        _panels[panel.Id] = panel;
        return panel;
    }

    /// <summary>
    /// Register an existing panel
    /// </summary>
    public void RegisterPanel(IFileSystemPanel panel)
    {
        if (panel == null)
            throw new ArgumentNullException(nameof(panel));

        _panels[panel.Id] = panel;
    }

    /// <summary>
    /// Get panel by ID
    /// </summary>
    public IFileSystemPanel? GetPanel(string panelId)
    {
        return _panels.TryGetValue(panelId, out var panel) ? panel : null;
    }

    /// <summary>
    /// Closes a panel that a pane no longer shows, when nothing else still uses it.
    /// </summary>
    /// <remarks>
    /// A pane that gets a new panel gives its old one here (BUGS.md B5). The old panel is closed,
    /// which closes its image file or its server connection, unless:
    ///  - it is the panel just put in the pane, or the one the other pane shows;
    ///  - it is a mount kept here, which only <see cref="RemovePanel"/> closes (on unmount, or
    ///    when the program closes), so the sidebar can show it again.
    /// </remarks>
    /// <param name="old">
    /// The panel the pane showed before, or null.
    /// </param>
    /// <param name="shownNow">
    /// The panel the pane shows now.
    /// </param>
    /// <param name="otherPane">
    /// The panel the other pane shows.
    /// </param>
    /// <returns>
    /// True when the old panel was closed.
    /// </returns>
    public bool CloseIfUnused(IFileSystemPanel? old, IFileSystemPanel? shownNow, IFileSystemPanel? otherPane)
    {
        if (old == null || ReferenceEquals(old, shownNow) || ReferenceEquals(old, otherPane))
            return false;

        if (_panels.TryGetValue(old.Id, out IFileSystemPanel? kept) && ReferenceEquals(kept, old))
            return false;

        if (old is IDisposable disposable)
        {
            disposable.Dispose();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Remove panel
    /// </summary>
    public bool RemovePanel(string panelId)
    {
        if (_panels.TryGetValue(panelId, out var panel))
        {
            if (LeftPanel == panel) LeftPanel = null;
            if (RightPanel == panel) RightPanel = null;
            bool removed = _panels.Remove(panelId);

            // CRITICAL: dispose the panel so its driver -> block device -> FileStream are flushed
            // and closed. Without this, an unmount never wrote pending changes back to the image
            // (newly created users/files were lost on remount) and the file handle leaked.
            if (panel is IDisposable disposable)
            {
                disposable.Dispose();
            }

            return removed;
        }
        return false;
    }

    /// <summary>
    /// Get next panel ID
    /// </summary>
    internal string GetNextPanelId()
    {
        // A disk image is opened away from the window's thread, which can ask for a number at the same time.
        return $"panel-{Interlocked.Increment(ref _nextPanelId) - 1}";
    }
}
