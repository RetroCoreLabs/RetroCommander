//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using RetroCommander.Core;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Caching;
using RetroCommander.Core.Configuration;
using RetroCommander.Core.Logging;
using RetroCommander.Core.Managers;
using RetroCommander.Core.Operations;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroCommander.Core.Transfer;
using RetroCommander.Desktop.Controls;
using RetroCommander.Desktop.Themes;
using RetroCommander.Desktop.ViewModels;
using RetroFrame.Avalonia.Controls;
using RetroFrame.Avalonia.Themes;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.Utilities;
using RetroIO.Storage.Formats;
using RetroIO.Storage.Formats.BlockDevices;
using RetroIO.Storage.Formats.Drivers;
using RetroIO.Storage.Formats.Images;
using RetroIO.Storage.Ndfs.BlockDevices;
using RetroIO.Storage.Ndfs.Drivers;
using RetroIO.Storage.Ndfs.FileSystems;

namespace RetroCommander.Desktop;

/// <summary>
/// The main RetroCommander window, with a left and a right file panel, a navigation sidebar and a toolbar.
/// </summary>
public partial class MainWindow : Window
{
    private readonly PanelManager _panelManager;
    private readonly MountManager _mountManager;
    private readonly VolumeProviderFactory _factory;
    private readonly SmartFileOperations _fileOps;
    private readonly UnifiedLogger _logger;
    private readonly string _logFilePath;

    // The saved connections and the shared server settings. Tests set their own (in their own
    // folder) before the window is shown, so they never read or change the user's real ones.
    private SavedConnectionStore? _savedConnections;
    private SharedSettingsStore? _sharedSettings;
    private LayoutMemory? _layouts;
    private readonly DriverFactory _driverFactory;
    private readonly FileSystemMetadataService _metadataService;

    private IFileSystemPanel? _leftPanel;
    private IFileSystemPanel? _rightPanel;
    private bool _leftPanelActive = true;

    // Auto-unmount is "armed" only after the initial default panels are in place. This stops the
    // very first panel refreshes at startup from wiping any pre-existing/persisted mounts before
    // the user has had a chance to look at anything.
    private bool _autoUnmountArmed;

    private readonly NavigationHistory _leftHistory = new();
    private readonly NavigationHistory _rightHistory = new();

    private ObservableCollection<FileEntryViewModel> _leftEntries = new();
    private ObservableCollection<FileEntryViewModel> _rightEntries = new();

    // Drag-and-drop state. A single shared start point/flag is safe because only one pointer
    // device can be down on one grid at a time; PointerPressed on a grid always overwrites this
    // right before that grid's own PointerMoved handler can fire.
    private Avalonia.Point _dragStartPoint;
    private bool _dragInProgress;
    private const double DragStartThreshold = 6.0;
    // Only inside this program: the payload is the live panel and its entries.
    private static readonly Avalonia.Input.DataFormat<DragPayload> s_dragEntriesFormat =
        Avalonia.Input.DataFormat.CreateInProcessFormat<DragPayload>("RetroCommander.SelectedEntries");

    /// <summary>
    /// Starts a drag.
    /// </summary>
    /// <param name="press">
    /// The press it starts from.
    /// </param>
    /// <param name="data">
    /// What is dragged.
    /// </param>
    /// <param name="effects">
    /// What a drop may do.
    /// </param>
    /// <returns>
    /// What the drop did.
    /// </returns>
    internal delegate Task<Avalonia.Input.DragDropEffects> StartDrag(
        Avalonia.Input.PointerPressedEventArgs press, Avalonia.Input.IDataTransfer data, Avalonia.Input.DragDropEffects effects);

    /// <summary>
    /// Gets or sets what starts a drag. The headless test platform has no drag source, so a test takes the data here
    /// and drops it itself.
    /// </summary>
    internal StartDrag DragStarter { get; set; } = Avalonia.Input.DragDrop.DoDragDropAsync;

    // The press a drag starts from; Avalonia needs the event itself.
    private Avalonia.Input.PointerPressedEventArgs? _dragPress;

    // Snapshot of SelectedEntries taken just before a click, via a Tunnel-phase PointerPressed
    // handler that is guaranteed to run before the DataGrid's own click-to-select logic (Tunnel
    // always finishes before Direct/Bubble). Recovered in TryBeginDragAsync when a plain click on
    // an already-multi-selected row would otherwise collapse the drag down to just that one row.
    private readonly List<IFileSystemEntry> _preClickSelection = new();

    /// <summary>
    /// Creates the window, sets up logging, the drivers, mounting and file operations, and hooks up the panel,
    /// drag-and-drop, keyboard and sidebar events.
    /// </summary>
    public MainWindow()
        : this(logFilePath: null)
    {
    }

    /// <summary>
    /// Creates the window with its log written to the given file. Tests use this so they do not
    /// write into the user's real RetroCommander log.
    /// </summary>
    /// <param name="logFilePath">
    /// Log file to write to, or null for the normal one under the local application data folder
    /// </param>
    internal MainWindow(string? logFilePath)
    {
        InitializeComponent();
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://RetroCommander.Desktop/Assets/RetroCommander-icon.png")));

        // Initialize core components
        var loggingConfig = new LoggingConfiguration
        {
            FileLogLevel = LogLevel.Debug,
            UILogLevel = LogLevel.Warning
        };
        if (logFilePath != null)
        {
            loggingConfig.LogFilePath = logFilePath;
        }
        _logFilePath = loggingConfig.LogFilePath;
        _logger = new UnifiedLogger(loggingConfig);

        var cacheManager = new FileSystemCacheManager(new CacheConfiguration());

        // Use centralized driver registration from RetroFS library (NO business logic in UI!)
        _driverFactory = DriverFactoryBuilder.CreateWithAllDrivers();
        _metadataService = new FileSystemMetadataService(_driverFactory);

        _factory = new VolumeProviderFactory(null, _driverFactory, cacheManager, _logger);

        // Apply the user's automount preference (Auto / ReadOnly / ReadWrite). The right-click
        // "Open Read/Write" / "Open Read Only" commands override this per-mount.
        _factory.DefaultMountMode = RetroCommanderSettings.Load().GetDefaultMountMode();

        _panelManager = new PanelManager(_factory);
        _mountManager = new MountManager(_factory, _panelManager, _logger);

        var propertyRegistry = PropertyMapperRegistry.CreateDefault();
        _fileOps = new SmartFileOperations(propertyRegistry, _logger);

        // Enable double-click to navigate
        LeftPanel.DoubleTapped += OnLeftDoubleClick;
        RightPanel.DoubleTapped += OnRightDoubleClick;

        // Drag-and-drop between panels: DragDrop.AllowDrop="True" is set in XAML; the drag is
        // triggered manually from OnLeftPanelPointerMoved/OnRightPanelPointerMoved (Avalonia's
        // DataGrid has no built-in row-drag gesture), and Drop/DragOver are wired here since
        // Avalonia's DragDrop events are attached routed events with no XAML CLR-event shortcut.
        LeftPanel.AddHandler(Avalonia.Input.DragDrop.DropEvent, OnPanelDrop);
        LeftPanel.AddHandler(Avalonia.Input.DragDrop.DragOverEvent, OnPanelDragOver);
        RightPanel.AddHandler(Avalonia.Input.DragDrop.DropEvent, OnPanelDrop);
        RightPanel.AddHandler(Avalonia.Input.DragDrop.DragOverEvent, OnPanelDragOver);

        // Tunnel-phase (fires before the DataGrid's own click-to-select handling) so we can
        // snapshot the selection as it stood immediately before this click — see
        // _preClickSelection and TryBeginDragAsync for why.
        LeftPanel.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent, OnPanelPreviewPointerPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        RightPanel.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent, OnPanelPreviewPointerPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        // Keyboard shortcuts
        KeyDown += OnWindowKeyDown;

        // A long path shows its end (the folder's own name), not the drive and the first folders.
        LeftPanelPath.PropertyChanged += OnPathBoxPropertyChanged;
        RightPanelPath.PropertyChanged += OnPathBoxPropertyChanged;

        SetUpTabs();

        // While the side panel is hidden its summary says the mounts, as a button that opens the panel.
        Frame.SidePanelSummary = MountCountText.Text;
        MountCountText[!IsVisibleProperty] = new Avalonia.Data.Binding(nameof(Frame.SidePanelState))
        {
            Source = Frame,
            Converter = new Avalonia.Data.Converters.FuncValueConverter<RetroFrame.Avalonia.Controls.SidePanelState, bool>(
                state => state != RetroFrame.Avalonia.Controls.SidePanelState.Hidden),
        };

        // The named commands behind the menu, the F-key row, the keys and the Settings gear.
        SetUpCommands();

        // Bottom row: the version on the right.
        VersionText.Text = "v" + BuildIdentity.Version;

        // Set ItemsSource when window is fully loaded
        Loaded += (s, e) =>
        {
            LeftPanel.ItemsSource = _leftEntries;
            RightPanel.ItemsSource = _rightEntries;

            // Wire up sidebar event handlers
            NavigationSidebar.ItemSelected += OnSidebarItemSelected;
            NavigationSidebar.UnmountRequested += OnSidebarUnmountRequested;
            NavigationSidebar.PropertiesRequested += OnSidebarPropertiesRequested;
            NavigationSidebar.MountRequested += OnSidebarMountRequested;

            // Load existing mounts from MountManager and populate sidebar
            LoadExistingMounts();
            LoadSavedServers();

            // Initialize navigation toolbar
            InitializeNavigationToolbar();

            // Initialize back button state
            UpdateBackButtonState();
        };

        // Auto-mount default Windows paths after window is loaded
        Opened += async (s, e) => await InitializeDefaultPanelsAsync();

        // Unmount everything when the window closes, so each image's pending changes are written
        // back and its file is closed. Without this, closing the app left images open and could
        // lose changes still waiting in memory (an unmount is what flushes them).
        Closed += OnClosedUnmountAll;
    }

    // Lists the connections saved in the Open window in the sidebar's Servers section.
    private void LoadSavedServers()
    {
        List<(string Name, string KindName)> rows = new();
        try
        {
            FileSourceConnections connections = new FileSourceConnections();
            List<SavedConnection> all = SavedConnections.All();
            for (int i = 0; i < all.Count; i++)
            {
                RetroIO.Storage.Core.FileSources.IFileSourceKind? kind = connections.Find(all[i].KindId);
                if (kind != null)
                    rows.Add((all[i].Name, kind.Name));
            }
        }
        catch (Exception ex) when (ex is IOException || ex is System.Text.Json.JsonException || ex is UnauthorizedAccessException)
        {
            _logger?.LogError("Could not read the saved connections", ex);
            SetError("Could not read the saved connections: " + ex.Message);
        }

        NavigationSidebar.ViewModel.SetServers(rows);
    }

    private async Task OpenSavedServerAsync(string name, bool toLeft)
    {
        MountDialog dialog = NewMountDialog();
        if (!dialog.SelectSaved(name))
        {
            SetError("The saved connection " + name + " is gone");
            LoadSavedServers();
            return;
        }

        MountChoice? choice = null;
        if (dialog.IsComplete)
        {
            SetStatus("Connecting to " + name + "...");
            await dialog.OpenAsync();
            choice = dialog.Choice;
        }

        // Not complete (no kept password), or it failed: the window shows why and lets the user fix it.
        if (choice == null)
        {
            choice = await dialog.ShowDialog<MountChoice?>(this);
        }

        if (dialog.SavedChanged)
        {
            LoadSavedServers();
        }

        if (choice?.Panel == null)
        {
            return;
        }

        SetPane(toLeft, choice.Panel);
        if (toLeft)
            await RefreshLeftPanelAsync();
        else
            await RefreshRightPanelAsync();

        SetStatus("✓ Opened " + name);
    }

    /// <summary>
    /// Gets or sets the saved connections the window lists and opens; the user's own unless a test
    /// sets one of its own before the window is shown.
    /// </summary>
    internal SavedConnectionStore SavedConnections
    {
        get => _savedConnections ??= new SavedConnectionStore();
        set => _savedConnections = value;
    }

    /// <summary>
    /// Gets or sets the shared server settings the Open window uses; the user's own unless a test
    /// sets one of its own.
    /// </summary>
    internal SharedSettingsStore SharedSettings
    {
        get => _sharedSettings ??= new SharedSettingsStore();
        set => _sharedSettings = value;
    }

    /// <summary>
    /// Gets or sets the kept layout choice of each disk image; the user's own unless a test sets
    /// one of its own.
    /// </summary>
    internal LayoutMemory Layouts
    {
        get => _layouts ??= new LayoutMemory();
        set => _layouts = value;
    }

    /// <summary>
    /// Puts a panel in a pane and lists it, as opening one from the Open window does. For tests.
    /// </summary>
    /// <param name="left">
    /// True for the left pane.
    /// </param>
    /// <param name="panel">
    /// The panel.
    /// </param>
    /// <returns>
    /// A task that ends when the pane is listed.
    /// </returns>
    internal async Task ShowInPaneAsync(bool left, IFileSystemPanel panel)
    {
        SetPane(left, panel);
        if (left)
            await RefreshLeftPanelAsync();
        else
            await RefreshRightPanelAsync();
    }

    /// <summary>
    /// Presses a pane's Disconnect or Reconnect button. For tests.
    /// </summary>
    /// <param name="left">
    /// True for the left pane.
    /// </param>
    /// <returns>
    /// A task that ends when the connection has been closed or opened again.
    /// </returns>
    internal Task PressConnectionButtonAsync(bool left) => ToggleConnectionAsync(left);

    // The count line under a pane, with the free space when RetroIO can count it for that disk or
    // server (PanelSpace), such as "Left: 12 - 120 KB free of 170 KB".
    private string PaneStatus(string side, int count, IFileSystemPanel? panel)
    {
        string text = side + ": " + count;
        try
        {
            string? space = PanelSpace.Describe(panel);
            return space == null ? text : text + " - " + space;
        }
        catch (IOException ex)
        {
            _logger?.LogError("Could not read the free space of " + panel?.VolumeUrn, ex);
            return text;
        }
    }

    private MountDialog NewMountDialog()
        => new MountDialog(new FileSourceConnections(), SharedSettings, SavedConnections) { Log = _logger };

    // Puts a panel in the left or right pane, and closes the one it showed before when nothing
    // else uses it: its image file or its server connection is closed then, not
    // when the program ends.
    private void SetPane(bool left, IFileSystemPanel? panel)
    {
        IFileSystemPanel? old = left ? _leftPanel : _rightPanel;
        if (left)
            _leftPanel = panel;
        else
            _rightPanel = panel;

        WatchConnection(old, false);
        WatchConnection(panel, true);
        if (_panelManager.CloseIfUnused(old, panel, left ? _rightPanel : _leftPanel))
            _logger?.LogInfo("Closed " + old!.VolumeUrn + ", which no pane shows any more");

        UpdateConnectionUi(left);
    }

    // Follows the connection of a panel's source, so the pane's header shows when it drops.
    private void WatchConnection(IFileSystemPanel? panel, bool watch)
    {
        ConnectedFileSource? connection = (panel as FileSourcePanel)?.Connection;
        if (connection == null)
            return;

        connection.StateChanged -= OnConnectionStateChanged;
        if (watch)
            connection.StateChanged += OnConnectionStateChanged;
    }

    // RetroIO raises this on whatever thread noticed the change, often a background one. Hand it to
    // THIS window's own dispatcher: asking the global Dispatcher.UIThread from a background thread can
    // make that thread the UI thread at the wrong moment (between two headless tests).
    private void OnConnectionStateChanged(ConnectedFileSource source, ConnectionState state, string? reason)
    {
        Dispatcher.Post(() =>
        {
            UpdateConnectionUi(true);
            UpdateConnectionUi(false);
            if (state == ConnectionState.Disconnected)
                SetError("Lost the connection to " + source.Name + (reason == null ? string.Empty : ": " + reason) + ". Press Reconnect to try again.");
        });
    }

    // The header of a pane: for a server, "Remote" and whether it is connected, and the button
    // that disconnects or reconnects it. Hidden for everything that is not a server.
    private void UpdateConnectionUi(bool left)
    {
        IFileSystemPanel? panel = left ? _leftPanel : _rightPanel;
        Border badge = left ? LeftConnectionBadge : RightConnectionBadge;
        TextBlock text = left ? LeftConnectionText : RightConnectionText;
        Button button = left ? LeftConnectionButton : RightConnectionButton;
        ConnectedFileSource? connection = (panel as FileSourcePanel)?.Connection;
        bool remote = panel != null && panel.IsRemote && connection != null;
        badge.IsVisible = remote;
        button.IsVisible = remote;
        if (!remote)
            return;

        ConnectionState state = connection!.State;
        text.Text = state == ConnectionState.Connected ? "● Remote, connected"
            : state == ConnectionState.Disconnected ? "○ Remote, connection lost"
            : "○ Remote, disconnected";
        ToolTip.SetTip(badge, connection.Name);
        button.Content = state == ConnectionState.Connected ? "Disconnect" : "Reconnect";
        ToolTip.SetTip(button, state == ConnectionState.Connected
            ? "Close the connection to " + connection.Name
            : "Connect to " + connection.Name + " again");
    }

    private async Task ToggleConnectionAsync(bool left)
    {
        ConnectedFileSource? connection = ((left ? _leftPanel : _rightPanel) as FileSourcePanel)?.Connection;
        if (connection == null)
            return;

        if (connection.State == ConnectionState.Connected)
        {
            connection.Disconnect();
            SetStatus("Disconnected from " + connection.Name);
            UpdateConnectionUi(left);
            return;
        }

        SetStatus("Connecting to " + connection.Name + "...");
        try
        {
            await connection.ReconnectAsync();
            SetStatus("✓ Connected to " + connection.Name);
            if (left)
                await RefreshLeftPanelAsync();
            else
                await RefreshRightPanelAsync();
        }
        catch (RetroIO.Storage.Core.FileSources.FileSourceException ex)
        {
            SetError("Could not connect to " + connection.Name + ": " + ex.Message);
        }

        UpdateConnectionUi(left);
    }

    private bool _isClosed;

    private void OnClosedUnmountAll(object? sender, EventArgs e)
    {
        _isClosed = true;

        // Panels that are not mounts (servers, for example) are closed here; mounts below.
        IFileSystemPanel? left = _leftPanel;
        IFileSystemPanel? right = _rightPanel;
        _leftPanel = null;
        _rightPanel = null;
        _panelManager.CloseIfUnused(left, null, null);
        _panelManager.CloseIfUnused(right, null, null);
        try
        {
            int count = _mountManager.UnmountAll();
            _logger?.LogInfo($"Closing: unmounted {count} image(s)");
        }
        catch (Exception ex)
        {
            _logger?.LogError("Closing: unmounting the images failed", ex);
        }

        // Writes what is still queued and closes the log file, so nothing writes to it after the
        // window is gone (a test's folder could not be deleted while the writer still ran).
        _logger?.Dispose();
    }

    /// <summary>
    /// Gets or sets a disk image file given on the command line. When set, the image is mounted in
    /// the left panel at startup and the right panel opens the folder the image lives in.
    /// </summary>
    public string? StartupImagePath { get; set; }

    private void InitializeNavigationToolbar()
    {
        // Populate drive list - NOW IN QuickAccessBar
        /* DISABLED - DriveCombo removed from UI, now in QuickAccessBar
        var drives = System.IO.DriveInfo.GetDrives();
        DriveCombo.Items.Clear();

        for (int i = 0; i < drives.Length; i++)
        {
            var drive = drives[i];
            if (drive.IsReady)
            {
                var label = drive.VolumeLabel;
                var item = string.IsNullOrEmpty(label)
                    ? $"{drive.Name}"
                    : $"{drive.Name} ({label})";
                DriveCombo.Items.Add(item);
            }
            else
            {
                DriveCombo.Items.Add(drive.Name);
            }
        }

        if (DriveCombo.Items.Count > 0)
            DriveCombo.SelectedIndex = 0;
        */

        // Update path box with current panel path - NOW in panel headers
        // UpdatePathBox(); // DISABLED - PathBox removed
    }

    // Puts each pane's current folder back into its header path box, unless the user is typing in it.
    private void UpdatePathBox()
    {
        if (_leftPanel != null && !LeftPanelPath.IsFocused)
            LeftPanelPath.Text = _leftPanel.CurrentPath;
        if (_rightPanel != null && !RightPanelPath.IsFocused)
            RightPanelPath.Text = _rightPanel.CurrentPath;

        // Window title: the app and the active pane's folder (UI style guide section 1), so the taskbar tells
        // two RetroCommander windows apart.
        IFileSystemPanel? active = _leftPanelActive ? _leftPanel : _rightPanel;
        Title = active == null || string.IsNullOrEmpty(active.CurrentPath) ? "RetroCommander" : "RetroCommander - " + active.CurrentPath;
        ShowSubject(active);
    }

    // The title row: the name and tile of what the active pane shows. The path itself is in the pane's header.
    private void ShowSubject(IFileSystemPanel? active)
    {
        if (active == null)
            return;
        ItemKind kind = ItemKind.Mount;
        string name = active.FileSystemType;
        if (active is FileSourcePanel { Connection: not null } server)
        {
            kind = ItemKind.Server;
            name = server.Connection!.Name;
        }
        else if (active is NativeFileSystemPanel)
        {
            kind = SidebarItemViewModel.KindOfPlace(active.CurrentPath, active.FileSystemType);
            name = kind == ItemKind.Drive ? active.CurrentPath : Path.GetFileName(Path.TrimEndingDirectorySeparator(active.CurrentPath));
        }
        else
        {
            System.Collections.ObjectModel.ObservableCollection<SidebarItemViewModel> mounts = NavigationSidebar.ViewModel.MountsSection.Items;
            for (int i = 0; i < mounts.Count; i++)
            {
                if (mounts[i].Path == active.VolumeUrn)
                    name = mounts[i].Name;
            }
        }

        SubjectTile.Kind = kind;
        SubjectName.Text = name;
        ToolTip.SetTip(SubjectName, name);
    }

    // A pane's path box: Enter goes to the typed path in that pane, Esc puts the pane's folder back.
    private void OnLeftPathKeyDown(object? sender, Avalonia.Input.KeyEventArgs e) => OnPathKeyDown(e, left: true);

    private void OnRightPathKeyDown(object? sender, Avalonia.Input.KeyEventArgs e) => OnPathKeyDown(e, left: false);

    private async void OnPathKeyDown(Avalonia.Input.KeyEventArgs e, bool left)
    {
        TextBox box = left ? LeftPanelPath : RightPanelPath;
        if (e.Key == Avalonia.Input.Key.Escape)
        {
            e.Handled = true;
            box.Text = (left ? _leftPanel : _rightPanel)?.CurrentPath;
            (left ? LeftPanel : RightPanel).Focus();
            return;
        }

        if (e.Key != Avalonia.Input.Key.Enter)
            return;

        e.Handled = true;
        string path = box.Text?.Trim() ?? string.Empty;
        if (path.Length > 0)
            await GoToTypedPathAsync(path, left);
    }

    // Opens a typed folder in a pane.
    private async Task GoToTypedPathAsync(string path, bool left)
    {
        SetActivePanel(left);
        (left ? LeftPanel : RightPanel).Focus();
        try
        {
            SetStatus($"Navigating to {path}...");
            await NavigateToPathAsync(path, left);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Address navigation failed: {ex.Message}", ex);
            SetError($"Error: {ex.Message}");
        }

        UpdatePathBox();
    }

    // Leaving a path box without Enter puts the pane's folder back, so a half-typed path is never shown as the folder.
    private void OnLeftPathLostFocus(object? sender, RoutedEventArgs e) => LeftPanelPath.Text = _leftPanel?.CurrentPath;

    private void OnRightPathLostFocus(object? sender, RoutedEventArgs e) => RightPanelPath.Text = _rightPanel?.CurrentPath;

    private static void OnPathBoxPropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBox.TextProperty && sender is TextBox box && !box.IsFocused)
        {
            // After layout: before it the box has no width yet and does not scroll.
            box.Dispatcher.Post(() => box.CaretIndex = box.Text?.Length ?? 0, Avalonia.Threading.DispatcherPriority.Loaded);
        }
    }

    // Ctrl+L: type a path in the active pane's header.
    private void FocusActivePath()
    {
        TextBox box = _leftPanelActive ? LeftPanelPath : RightPanelPath;
        box.Focus();
        box.SelectAll();
    }

    // Mounts the command-line image on the left and shows its folder on the right.
    // The extension is NOT checked here: any file the user opened with RetroCommander goes through
    // the same filesystem detection as a double-click (every registered driver is scored, and the
    // mount dialog appears when detection is unsure), so .img, .d64, .d81 and every other type the
    // drivers understand all work.
    private async Task OpenStartupImageAsync(string imagePath)
    {
        try
        {
            string fullPath = Path.GetFullPath(imagePath.Trim('"'));
            if (!File.Exists(fullPath))
            {
                SetError($"File not found: {fullPath}");
                _logger?.LogWarning($"Startup image not found: {fullPath}");
                return;
            }

            string? folder = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(folder))
            {
                SetError($"Invalid path: {fullPath}");
                return;
            }

            // The right panel shows the image's folder; the left panel gets the mounted image.
            await NavigateToPathAsync(folder, false);
            _leftPanelActive = true;
            await MountImageFileAsync(fullPath, toLeft: true);
        }
        catch (Exception ex)
        {
            SetError($"Error opening {imagePath}: {ex.Message}");
            _logger?.LogError($"Opening startup image {imagePath} failed", ex);
        }
    }

    private async Task InitializeDefaultPanelsAsync()
    {
        try
        {
            SetStatus("Initializing panels...");

            // Mount My Documents on left
            var docsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var docsUrn = FileUrn.FromPath(docsPath);

            SetStatus($"Mounting left: {docsPath}");
            SetPane(left: true, await _factory.CreatePanelAsync(docsUrn));
            await RefreshLeftPanelAsync();

            // Mount Temp on right
            var tempPath = System.IO.Path.GetTempPath();
            var tempUrn = FileUrn.FromPath(tempPath);

            SetStatus($"Mounting right: {tempPath}");
            SetPane(left: false, await _factory.CreatePanelAsync(tempUrn));
            await RefreshRightPanelAsync();

            SetStatus($"Ready - Left: {_leftEntries.Count}, Right: {_rightEntries.Count}");

            // Initialize back button state
            UpdateBackButtonState();

            // Default panels are now in place; auto-unmount may start acting on navigation.
            _autoUnmountArmed = true;

            if (!string.IsNullOrWhiteSpace(StartupImagePath))
            {
                await OpenStartupImageAsync(StartupImagePath);
            }
        }
        catch (Exception ex)
        {
            SetError($"Error initializing: {ex.Message}");
            _logger?.LogError($"InitializeDefaultPanels failed", ex);
        }
    }

    /// <summary>
    /// Reference-counted auto-unmount. When the setting is enabled, any mounted disk image that
    /// neither panel is currently "inside" is unmounted, so the Mounts list cannot grow forever.
    ///
    /// "Inside" == a panel's Id equals the mount's Id. The panel object (and therefore its Id) is
    /// preserved across <c>NavigateIntoAsync</c>, so an Id match covers the mount's root AND every
    /// subdirectory. Navigating a panel to a different volume creates a new panel (new Id), so the
    /// old mount stops matching and becomes eligible. Mounting always opens the disk into a panel,
    /// so a freshly-mounted disk is never considered idle here.
    /// </summary>
    private void MaybeAutoUnmountIdleMounts()
    {
        if (!_autoUnmountArmed)
            return;
        if (!UiSettings.Instance.AutoUnmountIdleDisks)
            return;

        string? leftId = _leftPanel?.Id;
        string? rightId = _rightPanel?.Id;

        // Snapshot the mounts first: Unmount() mutates the underlying collection.
        var mounts = new List<MountPoint>(_mountManager.MountPoints.Values);
        for (int i = 0; i < mounts.Count; i++)
        {
            MountPoint mp = mounts[i];

            bool inUse =
                (leftId != null && string.Equals(leftId, mp.Id, StringComparison.Ordinal)) ||
                (rightId != null && string.Equals(rightId, mp.Id, StringComparison.Ordinal));

            if (inUse)
                continue;

            // Pinned favorites are kept: a favorited disk is never auto-unmounted.
            if (NavigationSidebar.ViewModel.IsFavorite(mp.Urn))
                continue;

            if (_mountManager.Unmount(mp.Id))
            {
                RemoveMountFromUi(mp.Urn);
                _logger?.LogInfo($"Auto-unmounted idle disk: {mp.DisplayName} ({mp.Urn})");
                SetStatus($"Auto-unmounted {mp.DisplayName}");
            }
        }
    }

    // The grid columns each pane has added for its volume's own properties (ShowListingColumns).
    private readonly List<DataGridColumn> _leftListingColumns = new List<DataGridColumn>();
    private readonly List<DataGridColumn> _rightListingColumns = new List<DataGridColumn>();

    /// <summary>
    /// Puts a pane's grid in step with the columns its volume declares: the columns added for the volume before
    /// are taken out, and one is added before Size for each of <paramref name="columns"/>.
    /// </summary>
    /// <param name="grid">
    /// The pane's grid.
    /// </param>
    /// <param name="added">
    /// The columns this pane added before; updated.
    /// </param>
    /// <param name="columns">
    /// What the volume now shown declares.
    /// </param>
    private static void ShowListingColumns(DataGrid grid, List<DataGridColumn> added, ListingColumns columns)
    {
        if (added.Count == columns.Columns.Count)
        {
            bool same = true;
            for (int i = 0; i < added.Count && same; i++)
            {
                same = Equals(added[i].Header, columns.Columns[i].Label);
            }

            if (same)
            {
                return;
            }
        }

        // The grid lets go of its rows while its columns change and takes them back after: a row it has already
        // drawn keeps one cell per column it had, and measuring it with more columns stops the grid with
        // "Index must be ... less than 3" (DataGridCellCollection.get_Item).
        object? rows = grid.ItemsSource;
        grid.ItemsSource = null;
        for (int i = 0; i < added.Count; i++)
        {
            grid.Columns.Remove(added[i]);
        }

        added.Clear();
        for (int i = 0; i < columns.Columns.Count; i++)
        {
            int index = i;
            DataGridTemplateColumn column = new DataGridTemplateColumn
            {
                Header = columns.Columns[i].Label,
                Width = new DataGridLength(100),
                MinWidth = 60,
                CanUserResize = true,
                CanUserReorder = true,
                CellTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<FileEntryViewModel>((row, _) =>
                {
                    TextBlock text = new TextBlock
                    {
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        Margin = new Avalonia.Thickness(4, 0, 4, 0),
                        [!TextBlock.TextProperty] = new Avalonia.Data.Binding("ExtraTexts[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]"),
                    };
                    text.Classes.Add("mono");
                    return text;
                }),
            };

            // After the Name column, before Size, in the volume's order.
            grid.Columns.Insert(1 + i, column);
            added.Add(column);
        }

        grid.ItemsSource = (System.Collections.IEnumerable?)rows;
    }

    private async Task RefreshLeftPanelAsync()
    {
        if (_leftPanel == null) return;

        // The panel may have just been (un)mounted onto a different filesystem — keep the
        // NDFS-only menu commands in step with what is actually mounted.
        UpdateNdfsMenuVisibility();

        try
        {
            await _leftPanel.RefreshAsync();
            _leftEntries.Clear();

            // Add parent directory if not at root
            if (_leftPanel.CanNavigateUp())
            {
                _leftEntries.Add(new FileEntryViewModel(null, ".."));
            }

            // A disk that draws its names (a Commodore disk, with a character ROM chosen) shows
            // each name the way the machine shows it, PETSCII graphics and all.
            Dictionary<int, Avalonia.Media.Imaging.Bitmap>? drawn = DrawnNames(_leftPanel);

            // The columns the volume's file system declares (a UNIX disk's Mode), as the command line's ls -l.
            ListingColumns columns = ListingColumns.For(_leftPanel);
            ShowListingColumns(LeftPanel, _leftListingColumns, columns);
            for (int i = 0; i < _leftPanel.Entries.Count; i++)
            {
                _leftEntries.Add(new FileEntryViewModel(_leftPanel.Entries[i], null, DrawnName(drawn, _leftPanel.Entries[i]), columns));
            }

            ShowDamage(LeftDamageStrip, LeftDamageText, _leftPanel);
            LeftPanelPath.Text = _leftPanel.CurrentPath;
            LeftPanelFsType.Text = PanelAbilities.FileSystemName(_leftPanel);
            LeftPanelStatus.Text = PaneStatus("Left", _leftEntries.Count, _leftPanel);
            SetStatus($"Left panel: {_leftEntries.Count} items displayed");

            // Reflect the active panel's path in the toolbar address bar
            UpdatePathBox();

            // Add to navigation history
            _leftHistory.AddEntry(_leftPanel.CurrentPath);
            _leftHistory.NavigationCompleted();
            UpdateBackButtonState();

            UpdateAvailableCommands();

            // The left panel may now be inside a different volume; reference-counted auto-unmount
            // reaps any mount that neither panel is viewing anymore.
            MaybeAutoUnmountIdleMounts();
        }
        catch (Exception ex)
        {
            SetError($"Error refreshing left: {ex.Message}");
            _logger?.LogError($"RefreshLeftPanel failed: {ex.Message}", ex);
            _leftHistory.NavigationCompleted();
        }
    }

    private async Task RefreshRightPanelAsync()
    {
        if (_rightPanel == null) return;

        // The panel may have just been (un)mounted onto a different filesystem — keep the
        // NDFS-only menu commands in step with what is actually mounted.
        UpdateNdfsMenuVisibility();

        try
        {
            await _rightPanel.RefreshAsync();
            _rightEntries.Clear();

            // Add parent directory if not at root
            if (_rightPanel.CanNavigateUp())
            {
                _rightEntries.Add(new FileEntryViewModel(null, ".."));
            }

            // A disk that draws its names (a Commodore disk, with a character ROM chosen) shows
            // each name the way the machine shows it, PETSCII graphics and all.
            Dictionary<int, Avalonia.Media.Imaging.Bitmap>? drawn = DrawnNames(_rightPanel);

            // The columns the volume's file system declares (a UNIX disk's Mode), as the command line's ls -l.
            ListingColumns columns = ListingColumns.For(_rightPanel);
            ShowListingColumns(RightPanel, _rightListingColumns, columns);
            for (int i = 0; i < _rightPanel.Entries.Count; i++)
            {
                _rightEntries.Add(new FileEntryViewModel(_rightPanel.Entries[i], null, DrawnName(drawn, _rightPanel.Entries[i]), columns));
            }

            ShowDamage(RightDamageStrip, RightDamageText, _rightPanel);
            RightPanelPath.Text = _rightPanel.CurrentPath;
            RightPanelFsType.Text = PanelAbilities.FileSystemName(_rightPanel);
            RightPanelStatus.Text = PaneStatus("Right", _rightEntries.Count, _rightPanel);
            SetStatus($"Right panel: {_rightEntries.Count} items displayed");

            // Reflect the active panel's path in the toolbar address bar
            UpdatePathBox();

            // Add to navigation history
            _rightHistory.AddEntry(_rightPanel.CurrentPath);
            _rightHistory.NavigationCompleted();
            UpdateBackButtonState();

            UpdateAvailableCommands();

            // The right panel may now be inside a different volume; reference-counted auto-unmount
            // reaps any mount that neither panel is viewing anymore.
            MaybeAutoUnmountIdleMounts();
        }
        catch (Exception ex)
        {
            SetError($"Error refreshing right: {ex.Message}");
            _logger?.LogError($"RefreshRightPanel failed: {ex.Message}", ex);
            _rightHistory.NavigationCompleted();
        }
    }

    // The strip belongs to the folder: it goes away when the pane leaves it.
    private static void ShowDamage(Border strip, TextBlock text, IFileSystemPanel panel)
    {
        IReadOnlyList<string> damage = (panel as DriverAdapterFileSystemPanel)?.Damage ?? Array.Empty<string>();
        string all = string.Join(Environment.NewLine, damage);
        strip.IsVisible = damage.Count != 0;
        text.Text = all;
        ToolTip.SetTip(strip, damage.Count == 0 ? null : all);
    }

    private void SetStatus(string message)
    {
        Frame.StatusText = message;
    }

    // An error goes in the red strip at the top of the window, where it stays until it is dismissed or replaced by a
    // newer one (UI style guide section 7); the bottom row is for normal status only, and stops saying "Copying...".
    private void SetError(string message)
    {
        Frame.ErrorMessage = message;
        Frame.StatusText = "Ready";
        _logger?.LogWarning("Shown to the user: " + message);
    }

    // A batch that did everything is normal status; one that left something undone is an error.
    private void ShowBatchResult(string verb, BatchOperationResult result, IReadOnlyList<IFileSystemEntry> selection)
    {
        string text = FormatBatchStatus(verb, result, selection);
        if (result.AllSucceeded)
            SetStatus(text);
        else
            SetError(text);
    }

    // Event Handlers
    private async void OnMountClick(object? sender, RoutedEventArgs? e)
    {
        Tabs.Show(FilesTab);

        // The window lists RetroIO's kinds and connects itself (MountDialog); a disk image file
        // goes the same way as a double-click on one, with detection and the layout choice.
        MountDialog dialog = NewMountDialog();
        MountChoice? choice = await dialog.ShowDialog<MountChoice?>(this);
        if (dialog.SavedChanged)
        {
            LoadSavedServers();
        }

        if (choice == null)
        {
            return;
        }

        if (choice.ImagePath != null)
        {
            await MountImageFileAsync(choice.ImagePath, _leftPanelActive);
            return;
        }

        if (choice.Panel != null)
        {
            if (_leftPanelActive)
            {
                SetPane(left: true, choice.Panel);
                await RefreshLeftPanelAsync();
            }
            else
            {
                SetPane(left: false, choice.Panel);
                await RefreshRightPanelAsync();
            }

            SetStatus($"✓ Opened {choice.Panel.VolumeUrn}");
        }
    }

    private void OnExitClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    /// <summary>
    /// Resolves the entries an operation should act on: the multi-select list when more than one
    /// row is selected, falling back to the single anchor selection otherwise. Panels populate
    /// SelectedEntries from every selection change (see OnLeftSelectionChanged/OnRightSelectionChanged),
    /// so this stays in sync with both mouse multi-select (Ctrl/Shift-click) and keyboard nav.
    /// </summary>
    private static IReadOnlyList<IFileSystemEntry> GetSelection(IFileSystemPanel panel)
    {
        if (panel.SelectedEntries.Count > 0)
            return panel.SelectedEntries;
        if (panel.SelectedEntry != null)
            return new IFileSystemEntry[] { panel.SelectedEntry };
        return Array.Empty<IFileSystemEntry>();
    }

    /// <summary>
    /// Formats a batch result for the status bar. Per-entry failures don't abort the batch (see
    /// BatchOperationResult), so a partial failure is reported as a count, the failed names and
    /// the first reason, rather than silently swallowed or aborting the whole operation.
    /// </summary>
    internal static string FormatBatchStatus(string verb, BatchOperationResult result, IReadOnlyList<IFileSystemEntry> selection)
    {
        return FormatBatchStatusWithoutParity(verb, result, selection) + FormatParityNotes(result);
    }

    /// <summary>
    /// The parity notes of a batch (see BatchOperationResult.ParityNotes) for the status bar: one
    /// note shown as RetroIO wrote it, several as a count with the first one.
    /// </summary>
    internal static string FormatParityNotes(BatchOperationResult result)
    {
        if (result.ParityNotes.Count == 0)
            return string.Empty;
        if (result.ParityNotes.Count == 1)
            return " - " + result.ParityNotes[0];
        return $" - {result.ParityNotes.Count} files copied with parity unchanged, for example: {result.ParityNotes[0]}";
    }

    // True when at least one of the entries is on a file system that stores text with parity and
    // the target keeps no file properties, so the copy can take the parity off.
    private static bool AnyCanStripTextParity(IReadOnlyList<IFileSystemEntry> entries, IFileSystemPanel targetPanel)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (SmartFileOperations.CanStripTextParity(entries[i], targetPanel))
                return true;
        }

        return false;
    }

    private static string FormatBatchStatusWithoutParity(string verb, BatchOperationResult result, IReadOnlyList<IFileSystemEntry> selection)
    {
        // A skipped ".xat" sidecar (see BatchOperationResult.SkippedNames) was consumed as metadata
        // for its paired file, not copied as its own item — note it rather than let it silently
        // vanish from the count, so "1 item" doesn't read as if the user's 2-item selection lost one.
        var skippedSuffix = result.SkippedNames.Count > 0
            ? $" ({result.SkippedNames.Count} .xat used as metadata, not copied separately)"
            : string.Empty;

        if (result.AllSucceeded)
        {
            var successText = result.TotalCount == 1 && selection.Count > 0
                ? $"✓ {verb} {selection[0].Name}"
                : selection.Count == 1 && selection[0].IsDirectory
                    ? $"✓ {verb} {selection[0].Name} ({result.SucceededCount} files)"
                    : $"✓ {verb} {result.SucceededCount} items";
            return successText + skippedSuffix;
        }

        // Only the first reason and a few names (a copied folder can have thousands): enough to act on, and more would not fit in the strip.
        const int NamesShown = 5;
        string more = result.Failures.Count > NamesShown ? $" and {result.Failures.Count - NamesShown} more" : string.Empty;
        return $"⚠ {verb} {result.SucceededCount} of {result.TotalCount} " +
               $"({result.Failures.Count} failed: {string.Join(", ", result.Failures.Take(NamesShown).Select(failure => failure.Name))}{more}){skippedSuffix}. " +
               $"{result.Failures[0].Name}: {result.Failures[0].Reason}";
    }

    // The last part of a folder's path, or the path itself for a drive root.
    private static string FolderName(string path)
    {
        string name = Path.GetFileName(path.TrimEnd('\\', '/'));
        return name.Length > 0 ? name : path;
    }

    private static bool TargetHasEntryNamed(IFileSystemPanel targetPanel, string destName)
    {
        for (int i = 0; i < targetPanel.Entries.Count; i++)
        {
            if (string.Equals(targetPanel.Entries[i].Name, destName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Prompts once per selected entry that would collide with an existing file already listed in
    /// the target panel, and returns the entries the user actually agreed to write (everything
    /// non-conflicting, plus every conflict the user chose to overwrite). Shared by
    /// CopyEntriesAsync/MoveEntriesAsync so both the toolbar buttons and drag-and-drop (which
    /// funnel through the same two methods) get the same "file exists, overwrite?" protection.
    /// </summary>
    private async Task<(List<IFileSystemEntry> Entries, Dictionary<string, string>? Names)> ResolveOverwritesAsync(IFileSystemPanel targetPanel, IReadOnlyList<IFileSystemEntry> selection)
    {
        var toProcess = new List<IFileSystemEntry>();
        Dictionary<string, string>? names = null;
        HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // names the earlier files get
        for (int i = 0; i < selection.Count; i++)
        {
            // Into a folder on this computer, a name the system does not allow (a PETSCII name
            // that reads as '?', a '*', a device name on Windows ...) is not changed behind the
            // user's back: the copy says why and asks for a new name, with the characters that
            // cannot be used turned into '_' as a suggestion. Cancel skips this file. The same is
            // asked when an earlier file of this copy has the name already: the second would take
            // the place of the first (a Commodore disk can have a name twice).
            bool toHost = targetPanel.FileSystemType == "Windows";
            string copyName = await CopyName.ForAsync(selection[i], targetPanel);
            string ownName = toHost ? NativeFileSystemPanel.HostName(copyName) : copyName;
            string destName = ownName;
            string suggestion = Unused(toHost ? NativeFileSystemPanel.SanitizeWindowsFileName(destName).TrimEnd(' ', '.') : destName, used);
            bool skip = false;
            while (true)
            {
                string? notAllowed = toHost ? NativeFileSystemPanel.NameProblem(destName) : null;
                if (notAllowed == null && !used.Contains(destName))
                    break;

                string where = $"in the folder '{FolderName(targetPanel.CurrentPath)}'";
                string? typed = await ShowInputDialogAsync(
                    notAllowed != null ? "Name not allowed" : "Name used twice",
                    notAllowed != null
                        ? $"'{selection[i].Name}' cannot be used as a file name {where}: {notAllowed}. Type a name for the copy:"
                        : $"'{destName}' is the name of another file in this copy too. Type another name for this one {where}:",
                    "Copy",
                    suggestion);
                if (typed == null)
                {
                    skip = true;
                    break;
                }

                destName = typed;
                suggestion = Unused(typed, used);
            }

            if (skip)
                continue;
            if (destName != ownName)
            {
                names ??= new Dictionary<string, string>();
                names[selection[i].FullPath] = destName;
            }

            if (TargetHasEntryNamed(targetPanel, destName))
            {
                // A folder is not replaced: what is in it stays, but for the files that the copy has too.
                var overwrite = await ShowConfirmationDialogAsync(
                    selection[i].IsDirectory ? $"Copy into the folder '{destName}'?" : $"Overwrite '{destName}'?",
                    $"It already exists in {targetPanel.CurrentPath}." + (selection[i].IsDirectory ? " Files in it with the same names are overwritten." : string.Empty),
                    "Overwrite", DialogKind.Question, danger: true);
                if (!overwrite)
                    continue;
            }
            toProcess.Add(selection[i]);
            used.Add(destName);
        }
        return (toProcess, names);
    }

    // The name itself, or with the first number behind it that no other file of the copy has: "NOTE", "NOTE-2", "NOTE-3".
    private static string Unused(string name, HashSet<string> used)
    {
        string free = name;
        for (int number = 2; used.Contains(free); number++)
        {
            free = Path.GetFileNameWithoutExtension(name) + "-" + number + Path.GetExtension(name);
        }

        return free;
    }

    private async void OnCopyClick(object? sender, RoutedEventArgs? e)
    {
        if (_leftPanel == null || _rightPanel == null) return;

        var sourcePanel = _leftPanelActive ? _leftPanel : _rightPanel;
        var targetPanel = _leftPanelActive ? _rightPanel : _leftPanel;

        await CopyEntriesAsync(sourcePanel, targetPanel, GetSelection(sourcePanel));
    }

    /// <summary>
    /// Shared copy path for the Copy button/F5 and drag-and-drop (OnPanelDrop) — both act on a
    /// caller-supplied entry list rather than re-reading panel selection, since a drop's payload
    /// was snapshotted at drag-start time.
    /// </summary>
    private async Task CopyEntriesAsync(IFileSystemPanel sourcePanel, IFileSystemPanel targetPanel, IReadOnlyList<IFileSystemEntry> selection)
    {
        if (selection.Count == 0)
        {
            SetStatus("No file selected");
            return;
        }

        // A drop comes here without the command's own check.
        string? whyNot = WhyNotCopy(targetPanel);
        if (whyNot != null)
        {
            SetError(whyNot);
            return;
        }

        try
        {
            var (toProcess, newNames) = await ResolveOverwritesAsync(targetPanel, selection);
            if (toProcess.Count == 0)
            {
                SetStatus("Copy cancelled");
                return;
            }

            _logger?.LogInfo(
                $"CopyEntriesAsync diag: sourcePanel.FileSystemType='{sourcePanel.FileSystemType}' " +
                $"targetPanel.FileSystemType='{targetPanel.FileSystemType}' " +
                $"selection.Count={toProcess.Count} sourcePanel.Entries.Count={sourcePanel.Entries.Count}");

            // Out of a file system that stores text with parity (its RetroIO description names a
            // text parity key) into a host folder: ask first, with the parity box in its last state.
            bool stripParity = false;
            if (AnyCanStripTextParity(toProcess, targetPanel))
            {
                var what = toProcess.Count == 1 ? toProcess[0].Name : $"{toProcess.Count} items";
                var dialog = new CopyOutDialog(what, targetPanel.CurrentPath, UiSettings.Instance.StripTextParityOnCopyOut);
                bool? choice = await dialog.ShowDialog<bool?>(this);
                if (choice == null)
                {
                    SetStatus("Copy cancelled");
                    return;
                }

                stripParity = choice.Value;
                if (UiSettings.Instance.StripTextParityOnCopyOut != stripParity)
                {
                    UiSettings.Instance.StripTextParityOnCopyOut = stripParity;
                    UiSettings.Instance.Save();
                }
            }

            SetStatus(toProcess.Count == 1 ? $"Copying {toProcess[0].Name}..." : $"Copying {toProcess.Count} items...");

            var options = new CopyOptions
            {
                Overwrite = true,
                PreserveProperties = true,
                PreserveNdfsMetadataOnExport = UiSettings.Instance.PreserveNdfsMetadataOnExport,
                UseXatMetadataOnImport = UiSettings.Instance.UseXatMetadataOnImport,
                StripTextParity = stripParity,
                TargetNames = newNames
            };

            var result = await CopyFilesAndFoldersAsync(sourcePanel, targetPanel, toProcess, options);

            await (ReferenceEquals(targetPanel, _rightPanel) ? RefreshRightPanelAsync() : RefreshLeftPanelAsync());
            ShowBatchResult("Copied", result, toProcess);
        }
        catch (Exception ex)
        {
            SetError($"Error: {ex.Message}");
        }
    }

    // The files first, then each folder with everything in it. A folder only goes to a folder on this computer.
    private async Task<BatchOperationResult> CopyFilesAndFoldersAsync(IFileSystemPanel sourcePanel, IFileSystemPanel targetPanel, IReadOnlyList<IFileSystemEntry> entries, CopyOptions options)
    {
        List<IFileSystemEntry> files = new List<IFileSystemEntry>();
        List<IFileSystemEntry> folders = new List<IFileSystemEntry>();
        for (int i = 0; i < entries.Count; i++)
        {
            (entries[i].IsDirectory ? folders : files).Add(entries[i]);
        }

        // Kept now: the user may go to another folder in the pane while the files are copied.
        string hostFolder = targetPanel.CurrentPath;
        BatchOperationResult result = await _fileOps.CopyManyAsync(files, targetPanel, options);
        for (int i = 0; i < folders.Count; i++)
        {
            if (targetPanel is not NativeFileSystemPanel)
            {
                result.Failures.Add(new BatchFailure(folders[i].Name, "a folder can only be copied to a folder on this computer; open it and copy the files in it"));
                continue;
            }

            FolderCopy copy = new FolderCopy(options, (entry, copied) =>
            {
                SetStatus($"Copying {entry.FullPath}...");
                if (copied.Success)
                {
                    result.SucceededCount++;
                    if (!string.IsNullOrEmpty(copied.ParityNote))
                        result.ParityNotes.Add(copied.ParityNote);
                }
                else
                {
                    result.Failures.Add(new BatchFailure(entry.FullPath, copied.ErrorMessage ?? "Unknown error"));
                }
            })
            {
                KeepNames = true,

                // The window goes on drawing and answering during a large folder.
                Pause = () => Dispatcher.InvokeAsync(static () => { }, Avalonia.Threading.DispatcherPriority.Background).GetTask()
            };
            await copy.CopyAsync(FolderCopy.SecondPanel(sourcePanel), folders[i], hostFolder);
        }

        return result;
    }

    private async void OnMoveClick(object? sender, RoutedEventArgs? e)
    {
        if (_leftPanel == null || _rightPanel == null) return;

        var sourcePanel = _leftPanelActive ? _leftPanel : _rightPanel;
        var targetPanel = _leftPanelActive ? _rightPanel : _leftPanel;

        await MoveEntriesAsync(sourcePanel, targetPanel, GetSelection(sourcePanel));
    }

    /// <summary>
    /// Shared move path for the Move button/F6 and drag-and-drop (Ctrl-drop, see OnPanelDrop).
    /// Always confirms first — a move deletes the source, so it gets the same "are you sure"
    /// treatment as Delete rather than firing immediately like Copy.
    /// </summary>
    private async Task MoveEntriesAsync(IFileSystemPanel sourcePanel, IFileSystemPanel targetPanel, IReadOnlyList<IFileSystemEntry> selection)
    {
        if (selection.Count == 0)
        {
            SetStatus("No file selected");
            return;
        }

        // A drop comes here without the command's own check.
        string? whyNot = WhyNotMove(sourcePanel, targetPanel);
        if (whyNot != null)
        {
            SetError(whyNot);
            return;
        }

        var (toProcess, newNames) = await ResolveOverwritesAsync(targetPanel, selection);
        if (toProcess.Count == 0)
        {
            SetStatus("Move cancelled");
            return;
        }

        var confirmMessage = toProcess.Count == 1
            ? $"Move '{toProcess[0].Name}' to {targetPanel.CurrentPath}?"
            : $"Move these {toProcess.Count} items to {targetPanel.CurrentPath}?";

        var confirmed = await ShowConfirmationDialogAsync(confirmMessage, null, "Move", DialogKind.Question, danger: false);
        if (!confirmed)
        {
            SetStatus("Move cancelled");
            return;
        }

        try
        {
            SetStatus(toProcess.Count == 1 ? $"Moving {toProcess[0].Name}..." : $"Moving {toProcess.Count} items...");

            var options = new MoveOptions
            {
                TargetNames = newNames,
                Overwrite = true,
                PreserveProperties = true,
                PreserveNdfsMetadataOnExport = UiSettings.Instance.PreserveNdfsMetadataOnExport,
                UseXatMetadataOnImport = UiSettings.Instance.UseXatMetadataOnImport
            };

            var result = await _fileOps.MoveManyAsync(toProcess, sourcePanel, targetPanel, options);

            // Refresh both panels since files moved from source to target
            await RefreshLeftPanelAsync();
            await RefreshRightPanelAsync();
            ShowBatchResult("Moved", result, toProcess);
        }
        catch (Exception ex)
        {
            SetError($"Error: {ex.Message}");
        }
    }

    private async void OnDeleteClick(object? sender, RoutedEventArgs? e)
    {
        if (_leftPanel == null || _rightPanel == null) return;

        var activePanel = _leftPanelActive ? _leftPanel : _rightPanel;
        var selection = GetSelection(activePanel);

        if (selection.Count == 0)
        {
            SetStatus("No file selected");
            return;
        }

        // Show confirmation dialog
        var confirmMessage = selection.Count == 1
            ? $"Delete '{selection[0].Name}'?"
            : $"Delete these {selection.Count} items?";

        var confirmed = await ShowConfirmationDialogAsync(confirmMessage, "This cannot be undone.", "Delete", DialogKind.Delete, danger: true);

        if (!confirmed)
        {
            SetStatus("Delete cancelled");
            return;
        }

        try
        {
            SetStatus(selection.Count == 1 ? $"Deleting {selection[0].Name}..." : $"Deleting {selection.Count} items...");

            var result = await _fileOps.DeleteManyAsync(selection, activePanel);

            await (_leftPanelActive ? RefreshLeftPanelAsync() : RefreshRightPanelAsync());
            ShowBatchResult("Deleted", result, selection);
        }
        catch (Exception ex)
        {
            SetError($"Error: {ex.Message}");
        }
    }

    private async void OnRenameClick(object? sender, RoutedEventArgs e)
    {
        if (_leftPanel == null || _rightPanel == null) return;

        var activePanel = _leftPanelActive ? _leftPanel : _rightPanel;

        if (activePanel.SelectedEntry == null)
        {
            SetStatus("No file selected");
            return;
        }

        var entry = activePanel.SelectedEntry;

        // Show rename dialog
        var newName = await ShowInputDialogAsync($"Rename '{entry.Name}'", "Type the new name.", "Rename", entry.Name);

        if (string.IsNullOrWhiteSpace(newName) || newName == entry.Name)
        {
            SetStatus("Rename cancelled");
            return;
        }

        try
        {
            SetStatus($"Renaming {entry.Name} to {newName}...");

            var result = await _fileOps.RenameAsync(entry, activePanel, newName);

            if (result.Success)
            {
                await (_leftPanelActive ? RefreshLeftPanelAsync() : RefreshRightPanelAsync());
                SetStatus($"Renamed to {newName}");
            }
            else
            {
                SetError($"Rename failed: {result.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            SetError($"Error: {ex.Message}");
        }
    }

    /// <summary>
    /// The lines under the title in Help, About: what the program is, its version, the commit it was
    /// built from (and whether the tree had uncommitted changes), the build date and time, and the
    /// copyright, all read from the build's own stamp.
    /// </summary>
    internal static string AboutText()
        => "Retro Filesystem Manager\n"
           + "Version " + BuildIdentity.Version + "\n"
           + BuildIdentity.CommitLine() + "\n"
           + "Built " + BuildIdentity.BuildDate + " " + BuildIdentity.BuildTime + "\n"
           + BuildIdentity.Copyright;

    private async void OnSupportedFormatsClick(object? sender, RoutedEventArgs e)
    {
        // Every format the drivers handle, built from the drivers themselves.
        SupportedFormatsWindow window = new SupportedFormatsWindow();
        if (this.TryFindResource("UiWindowBrush", out var bgVal) && bgVal is Avalonia.Media.IBrush bg)
            window.Background = bg;
        await window.ShowDialog(this);
    }

    // Help, About: the About section of the settings tab; there is no separate About window.
    private void ShowAbout()
    {
        OpenSettings();
        _settingsPage!.Tab.SelectedSection = RetroFrame.Avalonia.Controls.SettingsTab.AboutTitle;
    }

    // The log and help windows are tools: they do not block, and there is one copy of each.
    private Window? _logWindow;
    private Window? _helpWindow;

    /// <summary>
    /// Gives a tool window the size and place it had last time, and keeps them when it closes.
    /// </summary>
    /// <param name="window">
    /// The window, not shown yet.
    /// </param>
    /// <param name="name">
    /// The tool's name.
    /// </param>
    internal delegate void PlaceTool(Window window, string name);

    /// <summary>
    /// Gets or sets what places the tool windows. The program sets it (App.axaml.cs); a test that does not never reads
    /// or writes the user's settings.
    /// </summary>
    internal PlaceTool? ToolPlacer { get; set; }

    private static void CloseOnEscape(Window window)
    {
        // The window takes the focus itself, so a key reaches it before anything in it is clicked.
        window.Focusable = true;
        window.Opened += (_, _) => window.Focus();
        window.KeyDown += (_, e) =>
        {
            if (!e.Handled && e.Key == Avalonia.Input.Key.Escape)
            {
                e.Handled = true;
                window.Close();
            }
        };
    }

    private void OnLogClick(object? sender, RoutedEventArgs e)
    {
        if (_logWindow != null)
        {
            _logWindow.Activate();
            return;
        }

        try
        {
            // No local Background/Foreground overrides here — same convention as every other
            // ad-hoc dialog in this file (e.g. helpWindow, mountDialog): letting the controls
            // inherit the app's live theme (RetroCommander.Desktop.Themes.ThemeManager, switchable to
            // Light/Dark/Solarized Dark/Nord/High Contrast) keeps background and foreground paired
            // correctly. Previously this TextBox force-set white/black while the Window/Button
            // stayed unstyled, so on a dark theme the unstyled controls rendered dark-on-dark next
            // to the hardcoded textbox (reported: "black on black").
            var logWindow = new Window
            {
                Title = "Log - RetroCommander",
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 800,
                Height = 500,
                MinWidth = 600,
                MinHeight = 300
            };

            var textBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = Avalonia.Media.TextWrapping.NoWrap,
                FontFamily = "Consolas",
                FontSize = 11
            };

            // Read last 500 lines from log file (was 20 - too short to see a full copy operation's
            // diagnostic trail: source/target identity, stream length, and CreateFileAsync result).
            void RefreshLogText() => textBox.Text = GetLastLogEntries(500);
            RefreshLogText();

            var refreshButton = new Button
            {
                Content = "Refresh"
            };
            refreshButton.Click += (_, _) => RefreshLogText();

            var scrollViewer = new ScrollViewer
            {
                Content = textBox,
                Margin = new Avalonia.Thickness(10)
            };

            var layout = new DockPanel();
            DockPanel.SetDock(refreshButton, Avalonia.Controls.Dock.Top);
            refreshButton.Margin = new Avalonia.Thickness(10, 10, 10, 0);
            refreshButton.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            layout.Children.Add(refreshButton);
            layout.Children.Add(scrollViewer);

            logWindow.Content = layout;
            CloseOnEscape(logWindow);
            _logWindow = logWindow;
            logWindow.Closed += (_, _) => _logWindow = null;
            ToolPlacer?.Invoke(logWindow, "log");
            logWindow.Show(this);
        }
        catch (Exception ex)
        {
            SetError($"Failed to open log: {ex.Message}");
        }
    }

    private string GetLastLogEntries(int count)
    {
        try
        {
            if (!File.Exists(_logFilePath))
            {
                return "Log file not found.";
            }

            var lines = File.ReadAllLines(_logFilePath);
            if (lines.Length == 0)
            {
                return "Log file is empty.";
            }

            // Get last 'count' lines (no LINQ - index directly into the array)
            int startIndex = Math.Max(0, lines.Length - count);
            int takeCount = lines.Length - startIndex;
            string[] lastLines = new string[takeCount];
            for (int i = 0; i < takeCount; i++)
            {
                lastLines[i] = lines[startIndex + i];
            }

            return string.Join(Environment.NewLine, lastLines);
        }
        catch (Exception ex)
        {
            return $"Error reading log file: {ex.Message}";
        }
    }

    /// <summary>
    /// Pulls the underlying IFileSystemEntry out of every currently-selected DataGrid row.
    /// Uses vm.Entry directly rather than name-matching against panel.Entries (fragile for
    /// directories, whose VM decorates the name as "[name]") and skips the ".." parent-directory
    /// pseudo-row (vm.Entry is null for it).
    /// </summary>
    private static List<IFileSystemEntry> CollectSelectedEntries(System.Collections.IList? selectedItems)
    {
        var result = new List<IFileSystemEntry>();
        if (selectedItems == null)
            return result;

        for (int i = 0; i < selectedItems.Count; i++)
        {
            if (selectedItems[i] is FileEntryViewModel vm && vm.Entry != null)
            {
                result.Add(vm.Entry);
            }
        }
        return result;
    }

    private void OnLeftSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        SetActivePanel(true);
        if (_leftPanel == null) return;

        var entries = CollectSelectedEntries(LeftPanel.SelectedItems);
        _leftPanel.SelectedEntries = entries;

        if (LeftPanel.SelectedItem is FileEntryViewModel vm && vm.Entry != null)
        {
            _leftPanel.SelectedEntry = vm.Entry;
        }

        SetStatus(entries.Count > 1 ? $"Selected: {entries.Count} items" :
                  entries.Count == 1 ? $"Selected: {entries[0].Name}" : "Ready");
    }

    private void OnRightSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        SetActivePanel(false);
        if (_rightPanel == null) return;

        var entries = CollectSelectedEntries(RightPanel.SelectedItems);
        _rightPanel.SelectedEntries = entries;

        if (RightPanel.SelectedItem is FileEntryViewModel vm && vm.Entry != null)
        {
            _rightPanel.SelectedEntry = vm.Entry;
        }

        SetStatus(entries.Count > 1 ? $"Selected: {entries.Count} items" :
                  entries.Count == 1 ? $"Selected: {entries[0].Name}" : "Ready");
    }

    /// <summary>
    /// Tunnel-phase handler (see the AddHandler call in the constructor) that snapshots the
    /// panel's current SelectedEntries before the DataGrid's own click-to-select logic runs, so a
    /// drag started on an already-multi-selected row can recover the full selection (see
    /// TryBeginDragAsync) instead of only the single row the click collapsed onto.
    /// </summary>
    private void OnPanelPreviewPointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        var panel = ReferenceEquals(sender, LeftPanel) ? _leftPanel : ReferenceEquals(sender, RightPanel) ? _rightPanel : null;

        _dragPress = e;
        _preClickSelection.Clear();
        if (panel != null)
        {
            for (int i = 0; i < panel.SelectedEntries.Count; i++)
            {
                _preClickSelection.Add(panel.SelectedEntries[i]);
            }
        }
    }

    private void OnLeftPanelClick(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        SetActivePanel(true);
        if (ReferenceEquals(sender, LeftPanel))
        {
            _dragStartPoint = e.GetPosition(LeftPanel);
        }
    }

    private void OnRightPanelClick(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        SetActivePanel(false);
        if (ReferenceEquals(sender, RightPanel))
        {
            _dragStartPoint = e.GetPosition(RightPanel);
        }
    }

    private async void OnLeftPanelPointerMoved(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (_leftPanel != null)
            await TryBeginDragAsync(LeftPanel, _leftPanel, e);
    }

    /// <summary>
    /// Builds and loads the properties window for one entry of a pane, the way the pane's kind needs it.
    /// </summary>
    /// <remarks>
    /// The three kinds:
    ///  - a disk image: the window is built from RetroIO's property descriptions on the same live
    ///    mount, and can change what RetroIO says can change.
    ///  - a file on this computer: the same, through RetroIO's local folder source opened on the
    ///    file's folder (read-only, hidden and the dates, as RetroIO describes them; RetroIO de7de47).
    ///  - any other pane: shown as the pane gives it.
    /// </remarks>
    /// <param name="panel">
    /// The pane the entry is in.
    /// </param>
    /// <param name="entry">
    /// The entry to show.
    /// </param>
    /// <returns>
    /// The loaded window, and the folder source opened for it (or null); the caller disposes the
    /// source once the window is closed.
    /// </returns>
    internal static async Task<(PropertiesDialog Dialog, IDisposable? Owned)> OpenPropertiesAsync(IFileSystemPanel panel, IFileSystemEntry entry)
    {
        if (panel is DriverAdapterFileSystemPanel adapter)
        {
            PropertiesDialog image = new PropertiesDialog(entry, adapter.FileSource);
            await image.LoadAsync();
            return (image, null);
        }

        if (panel is NativeFileSystemPanel && System.IO.Path.GetDirectoryName(entry.FullPath) is string folder)
        {
            RetroIO.Storage.Providers.FileSources.LocalFolderFileSource local =
                new RetroIO.Storage.Providers.FileSources.LocalFolderFileSource(folder, readOnly: false);
            PropertiesDialog host = new PropertiesDialog(entry, local, "/" + System.IO.Path.GetFileName(entry.FullPath));
            await host.LoadAsync();
            return (host, local);
        }

        return (new PropertiesDialog(entry), null);
    }

    /// <summary>
    /// Right-click "Properties" (see MainWindow.axaml's DataGrid.ContextMenu). Uses the panel's
    /// selection directly rather than the multi-select GetSelection helper (see
    /// SmartFileOperations) — Properties is a single-item concept (unlike Copy/Move/Delete, which
    /// operate on a batch), so only the anchor SelectedEntry is relevant here.
    /// </summary>
    private async Task ShowPropertiesAsync(IFileSystemPanel? panel)
    {
        if (panel?.SelectedEntry == null)
        {
            SetStatus("No file selected");
            return;
        }

        (PropertiesDialog dialog, IDisposable? local) = await OpenPropertiesAsync(panel, panel.SelectedEntry);

        try
        {
            await dialog.ShowDialog(this);
        }
        finally
        {
            local?.Dispose();
        }

        if (dialog.Changed)
            await panel.RefreshAsync();
    }

    // The full path behind a sidebar item: a folder or file given as a path, or a disk image given as an address.
    // An address of something that is not on this computer has no full path and is given back without its scheme.
    private static string PathOfSidebarItem(string item)
    {
        string path = item.Contains("://", StringComparison.Ordinal) ? PathCleaner.ExtractFilePathFromUri(item) : item;
        return Path.IsPathRooted(path) ? Path.GetFullPath(path) : path;
    }

    /// <summary>
    /// Extracts the physical image file path from a panel's volume URN. Mounted disk images arrive
    /// either as "file:///E:/path/img.ndfs" or as "SCHEME://E:/path/img.ndfs" (e.g. ndfs://),
    /// so strip whatever scheme is present and normalise the separators. Returns the URN unchanged
    /// if it carries no scheme (already a plain path).
    /// </summary>
    private static string ResolveImagePath(string volumeUrn)
    {
        if (string.IsNullOrEmpty(volumeUrn))
            return string.Empty;

        // RetroIO tells a partition ("#a") from a '#' in the file's own name ("Game #1.d64").
        return PathCleaner.ExtractFilePathFromUri(volumeUrn).Replace('/', System.IO.Path.DirectorySeparatorChar);
    }

    /// <summary>
    /// Mounts the panel's currently-selected disk image with an explicit <see cref="MountMode"/>,
    /// replacing that panel's contents. Read-write is required for operations that persist back to
    /// the image (e.g. NDFS rename / clear-entered); when ReadWrite cannot be obtained the factory
    /// throws rather than silently degrading, and we surface that plainly.
    /// </summary>
    private async Task OpenSelectedWithModeAsync(IFileSystemPanel? panel, MountMode mode, bool isLeft)
    {
        if (panel?.SelectedEntry == null)
        {
            SetStatus("No file selected");
            return;
        }

        var entry = panel.SelectedEntry;
        if (entry.IsDirectory)
        {
            SetStatus("Select a disk image file (not a directory) to open read/write or read-only.");
            return;
        }

        string modeLabel = mode == MountMode.ReadWrite ? "read/write" : "read-only";

        try
        {
            string fullPath = Path.GetFullPath(Path.Combine(panel.CurrentPath, entry.Name));
            if (!File.Exists(fullPath))
            {
                SetError($"Cannot open: '{fullPath}' not found.");
                return;
            }

            SetStatus($"Mounting '{entry.Name}' {modeLabel}...");

            string urn = FileUrn.FromPath(fullPath);
            var newPanel = await Task.Run(() => _factory.CreatePanelAsync(urn, mode));
            if (_isClosed)
            {
                (newPanel as IDisposable)?.Dispose();
                return;
            }

            if (isLeft)
            {
                SetPane(left: true, newPanel);
                await RefreshLeftPanelAsync();
            }
            else
            {
                SetPane(left: false, newPanel);
                await RefreshRightPanelAsync();
            }

            UpdatePathBox();
            SetStatus($"✓ Mounted '{entry.Name}' {modeLabel}"
                      + (newPanel.IsReadOnly && mode == MountMode.ReadWrite ? " (driver reports read-only)" : ""));
        }
        catch (IOException ex)
        {
            // MountMode.ReadWrite could not obtain write access — say so instead of degrading.
            SetError($"Cannot mount {modeLabel}: {ex.Message}");
            _logger?.LogError($"Open {modeLabel} failed for '{entry.Name}'", ex);
        }
        catch (Exception ex)
        {
            SetError($"Open {modeLabel} failed: {ex.Message}");
            _logger?.LogError($"Open {modeLabel} failed for '{entry.Name}'", ex);
        }
    }

    // ---- Convert disk image (raw .img/.hdd <-> fixed VHD .vhd) ----------------------------------

    private void OnLeftContextMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        ShowConvertItems(_leftPanel, LeftConvertToVhdMenuItem, LeftConvertToImgMenuItem);
        LeftLoginMenuItem.IsVisible = FolderLogin.FolderFor(_leftPanel, LoginPath(_leftPanel, LeftPanel)) != null;
    }

    private void OnRightContextMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        ShowConvertItems(_rightPanel, RightConvertToVhdMenuItem, RightConvertToImgMenuItem);
        RightLoginMenuItem.IsVisible = FolderLogin.FolderFor(_rightPanel, LoginPath(_rightPanel, RightPanel)) != null;
    }

    // The path a login is asked about: the folder chosen in the list, or else the folder shown.
    private static string LoginPath(IFileSystemPanel? panel, DataGrid grid)
    {
        if (grid.SelectedItem is FileEntryViewModel vm && !vm.IsParentDirectory && vm.Entry != null && vm.Entry.IsDirectory)
        {
            return vm.Entry.FullPath;
        }

        return panel?.CurrentPath ?? "/";
    }

    // "Log in as...": asks for a user for the folder a login covers (RetroIO IUserLogin) and
    // lists the panel again with it.
    private async Task LogInAsAsync(IFileSystemPanel? panel, DataGrid grid, bool left)
    {
        string path = LoginPath(panel, grid);
        string? folder = FolderLogin.FolderFor(panel, path);
        if (panel == null || folder == null)
        {
            return;
        }

        LoginDialog dialog = new LoginDialog(folder, FolderLogin.UserFor(panel, path) ?? string.Empty, null);
        LoginChoice? choice = await dialog.ShowDialog<LoginChoice?>(this);
        if (choice == null)
        {
            return;
        }

        try
        {
            await FolderLogin.LogInAsync(panel, path, choice.User, choice.Password);
            await panel.RefreshAsync();
            SetStatus("Logged in as " + choice.User + " for " + folder);
        }
        catch (RetroIO.Storage.Core.FileSources.FileSourceException ex)
        {
            SetError("" + ex.Message);
        }

        if (left)
            await RefreshLeftPanelAsync();
        else
            await RefreshRightPanelAsync();
    }

    // Opens a folder. When its source refuses the login there (RetroIO LoginRefused), asks for a
    // user and password for the folder the login covers and tries again; cancel leaves the panel
    // where it was. Any other failure is shown in the status line.
    private async Task EnterFolderAsync(IFileSystemPanel panel, IFileSystemEntry entry)
    {
        while (true)
        {
            try
            {
                await panel.NavigateIntoAsync(entry);
                return;
            }
            catch (RetroIO.Storage.Core.FileSources.FileSourceException ex)
                when (ex.Error == RetroIO.Storage.Core.FileSources.FileSourceError.LoginRefused && FolderLogin.FolderFor(panel, entry.FullPath) != null)
            {
                string folder = FolderLogin.FolderFor(panel, entry.FullPath)!;
                LoginDialog dialog = new LoginDialog(folder, FolderLogin.UserFor(panel, entry.FullPath) ?? string.Empty, ex.Message);
                LoginChoice? choice = await dialog.ShowDialog<LoginChoice?>(this);
                if (choice == null)
                {
                    SetError("Not logged in for " + folder);
                    return;
                }

                await FolderLogin.LogInAsync(panel, entry.FullPath, choice.User, choice.Password);
            }
            catch (RetroIO.Storage.Core.FileSources.FileSourceException ex)
            {
                SetError("" + ex.Message);
                return;
            }
            catch (Exception ex)
            {
                // A disk image's driver throws its own kinds of exception (a 1581 partition gives
                // DirectoryNotFoundException). Nothing after this method shows them.
                SetError($"Cannot open {entry.Name}: {ex.Message}");
                _logger?.LogError($"Cannot open {entry.FullPath}", ex);
                return;
            }
        }
    }

    /// <summary>
    /// Shows "Convert to .img..." for a fixed VHD and "Convert to .vhd..." for a raw .img or .hdd on
    /// the local disk; neither for anything else. The choice comes from what the file holds (a VHD
    /// footer at the end or not), the same test the converter uses.
    /// </summary>
    private static void ShowConvertItems(IFileSystemPanel? panel, MenuItem toVhd, MenuItem toImg)
    {
        toVhd.IsVisible = false;
        toImg.IsVisible = false;
        string? path = SelectedLocalFile(panel);
        if (path == null)
        {
            return;
        }

        bool isVhd;
        try
        {
            isVhd = DiskImageConverter.IsFixedVhd(path);
        }
        catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
        {
            // A damaged or dynamic VHD, or a file that cannot be read: offer nothing.
            return;
        }

        if (isVhd)
        {
            toImg.IsVisible = true;
            return;
        }

        string ext = Path.GetExtension(path).ToLowerInvariant();
        toVhd.IsVisible = ext == ".img" || ext == ".hdd";
    }

    // The full path of the panel's selected entry when it is a file on the local disk, else null.
    private static string? SelectedLocalFile(IFileSystemPanel? panel)
    {
        if (panel?.SelectedEntry == null || panel.SelectedEntry.IsDirectory || panel is not NativeFileSystemPanel)
        {
            return null;
        }

        string full = Path.GetFullPath(Path.Combine(panel.CurrentPath, panel.SelectedEntry.Name));
        return File.Exists(full) ? full : null;
    }

    // File menu: the selected file of the active panel when it is a file on the local disk,
    // otherwise an empty dialog where the user picks the source.
    private async Task ShowConvertDialogAsync(IFileSystemPanel? panel, string? sourcePath)
    {
        ConvertDiskImageDialog dialog = new ConvertDiskImageDialog(sourcePath);
        bool done = await dialog.ShowDialog<bool>(this);
        if (!done || dialog.CreatedPath == null)
        {
            return;
        }

        SetStatus($"✓ Converted to {Path.GetFileName(dialog.CreatedPath)}");
        if (panel != null)
        {
            await panel.RefreshAsync();
            if (ReferenceEquals(panel, _leftPanel))
            {
                await RefreshLeftPanelAsync();
            }
            else if (ReferenceEquals(panel, _rightPanel))
            {
                await RefreshRightPanelAsync();
            }
        }
    }

    /// <summary>
    /// Shows disk information for any mounted volume.
    ///
    /// NDFS panels are routed to the dedicated NDFS window, which can do things the generic
    /// one cannot (rename the volume, clear the entered flag, edit the SINTRAN initial-command
    /// buffer). Everything else gets the filesystem-agnostic window, driven by whatever the
    /// driver reports through IVolumeInfoProvider — or a generic description when it reports
    /// nothing, so no filesystem is left with a dead menu item.
    /// </summary>
    private async Task ShowDiskInfoAsync(IFileSystemPanel? panel)
    {
        if (panel == null)
        {
            SetError("Disk Info: no active panel.");
            return;
        }

        // NDFS has a richer, editable screen already - prefer it.
        if (string.Equals(panel.FileSystemType, "NDFS", StringComparison.OrdinalIgnoreCase))
        {
            await ShowNdfsDiskInfoAsync(panel);
            return;
        }

        if (panel is not DriverAdapterFileSystemPanel adapter || adapter.Driver == null)
        {
            SetError($"Disk Info: '{PanelAbilities.FileSystemName(panel)}' panels do not expose a disk image.");
            return;
        }

        try
        {
            var window = new DiskInfoWindow(
                adapter.Driver,
                ResolveImagePath(panel.VolumeUrn) ?? string.Empty,
                panel.IsReadOnly);

            await window.ShowDialog(this);
        }
        catch (Exception ex)
        {
            SetError($"Disk Info failed: {ex.Message}");
            _logger?.LogError("Disk Info failed", ex);
        }
    }

    private static bool CanChangePartitions(IFileSystemPanel? panel) => panel != null && PartitionDraft.WhyNot(panel) == null;

    /// <summary>
    /// Opens the partition window for the disk in a pane, and shows the new partitions after they are written.
    /// </summary>
    private async Task ShowPartitionsAsync(IFileSystemPanel? panel)
    {
        if (panel == null)
            return;

        string? whyNot = PartitionDraft.WhyNot(panel);
        if (whyNot != null)
        {
            SetError(whyNot);
            return;
        }

        try
        {
            PartitionDraft? draft = PartitionDraft.Open(panel);
            if (draft == null)
            {
                SetError("Cannot change partitions: this disk has no partition table");
                return;
            }

            PartitionsDialog dialog = new PartitionsDialog(draft, System.IO.Path.GetFileName(ResolveImagePath(panel.VolumeUrn)));
            await dialog.ShowDialog(this);
            if (!dialog.Written)
                return;

            // The folder a pane shows may be in a partition that is gone, so every pane on this disk goes to the top.
            IFileSystemDriver driver = ((DriverAdapterFileSystemPanel)panel).Driver;
            if (_leftPanel is DriverAdapterFileSystemPanel left && left.Driver == driver)
            {
                await left.NavigateAsync("/");
                await RefreshLeftPanelAsync();
            }

            if (_rightPanel is DriverAdapterFileSystemPanel right && right.Driver == driver)
            {
                await right.NavigateAsync("/");
                await RefreshRightPanelAsync();
            }

            SetStatus(dialog.NotFormatted.Count == 0
                ? "\u2713 Partitions written"
                : "Partitions written; this kind cannot be formatted here: " + string.Join(", ", dialog.NotFormatted));
        }
        catch (Exception ex)
        {
            SetError($"Partitions failed: {ex.Message}");
            _logger?.LogError("Partitions failed", ex);
        }
    }

    /// <summary>
    /// Opens the post-mount NDFS disk info window for a mounted NDFS panel. The window operates on
    /// the SAME live mounted filesystem the panel holds open (reached via the driver adapter), so
    /// its Rename / Clear-Entered actions persist without opening a second handle to the image.
    /// Read-write actions only succeed when the volume was mounted read-write.
    /// </summary>
    private async Task ShowNdfsDiskInfoAsync(IFileSystemPanel? panel)
    {
        if (panel == null)
            return;

        if (!string.Equals(panel.FileSystemType, "NDFS", StringComparison.OrdinalIgnoreCase))
        {
            SetError("NDFS Disk Info: the active panel is not an NDFS volume.");
            return;
        }

        // Reach the live driver behind the panel adapter.
        if (panel is not DriverAdapterFileSystemPanel adapter ||
            adapter.Driver is not NdfsDriver ndfsDriver)
        {
            SetError("NDFS Disk Info: could not reach the live NDFS driver for this panel.");
            return;
        }

        var ndfs = ndfsDriver.GetFileSystem();
        if (ndfs == null)
        {
            SetError("NDFS Disk Info: filesystem is not mounted.");
            return;
        }

        try
        {
            // Hand the window everything it needs — the live filesystem, the metadata service, the
            // image path, and the mount's read-only state — and let it fetch its own data.
            var window = new NdfsDiskInfoWindow(
                ndfs,
                _metadataService,
                ResolveImagePath(panel.VolumeUrn),
                panel.IsReadOnly);

            await window.ShowDialog(this);

            // A rename changes the volume label / directory name — refresh the panel that owns it.
            if (ReferenceEquals(panel, _leftPanel))
                await RefreshLeftPanelAsync();
            else
                await RefreshRightPanelAsync();
        }
        catch (Exception ex)
        {
            SetError($"NDFS Disk Info failed: {ex.Message}");
            _logger?.LogError("NDFS Disk Info failed", ex);
        }
    }

    private async void OnRightPanelPointerMoved(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (_rightPanel != null)
            await TryBeginDragAsync(RightPanel, _rightPanel, e);
    }

    /// <summary>
    /// Manually starts an Avalonia drag gesture once the pointer has moved past a small threshold
    /// while its button is still held over a grid with an active selection. Avalonia's DataGrid
    /// has no built-in "drag a selected row" gesture, so this is the trigger that makes
    /// DragDrop.DoDragDropAsync fire; OnPanelDrop on the other panel completes the operation.
    /// </summary>
    private async Task TryBeginDragAsync(DataGrid grid, IFileSystemPanel panel, Avalonia.Input.PointerEventArgs e)
    {
        if (_dragInProgress || _dragPress == null) return;
        if (!e.GetCurrentPoint(grid).Properties.IsLeftButtonPressed) return;

        var current = e.GetPosition(grid);
        var dx = current.X - _dragStartPoint.X;
        var dy = current.Y - _dragStartPoint.Y;
        if (Math.Abs(dx) < DragStartThreshold && Math.Abs(dy) < DragStartThreshold) return;

        var selection = GetSelection(panel);

        // A plain click on a row that was already part of a multi-selection collapses the
        // DataGrid's live selection down to just that row before this handler ever runs. If the
        // clicked row was in the pre-click snapshot, restore the full prior selection so the drag
        // carries every selected file, not just the one under the pointer.
        if (selection.Count == 1 && _preClickSelection.Count > 1)
        {
            bool wasInPreClickSelection = false;
            for (int i = 0; i < _preClickSelection.Count; i++)
            {
                if (ReferenceEquals(_preClickSelection[i], selection[0]))
                {
                    wasInPreClickSelection = true;
                    break;
                }
            }
            if (wasInPreClickSelection)
                selection = _preClickSelection;
        }

        if (selection.Count == 0) return;

        _dragInProgress = true;
        try
        {
            var data = new Avalonia.Input.DataTransfer();
            data.Add(Avalonia.Input.DataTransferItem.Create(s_dragEntriesFormat, new DragPayload(panel, selection)));
            await DragStarter(
                _dragPress, data, Avalonia.Input.DragDropEffects.Copy | Avalonia.Input.DragDropEffects.Move);
        }
        finally
        {
            _dragInProgress = false;
        }
    }

    /// <summary>
    /// Effect shown while hovering during a drag: Move when Ctrl is held, Copy otherwise. Also
    /// blocks dropping a panel's own selection back onto itself. A completed move still confirms
    /// via MoveEntriesAsync regardless of gesture — this only decides which operation Drop performs.
    /// </summary>
    private void OnPanelDragOver(object? sender, Avalonia.Input.DragEventArgs e)
    {
        var payload = Avalonia.Input.DataTransferExtensions.TryGetValue(e.DataTransfer, s_dragEntriesFormat);
        var targetPanel = ReferenceEquals(sender, LeftPanel) ? _leftPanel : _rightPanel;

        if (payload == null || targetPanel == null || ReferenceEquals(payload.SourcePanel, targetPanel))
        {
            e.DragEffects = Avalonia.Input.DragDropEffects.None;
            return;
        }

        e.DragEffects = (e.KeyModifiers & Avalonia.Input.KeyModifiers.Control) != 0
            ? Avalonia.Input.DragDropEffects.Move
            : Avalonia.Input.DragDropEffects.Copy;
    }

    private async void OnPanelDrop(object? sender, Avalonia.Input.DragEventArgs e)
    {
        var payload = Avalonia.Input.DataTransferExtensions.TryGetValue(e.DataTransfer, s_dragEntriesFormat);
        var targetPanel = ReferenceEquals(sender, LeftPanel) ? _leftPanel : _rightPanel;

        if (payload == null || targetPanel == null || ReferenceEquals(payload.SourcePanel, targetPanel))
            return;

        if ((e.KeyModifiers & Avalonia.Input.KeyModifiers.Control) != 0)
        {
            await MoveEntriesAsync(payload.SourcePanel, targetPanel, payload.Entries);
        }
        else
        {
            await CopyEntriesAsync(payload.SourcePanel, targetPanel, payload.Entries);
        }
    }

    /// <summary>
    /// Drag payload snapshotted at drag-start (see TryBeginDragAsync) — the source panel and the
    /// exact entries selected at that moment, so the drop handler doesn't need to re-read live
    /// panel selection (which could theoretically change during the drag).
    /// </summary>
    private sealed class DragPayload
    {
        public DragPayload(IFileSystemPanel sourcePanel, IReadOnlyList<IFileSystemEntry> entries)
        {
            SourcePanel = sourcePanel;
            Entries = entries;
        }

        public IFileSystemPanel SourcePanel { get; }
        public IReadOnlyList<IFileSystemEntry> Entries { get; }
    }

    private void SetActivePanel(bool leftActive)
    {
        _leftPanelActive = leftActive;
        UpdatePanelVisualState();
        UpdatePathBox();
        UpdateNdfsMenuVisibility();
        UpdateAvailableCommands();
    }

    /// <summary>
    /// True when the panel is showing a mounted NDFS volume.
    /// </summary>
    private static bool IsNdfsPanel(IFileSystemPanel? panel)
    {
        return panel != null &&
               string.Equals(panel.FileSystemType, "NDFS", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Shows the "NDFS Disk Info..." commands only where they make sense: the File-menu entry
    /// follows the ACTIVE panel, while each panel's right-click entry follows that panel. On any
    /// non-NDFS volume they are hidden entirely rather than shown and failing when clicked.
    /// Called whenever the active panel changes or either panel is refreshed/re-mounted.
    /// </summary>
    private void UpdateNdfsMenuVisibility()
    {
        var activePanel = _leftPanelActive ? _leftPanel : _rightPanel;

        if (NdfsDiskInfoMenuItem != null)
            NdfsDiskInfoMenuItem.IsVisible = IsNdfsPanel(activePanel);

        if (LeftNdfsDiskInfoMenuItem != null)
            LeftNdfsDiskInfoMenuItem.IsVisible = IsNdfsPanel(_leftPanel);

        if (RightNdfsDiskInfoMenuItem != null)
            RightNdfsDiskInfoMenuItem.IsVisible = IsNdfsPanel(_rightPanel);

        // "Directory listing..." follows the same rule: only where the disk's driver can draw names.
        if (ListingMenuItem != null)
            ListingMenuItem.IsVisible = DrawsNames(activePanel) != null;

        if (LeftListingMenuItem != null)
            LeftListingMenuItem.IsVisible = DrawsNames(_leftPanel) != null;

        if (RightListingMenuItem != null)
            RightListingMenuItem.IsVisible = DrawsNames(_rightPanel) != null;

        // "Partitions..." only where the disk's driver can change them.
        if (PartitionsMenuItem != null)
            PartitionsMenuItem.IsVisible = CanChangePartitions(activePanel);

        if (LeftPartitionsMenuItem != null)
            LeftPartitionsMenuItem.IsVisible = CanChangePartitions(_leftPanel);

        if (RightPartitionsMenuItem != null)
            RightPartitionsMenuItem.IsVisible = CanChangePartitions(_rightPanel);
    }

    /// <summary>
    /// The panel's driver when it can draw its directory names as the machine does (it offers raw
    /// directory names with a glyph table); otherwise null. No format is named.
    /// </summary>
    private static IRawDirectoryNames? DrawsNames(IFileSystemPanel? panel)
    {
        return panel is DriverAdapterFileSystemPanel adapter
               && adapter.Driver is IRawDirectoryNames raw
               && GlyphRaster.CanDraw(raw.RawLayout)
            ? raw
            : null;
    }

    /// <summary>
    /// Each directory name of the panel's disk drawn from the character ROM, by its place in the
    /// directory; null when the disk does not draw its names or no character ROM has been chosen
    /// (the names are then shown as text). A ROM that cannot be read is reported on the status line.
    /// </summary>
    private Dictionary<int, Avalonia.Media.Imaging.Bitmap>? DrawnNames(IFileSystemPanel? panel)
    {
        IRawDirectoryNames? raw = DrawsNames(panel);
        string? rom = UiSettings.Instance.CharacterRomPath;
        if (raw == null || string.IsNullOrEmpty(rom))
        {
            return null;
        }

        GlyphRaster raster;
        try
        {
            raster = GlyphRaster.Load(rom, raw.RawLayout, 0);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentOutOfRangeException or UnauthorizedAccessException)
        {
            SetError("The names are shown as text: the character ROM could not be read. " + ex.Message);
            return null;
        }

        RawDirectoryEntry[] entries = raw.ReadRawDirectory();
        Dictionary<int, Avalonia.Media.Imaging.Bitmap> drawn = new Dictionary<int, Avalonia.Media.Imaging.Bitmap>(entries.Length);
        for (int i = 0; i < entries.Length; i++)
        {
            drawn[entries[i].Index] = DirectoryListingWindow.NameBitmap(raster, entries[i].Name);
        }
        return drawn;
    }

    // The drawn name of one entry. The driver numbers the files it lists ("DirectoryIndex") the same
    // way as its raw directory names (RawDirectoryEntry.Index): both count the closed directory slots
    // in order.
    private static Avalonia.Media.Imaging.Bitmap? DrawnName(Dictionary<int, Avalonia.Media.Imaging.Bitmap>? drawn, IFileSystemEntry entry)
    {
        if (drawn == null || !entry.Properties.TryGetProperty("DirectoryIndex", out int index))
        {
            return null;
        }
        return drawn.TryGetValue(index, out Avalonia.Media.Imaging.Bitmap? bitmap) ? bitmap : null;
    }

    private async Task ShowListingAsync(IFileSystemPanel? panel)
    {
        IRawDirectoryNames? raw = DrawsNames(panel);
        if (raw == null)
        {
            SetError("Directory listing: this disk's driver does not draw its names.");
            return;
        }

        try
        {
            // The ROM the user chose last time; a new choice in the window is kept for next time.
            var listing = new DirectoryListingWindow(raw, panel!.DisplayName, UiSettings.Instance.CharacterRomPath, path =>
            {
                UiSettings.Instance.CharacterRomPath = path;
                UiSettings.Instance.Save();
            });
            await listing.ShowDialog(this);
        }
        catch (Exception ex)
        {
            SetError("Directory listing failed: " + ex.Message);
        }
    }

    private void UpdatePanelVisualState()
    {
        if (_leftPanelActive)
        {
            LeftPanelBorder.Classes.Remove("panel-inactive");
            LeftPanelBorder.Classes.Add("panel-active");
            RightPanelBorder.Classes.Remove("panel-active");
            RightPanelBorder.Classes.Add("panel-inactive");
        }
        else
        {
            RightPanelBorder.Classes.Remove("panel-inactive");
            RightPanelBorder.Classes.Add("panel-active");
            LeftPanelBorder.Classes.Remove("panel-active");
            LeftPanelBorder.Classes.Add("panel-inactive");
        }
        UpdateBackButtonState();
    }

    private void UpdateBackButtonState()
    {
        // Each pane has its own Back button in its header, enabled while that pane has somewhere to go back to.
        BtnLeftBack.IsEnabled = _leftHistory.CanGoBack();
        BtnRightBack.IsEnabled = _rightHistory.CanGoBack();
    }

    private async void GoBack(bool left)
    {
        SetActivePanel(left);
        var history = left ? _leftHistory : _rightHistory;
        var previousPath = history.GoBack();

        if (previousPath != null)
        {
            try
            {
                await NavigateToPathAsync(previousPath, left);
            }
            catch (Exception ex)
            {
                SetError($"Failed to navigate back: {ex.Message}");
                _logger?.LogError($"Failed to navigate back", ex);
                history.NavigationCompleted();
            }
        }
    }

    private void OnLeftDoubleClick(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        e.Handled = true; // Prevent event from bubbling up
        RunInPane("ui.pane.enter", left: true);
    }

    private void OnRightDoubleClick(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        e.Handled = true; // Prevent event from bubbling up
        RunInPane("ui.pane.enter", left: false);
    }

    private void RunInPane(string command, bool left) => _commands[command].Invoke(new string?[] { left ? "left" : "right" });

    // Opens the selected row: the up row, a folder, or a disk image.
    private async Task EnterSelectedAsync(bool left)
    {
        IFileSystemPanel? panel = PanelOf(left);
        if (panel == null || (left ? LeftPanel : RightPanel).SelectedItem is not FileEntryViewModel vm)
            return;

        if (vm.IsParentDirectory)
        {
            await panel.NavigateUpAsync();
        }
        else if (vm.Entry != null && vm.Entry.IsDirectory)
        {
            await EnterFolderAsync(panel, vm.Entry);
        }
        else
        {
            // Check if it's a disk image - if so, mount it
            // Only a file in a folder of this computer can be looked into; the path of one inside a disk means nothing here.
            if (vm.Entry != null && (IsDiskImage(vm.Entry.Name)
                || (panel is NativeFileSystemPanel && await IsImageFileAsync(Path.Combine(panel.CurrentPath, vm.Entry.Name)))))
                await MountDiskImageAsync(vm.Entry, sourceIsLeft: left);
            return;
        }

        if (left)
            await RefreshLeftPanelAsync();
        else
            await RefreshRightPanelAsync();
    }

    // F-Key Handlers
    private void OnF1Help(object? sender, RoutedEventArgs? e)
    {
        if (_helpWindow != null)
        {
            _helpWindow.Activate();
            return;
        }

        var helpText = @"RetroCommander - Midnight Commander Style

F1  - Help (this screen)
F2  - Create a new disk image
F3  - View file (Text/Hex modes, Bit 7 clearing for NDFS)
F4  - Edit file
F5  - Copy files
F6  - Move files
F7  - New folder
F8  - Delete files
F9  - Mount filesystem
F10 - Quit

Tab        - Switch panels
Enter      - Open the folder or disk image
Ctrl+L     - Type a path in the active pane
Ctrl+B     - Side panel: open, narrow strip, hidden
Ctrl+,     - Settings

File Viewer (F3):
- Text mode with word wrap
- Hex mode with ASCII sidebar
- Clear Bit 7 option for NDFS parity files";

        var helpWindow = new Window
        {
            Title = "Help - RetroCommander",
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 500,
            Height = 400,
            MinWidth = 400,
            MinHeight = 300,
            Content = new ScrollViewer
            {
                Content = new TextBlock
                {
                    Text = helpText,
                    Margin = new Avalonia.Thickness(20),
                    FontFamily = "Consolas",
                    FontSize = 12
                }
            }
        };
        CloseOnEscape(helpWindow);
        _helpWindow = helpWindow;
        helpWindow.Closed += (_, _) => _helpWindow = null;
        ToolPlacer?.Invoke(helpWindow, "help");
        helpWindow.Show(this);
    }

    /// <summary>
    /// F2 / File → New Image. ONE window for every disk the RetroIO drivers can create, built from
    /// their metadata: machine, then disk, then options, then file name. Mounting is a checkbox in
    /// the dialog rather than a follow-up yes/no prompt.
    /// </summary>
    private async void OnF2NewImage(object? sender, RoutedEventArgs? e)
    {
        var dialog = new NewImageDialog();
        bool created = await dialog.ShowDialog<bool>(this);

        if (!created || string.IsNullOrEmpty(dialog.CreatedImagePath) || dialog.CreatedChoice == null)
            return;

        string path = dialog.CreatedImagePath!;
        SetStatus($"✓ Created image: {System.IO.Path.GetFileName(path)}");

        if (!dialog.ShouldMount)
            return;

        // Open it as the layout that was picked, through the driver that made it - not by
        // detection, which cannot tell apart machines whose empty disks are the same bytes.
        var mountResult = _mountManager.MountAsLayout(path, dialog.CreatedChoice.Provider, dialog.CreatedChoice.Layout.Id);
        await ShowNewlyMountedImageAsync(mountResult, path);
    }


    private async Task ShowNewlyMountedImageAsync(
        (RetroCommander.Core.Managers.MountPoint MountPoint, IFileSystemPanel Panel)? mountResult,
        string createdFilePath)
    {
        try
        {
            // The MountManager registered it as a real mount, so it shows up in the sidebar Mounts
            // list and the toolbar dropdown - same as mounting an existing image.
            if (!mountResult.HasValue)
            {
                SetError($"Failed to mount: {System.IO.Path.GetFileName(createdFilePath)}");
                return;
            }

            var mp = mountResult.Value.MountPoint;
            var panel = mountResult.Value.Panel;

            AddMountToUi(mp.DisplayName, mp.Urn, mp.FileSystemType);

            if (_leftPanelActive)
            {
                SetPane(left: true, panel);
                await RefreshLeftPanelAsync();
            }
            else
            {
                SetPane(left: false, panel);
                await RefreshRightPanelAsync();
            }

            SetStatus($"✓ Mounted new image: {System.IO.Path.GetFileName(createdFilePath)}");
        }
        catch (Exception ex)
        {
            SetError($"Failed to mount: {ex.Message}");
        }
    }

    private void OnF3View(object? sender, RoutedEventArgs? e)
    {
        _ = OnF3ViewAsync();
    }

    private async Task OnF3ViewAsync()
    {
        var panel = _leftPanelActive ? _leftPanel : _rightPanel;

        // NDFS: F3 on a TOP-LEVEL entry (which is a user, since at the NDFS root directories are users)
        // shows the user-info / password view instead of trying to view a "file".
        if (panel?.SelectedEntry != null && await TryShowNdfsUserInfoAsync(panel, panel.SelectedEntry))
            return;

        if (panel?.SelectedEntry == null || panel.SelectedEntry.IsDirectory)
        {
            SetStatus("Select a file to view");
            return;
        }

        var entry = panel.SelectedEntry;
        SetStatus($"Loading: {entry.Name}...");

        try
        {
            // Check file size limit (10 MB)
            const long maxSize = 10 * 1024 * 1024;
            if (entry.Size > maxSize)
            {
                SetError($"File too large to view ({entry.Size / (1024 * 1024):F1} MB). Maximum: 10 MB");
                return;
            }

            // Read file content
            byte[] data;
            using (var stream = await entry.OpenReadAsync())
            using (var ms = new MemoryStream())
            {
                await stream.CopyToAsync(ms);
                data = ms.ToArray();
            }

            // Show file viewer dialog
            var dialog = new FileViewerDialog(entry.Name, data);
            await dialog.ShowDialog(this);

            SetStatus($"Viewed: {entry.Name}");
        }
        catch (Exception ex)
        {
            SetError($"Error viewing file: {ex.Message}");
            _logger.LogError($"Error viewing file {entry.Name}", ex);
        }
    }

    /// <summary>
    /// If the selected entry is a top-level NDFS user (a directory at the NDFS root), opens the NDFS
    /// user-info window (identity, quota, dates, friends, password in decimal + ND octal, and a
    /// password reset) and returns true. Returns false for anything else so normal F3 file-viewing
    /// proceeds.
    /// </summary>
    private async Task<bool> TryShowNdfsUserInfoAsync(IFileSystemPanel panel, IFileSystemEntry entry)
    {
        // Only a top-level NDFS directory is a user. Inside a user dir, CurrentPath != "/".
        if (!entry.IsDirectory)
            return false;
        if (!string.Equals(panel.FileSystemType, "NDFS", StringComparison.OrdinalIgnoreCase))
            return false;
        if (panel.CurrentPath != "/")
            return false;

        // Reach the live NDFS driver behind the panel adapter (same pattern as the disk-info window).
        if (panel is not DriverAdapterFileSystemPanel adapter || adapter.Driver is not NdfsDriver ndfsDriver)
            return false;

        var ndfs = ndfsDriver.GetFileSystem();
        if (ndfs == null)
            return false;

        var window = NdfsUserInfoWindow.ForUserName(ndfs, entry.Name, panel.IsReadOnly);
        if (window == null)
        {
            SetError($"NDFS: '{entry.Name}' is not a user.");
            return true;   // still an NDFS top-level directory — don't fall through to file viewing
        }

        try
        {
            await window.ShowDialog(this);
            SetStatus($"Viewed NDFS user '{entry.Name}'.");
        }
        catch (Exception ex)
        {
            SetError($"NDFS user info failed: {ex.Message}");
            _logger?.LogError($"NDFS user info failed for '{entry.Name}'", ex);
        }
        return true;
    }

    private async Task OnF4EditAsync()
    {
        var panel = _leftPanelActive ? _leftPanel : _rightPanel;
        if (panel?.SelectedEntry == null || panel.SelectedEntry.IsDirectory)
        {
            SetStatus("Select a file to edit");
            return;
        }

        if (panel.IsReadOnly)
        {
            SetError("Cannot edit: filesystem is read-only");
            return;
        }

        var entry = panel.SelectedEntry;

        // Same limit as F3 View — this is a plain in-memory TextBox editor, not a streaming one.
        const long maxSize = 10 * 1024 * 1024;
        if (entry.Size > maxSize)
        {
            SetError($"File too large to edit ({entry.Size / (1024 * 1024):F1} MB). Maximum: 10 MB");
            return;
        }

        SetStatus($"Loading: {entry.Name}...");

        try
        {
            byte[] data;
            using (var stream = await entry.OpenReadAsync())
            using (var ms = new MemoryStream())
            {
                await stream.CopyToAsync(ms);
                data = ms.ToArray();
            }

            // A text editor is unsafe for binary data (see FileViewerDialog.IsBinaryData) — the
            // Latin-1 round-trip preserves every byte, but a user editing what looks like garbage
            // text is far more likely to corrupt it by accident than to make an intended change.
            if (FileViewerDialog.IsBinaryData(data))
            {
                SetError($"'{entry.Name}' looks like binary data — use F3 View instead of editing it as text");
                return;
            }

            var dialog = new EditFileDialog(entry.Name, data);
            await dialog.ShowDialog(this);

            if (!dialog.Saved)
            {
                SetStatus("Edit cancelled");
                return;
            }

            using (var saveStream = new MemoryStream(dialog.EditedData))
            {
                await panel.OverwriteAsync(entry, saveStream);
            }

            await (_leftPanelActive ? RefreshLeftPanelAsync() : RefreshRightPanelAsync());
            SetStatus($"Saved: {entry.Name}");
        }
        catch (Exception ex)
        {
            SetError($"Error editing file: {ex.Message}");
            _logger.LogError($"Error editing file {entry.Name}", ex);
        }
    }

    private async Task OnF5CopyAsync()
    {
        OnCopyClick(null, null);
        await Task.CompletedTask;
    }

    private async Task OnF6MoveAsync()
    {
        OnMoveClick(null, null);
        await Task.CompletedTask;
    }

    private async Task OnF7MkdirAsync()
    {
        if (_leftPanel == null || _rightPanel == null) return;

        var activePanel = _leftPanelActive ? _leftPanel : _rightPanel;

        // NDFS has no nested directories — a root-level "directory" IS a user. Word the prompt
        // accordingly so the user understands what they are creating on an NDFS volume.
        bool isNdfs = string.Equals(activePanel.FileSystemType, "NDFS", StringComparison.OrdinalIgnoreCase);
        string title = isNdfs ? "New User" : "New Directory";
        string message = isNdfs
            ? "Enter the name of the new NDFS user:"
            : "Enter the name of the new directory:";

        var name = await ShowInputDialogAsync(title, message, "Create", "");
        if (string.IsNullOrWhiteSpace(name))
        {
            SetStatus("Create cancelled");
            return;
        }
        name = name.Trim();

        try
        {
            SetStatus($"Creating '{name}'...");
            await activePanel.CreateDirectoryAsync(name);
            await (_leftPanelActive ? RefreshLeftPanelAsync() : RefreshRightPanelAsync());
            SetStatus(isNdfs ? $"✓ Created user '{name}'" : $"✓ Created directory '{name}'");
        }
        catch (NotSupportedException)
        {
            SetError($"Cannot create directory: {PanelAbilities.FileSystemName(activePanel)} does not support it");
        }
        catch (Exception ex)
        {
            SetError($"Create failed: {ex.Message}");
            _logger?.LogError($"F7 Mkdir failed for '{name}'", ex);
        }
    }

    private async Task OnF8DeleteAsync()
    {
        OnDeleteClick(null, null);
        await Task.CompletedTask;
    }

    private void OnF9Mount(object? sender, RoutedEventArgs? e)
    {
        OnMountClick(null, null);
    }

    private void OnF10Quit(object? sender, RoutedEventArgs? e)
    {
        Close();
    }

    // Command Line - DISABLED (CommandLine UI element removed)
    /* DISABLED - CommandLine removed from UI
    private async void OnCommandLineKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter)
        {
            var command = CommandLine.Text?.Trim();
            if (string.IsNullOrEmpty(command)) return;

            // Check if it's a path navigation
            if (System.IO.Directory.Exists(command) || command.StartsWith("file:///"))
            {
                try
                {
                    var urn = command.StartsWith("file:///") ? command : "file:///" + command.Replace("\\", "/");
                    var panel = await _factory.CreatePanelAsync(urn);

                    if (_leftPanelActive)
                    {
                        SetPane(left: true, panel);
                        await RefreshLeftPanelAsync();
                    }
                    else
                    {
                        SetPane(left: false, panel);
                        await RefreshRightPanelAsync();
                    }

                    SetStatus($"Navigated to: {command}");
                    CommandLine.Text = "";
                }
                catch (Exception ex)
                {
                    SetError($"Error: {ex.Message}");
                }
            }
            else
            {
                SetError($"Command not recognized: {command}");
                CommandLine.Text = "";
            }

            e.Handled = true;
        }
    }
    */ // END DISABLED CommandLine method

    // Helper: Check if file is a disk image. The extension list comes from the registered drivers
    // (KnownDiskImageTypes), the same list the Settings file links and the Mount dialog use.
    private bool IsDiskImage(string filename)
    {
        return KnownDiskImageTypes.IsKnown(filename);
    }

    // Helper: Detect URN scheme from file extension
    private string DetectUrnScheme(string filename)
    {
        var ext = System.IO.Path.GetExtension(filename).ToLowerInvariant();
        return ext switch
        {
            ".d64" => "d64://",
            ".d71" => "d71://",
            ".d81" => "d81://",
            ".ndfs" => "ndfs://",
            ".img" => "file:///", // IMG uses file provider with auto-detection (can be BSD, NDFS, etc.)
            ".hdd" => "file:///", // HDD is a raw PC hard-disk image, the same bytes as .img
            ".vhd" => "file:///", // fixed VHD: RetroIO recognises the footer at the end and hides it
            ".t64" => "file:///", // T64 uses file provider
            ".vdk" => "file:///", // VDK uses file provider with driver detection
            ".dmk" => "file:///", // DMK uses file provider with driver detection
            _ => "file:///"
        };
    }

    // Looking into a file can mean unpacking an archive, so none of these three is done on the window's thread.
    private static Task<bool> IsImageFileAsync(string path) => Task.Run(() => KnownDiskImageTypes.IsImageFile(path));

    private static Task<List<LayoutOffer>> FindLayoutsAsync(string path) => Task.Run(() => LayoutChooser.Find(path));

    private Task<Dictionary<string, float>> DetectFilesystemTypesAsync(string imagePath) => Task.Run(() => DetectFilesystemTypes(imagePath));

    // Helper: Detect filesystem types and return confidence scores
    // Uses RetroFS library directly through VolumeProviderFactory
    private Dictionary<string, float> DetectFilesystemTypes(string imagePath)
    {
        // Check ALL registered filesystem types automatically (Commodore, containers, NDFS, BSD,
        // FAT, Dragon, ...) instead of a hard-coded subset — passing no types asks the factory to
        // score every registered provider.
        var confidences = _factory.GetDetectionConfidences(imagePath);

        // Map "V7" to "BSD" for compatibility with GenericMountDialog
        if (confidences.TryGetValue("V7", out float v7Confidence))
        {
            confidences["BSD"] = v7Confidence;
            confidences.Remove("V7");
        }

        _logger?.LogInfo($"Detection confidence for {Path.GetFileName(imagePath)} - NDFS: {confidences.GetValueOrDefault("NDFS", 0):F2}, BSD: {confidences.GetValueOrDefault("BSD", 0):F2}, FFS: {confidences.GetValueOrDefault("FFS", 0):F2}");

        return confidences;
    }

    // Helper: Mount disk image file
    private bool _isMounting = false; // Guard to prevent double-mounting

    // Mounts a disk image listed in a panel (double-click, Enter). sourceIsLeft says which
    // panel's folder the entry is in; the mounted image goes to the ACTIVE panel, as before.
    private async Task MountDiskImageAsync(IFileSystemEntry entry, bool sourceIsLeft)
    {
        IFileSystemPanel? sourcePanel = sourceIsLeft ? _leftPanel : _rightPanel;
        if (sourcePanel == null)
        {
            return;
        }

        string fullPath = Path.GetFullPath(Path.Combine(sourcePanel.CurrentPath, entry.Name));
        await MountImageFileAsync(fullPath, _leftPanelActive);
    }

    // Mounts the disk image file at fullPath into the left (toLeft) or right panel.
    // Detection scores every registered driver; when it is unsure, or the disk has partitions
    // (FFS/BSD), the mount dialog lets the user choose. NDFS shows its info dialog first unless
    // the user turned it off. A failed mount offers the mount dialog again to pick another type.
    // Used by the panel double-click and by a file given on the command line at startup.
    private async Task MountImageFileAsync(string fullPath, bool toLeft)
    {
        string fileName = Path.GetFileName(fullPath);

        // Prevent double-mounting
        if (_isMounting)
        {
            _logger?.LogWarning($"Mount already in progress, ignoring duplicate mount request for {fileName}");
            return;
        }

        _isMounting = true;

        try
        {
            SetStatus($"Mounting {fileName}...");

            // A disk that RetroIO's drivers say could belong to more than one machine is opened
            // through their layout choice (remembered per image); the rest goes on as before.
            if (await TryOpenByLayoutAsync(fullPath, toLeft))
            {
                return;
            }

            // Detect filesystem types
            Dictionary<string, float> detectionConfidences = await DetectFilesystemTypesAsync(fullPath);
            if (_isClosed)
            {
                return;
            }

            string? urn = await ChooseMountUrnAsync(fullPath, detectionConfidences);
            if (urn == null)
            {
                SetStatus("Mount cancelled");
                return;
            }

            _logger?.LogInfo($"Mounting disk image: {fileName} as {urn}");

            // Use MountManager to mount the volume
            var mountOptions = new MountOptions
            {
                DisplayName = fileName,
                AutoNavigateToPath = false
            };

            var mountResult = await _mountManager.MountAsync(urn, mountOptions);
            if (_isClosed)
            {
                // The window went away while the image was being read; nothing else would close the file.
                _mountManager.UnmountAll();
                return;
            }

            if (mountResult.HasValue)
            {
                var (mountPoint, panel) = mountResult.Value;
                await ShowMountedImageAsync(mountPoint, panel, toLeft, fileName);
                return;
            }

            // Mount failed - show generic dialog to allow retry with different settings
            SetError($"Mount failed: Could not mount {fileName}");
            _logger?.LogError($"MountManager.MountAsync returned null for {urn}");
            await RetryMountWithDialogAsync(fullPath, detectionConfidences, toLeft);
        }
        catch (Exception ex)
        {
            SetError($"Mount failed: {ex.Message}");
            _logger?.LogError($"Failed to mount {fileName}", ex);

            // On mount failure, show generic dialog to allow retry
            try
            {
                await RetryMountWithDialogAsync(fullPath, await DetectFilesystemTypesAsync(fullPath), toLeft);
            }
            catch (Exception retryEx)
            {
                _logger?.LogError($"Failed to show retry dialog: {retryEx.Message}", retryEx);
            }
        }
        finally
        {
            _isMounting = false;
        }
    }

    // Opens an image through RetroIO's layout choice (LayoutChooser) when a driver that chooses
    // layouts recognises it: the choice kept for the image if it still fits, the one layout RetroIO
    // is sure of, or the user's pick from LayoutChoiceDialog. Returns false when no such driver
    // recognises the image, so the older detection runs. A cancelled choice counts as handled.
    private async Task<bool> TryOpenByLayoutAsync(string fullPath, bool toLeft)
    {
        List<LayoutOffer> offers = await FindLayoutsAsync(fullPath);
        List<CustomLayoutForm> forms = LayoutChooser.CustomForms();
        if (offers.Count == 0)
        {
            // No candidate. When the older detection knows the disk, it opens it as before. When
            // nothing knows it, the drivers' typed-in forms are the remaining way (RetroIO: the
            // driver's refusal on opening is the answer to "does this fit").
            if (forms.Count == 0 || AnyDetected(await DetectFilesystemTypesAsync(fullPath)))
            {
                return false;
            }
        }

        if (_isClosed)
        {
            return true;
        }

        const bool readOnly = false;
        LayoutMemory memory = Layouts;
        DriverAdapterFileSystemPanel? panel = null;
        RememberedLayout? kept = memory.Get(fullPath);
        if (kept != null)
        {
            try
            {
                if (kept.LayoutId != null && LayoutChooser.FindOffer(offers, kept.LayoutId) is LayoutOffer keptOffer)
                {
                    panel = LayoutChooser.Open(fullPath, keptOffer.Provider, kept.LayoutId, null, readOnly);
                }
                else if (kept.Custom != null && LayoutChooser.FindForm(forms, kept.FileSystemType) is CustomLayoutForm keptForm)
                {
                    panel = LayoutChooser.Open(fullPath, keptForm.Provider, null, kept.Custom, readOnly);
                }
            }
            catch (ArgumentException ex)
            {
                // The kept choice no longer fits this image; say so and ask again.
                _logger?.LogWarning($"Kept layout for {fullPath} no longer opens it: {ex.Message}");
            }
        }

        if (panel == null && offers.Count > 0 && !LayoutChooser.NeedsChoice(offers))
        {
            panel = LayoutChooser.Open(fullPath, offers[0].Provider, offers[0].Candidate.Id, null, readOnly);
        }

        if (panel == null)
        {
            var dialog = new LayoutChoiceDialog(fullPath, offers, forms, memory, readOnly);
            panel = await dialog.ShowDialog<DriverAdapterFileSystemPanel?>(this);
            if (panel == null)
            {
                SetStatus("Mount cancelled");
                return true;
            }
        }

        await panel.RefreshAsync();
        if (toLeft)
        {
            SetPane(left: true, panel);
            await RefreshLeftPanelAsync();
        }
        else
        {
            SetPane(left: false, panel);
            await RefreshRightPanelAsync();
        }

        string fileName = Path.GetFileName(fullPath);
        SetStatus($"✓ Mounted {fileName} on {(toLeft ? "left" : "right")} panel");
        AddMountToUi(fileName, panel.VolumeUrn, panel.FileSystemType);
        return true;
    }

    // True when any driver's detection gave the image a score above zero.
    private static bool AnyDetected(Dictionary<string, float> confidences)
    {
        Dictionary<string, float>.Enumerator e = confidences.GetEnumerator();
        while (e.MoveNext())
        {
            if (e.Current.Value > 0f)
            {
                return true;
            }
        }

        return false;
    }

    // Picks the URN to mount an image with: the generic mount dialog when detection is unsure
    // (or the disk needs a partition choice), otherwise the scheme from the file extension and
    // the detection scores. Returns null when the user cancels.
    private async Task<string?> ChooseMountUrnAsync(string fullPath, Dictionary<string, float> detectionConfidences)
    {
        // Determine if we should show generic mount dialog
        float maxConfidence = 0f;
        string detectedType = "";
        Dictionary<string, float>.Enumerator scores = detectionConfidences.GetEnumerator();
        while (scores.MoveNext())
        {
            if (scores.Current.Value > maxConfidence)
            {
                maxConfidence = scores.Current.Value;
                detectedType = scores.Current.Key;
            }
        }
        scores.Dispose();

        // An unsure detection shows the dialog, and so does a disk with partitions to pick from.
        bool showGenericDialog = maxConfidence < KnownDiskImageTypes.SureEnough || detectionConfidences.Count == 0
            || PartitionChoice.IsNeededFor(detectedType, fullPath);

        if (showGenericDialog)
        {
            // Show generic mount dialog for uncertain detection
            var dialog = new GenericMountDialog(fullPath, detectionConfidences);
            bool result = await dialog.ShowDialog<bool>(this);
            return result && !string.IsNullOrEmpty(dialog.SelectedUrn) ? dialog.SelectedUrn : null;
        }

        // Auto-detect URN scheme based on file extension and detection
        string scheme = DetectUrnScheme(fullPath);
        string urn = scheme == FileUrn.Prefix ? FileUrn.FromPath(fullPath) : scheme + fullPath.Replace("\\", "/");
        bool isNdfs = scheme == "ndfs://";

        // If using file:// scheme, use detection results
        if (!isNdfs && scheme == "file:///" &&
            detectionConfidences.TryGetValue("NDFS", out float ndfsConfidence) &&
            detectionConfidences.TryGetValue("BSD", out float bsdConfidence))
        {
            // Only use NDFS if confidence is very high AND significantly higher than BSD
            if (ndfsConfidence > 0.8f && ndfsConfidence > bsdConfidence + 0.2f)
            {
                isNdfs = true;
                urn = "ndfs://" + fullPath.Replace("\\", "/");
                _logger?.LogInfo($"Detected as NDFS with confidence {ndfsConfidence:F2} (BSD: {bsdConfidence:F2})");
            }
            else if (bsdConfidence > 0.5f)
            {
                urn = "bsd://" + fullPath.Replace("\\", "/");
                _logger?.LogInfo($"Detected as BSD with confidence {bsdConfidence:F2} (NDFS: {ndfsConfidence:F2})");
            }
        }

        // Show info dialogs if needed
        if (isNdfs && !RetroCommanderSettings.Load().SkipNdfsInfoDialog)
        {
            bool? result = await ShowNdfsInfoDialogAsync(fullPath);
            if (result != true)
            {
                return null;
            }
        }
        // Note: BSD/FFS special-case handling removed - GenericMountDialog now shows detailed info for all filesystem types

        return urn;
    }

    // Shows the generic mount dialog after a failed mount so the user can pick another
    // filesystem type, and mounts with the choice.
    private async Task RetryMountWithDialogAsync(string fullPath, Dictionary<string, float> detectionConfidences, bool toLeft)
    {
        var retryDialog = new GenericMountDialog(fullPath, detectionConfidences);
        bool retryResult = await retryDialog.ShowDialog<bool>(this);
        if (!retryResult || string.IsNullOrEmpty(retryDialog.SelectedUrn))
        {
            return;
        }

        // Retry with user-selected URN
        string fileName = Path.GetFileName(fullPath);
        var mountOptions = new MountOptions
        {
            DisplayName = fileName,
            AutoNavigateToPath = false
        };

        var retryMountResult = await _mountManager.MountAsync(retryDialog.SelectedUrn, mountOptions);
        if (retryMountResult.HasValue)
        {
            var (mountPoint, panel) = retryMountResult.Value;
            await ShowMountedImageAsync(mountPoint, panel, toLeft, fileName);
        }
    }

    // Puts a freshly mounted image into the left or right panel, reports it on the status line
    // and adds it to the sidebar's Mounts section.
    private async Task ShowMountedImageAsync(MountPoint mountPoint, IFileSystemPanel panel, bool toLeft, string fileName)
    {
        if (toLeft)
        {
            SetPane(left: true, panel);
            await RefreshLeftPanelAsync();
            SetStatus($"✓ Mounted {fileName} on left panel");
        }
        else
        {
            SetPane(left: false, panel);
            await RefreshRightPanelAsync();
            SetStatus($"✓ Mounted {fileName} on right panel");
        }

        // Add to sidebar Mounts section
        AddMountToUi(mountPoint.DisplayName, mountPoint.Urn, mountPoint.FileSystemType);
    }

    // Note: ShowBsdInfoDialogAsync removed - BSD/FFS details now shown in GenericMountDialog Details tab

    // Helper: Show NDFS info dialog
    private async Task<bool?> ShowNdfsInfoDialogAsync(string imagePath)
    {
        try
        {
            // Use metadata service to read NDFS info (NO business logic in UI!)
            var metadata = _metadataService.ReadNdfsMetadata(imagePath);
            if (metadata == null || metadata.HasErrors)
            {
                _logger?.LogError($"Failed to read NDFS metadata: {metadata?.ErrorMessage ?? "Unknown error"}");
                return true; // Continue with mount
            }

            // Show dialog
            var dialog = new NdfsInfoDialog(metadata);
            var result = await dialog.ShowDialog<bool>(this);

            // Save "don't show again" preference
            if (dialog.DontShowAgain)
            {
                var settings = RetroCommanderSettings.Load();
                settings.SkipNdfsInfoDialog = true;
                settings.Save();
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Failed to read NDFS metadata: {ex.Message}", ex);
            // If metadata read fails, it's likely not an NDFS file
            // Don't show dialog and continue with mount (will use auto-detection)
            return true;
        }
    }

    // Navigation Toolbar Handlers - DISABLED (UI elements removed, now in QuickAccessBar/Sidebar)

    /* DISABLED - DriveCombo removed from UI
    private async void OnDriveChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DriveCombo.SelectedItem == null) return;

        var driveText = DriveCombo.SelectedItem.ToString();
        if (string.IsNullOrEmpty(driveText)) return;

        // Extract drive letter (e.g., "C:\" from "C:\ (Windows)")
        var driveLetter = driveText.Substring(0, 3); // "C:\"

        await NavigateToPathAsync(driveLetter);
    }
    */ // END DISABLED OnDriveChanged

    // Shows a Properties details window for a sidebar item (path + mount info).
    private async void OnSidebarPropertiesRequested(object? sender, SidebarItemSelectedEventArgs e)
    {
        var item = e.Item;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Name:        {item.Name}");
        sb.AppendLine($"Type:        {item.ItemType}");
        sb.AppendLine($"Path:        {item.Path}");

        if (item.ItemType == SidebarItemType.Mount)
        {
            var mp = _mountManager.MountPoints.Values.FirstOrDefault(m => m.Urn == item.Path)
                     ?? _mountManager.MountPoints.Values.FirstOrDefault(m =>
                         string.Equals(m.DisplayName, item.Name, StringComparison.OrdinalIgnoreCase));
            if (mp != null)
            {
                sb.AppendLine($"URN:         {mp.Urn}");
                sb.AppendLine($"Filesystem:  {mp.FileSystemType}");
                sb.AppendLine($"Read-only:   {(mp.IsReadOnly ? "Yes" : "No")}");
            }
        }
        else if (!string.IsNullOrEmpty(item.FilesystemType))
        {
            sb.AppendLine($"Filesystem:  {item.FilesystemType}");
        }

        var dialog = new Window
        {
            Title = $"Properties — {item.Name}",
            Width = 480,
            CanResize = false,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        if (this.TryFindResource("UiWindowBrush", out var bg) && bg is Avalonia.Media.IBrush brush)
            dialog.Background = brush;

        var text = new TextBlock
        {
            Text = sb.ToString().TrimEnd(),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            FontFamily = "Consolas, monospace",
            Margin = new Avalonia.Thickness(16)
        };
        text.Classes.Add("fluent-text");

        var close = new Button { Content = "Close", IsDefault = true, IsCancel = true };
        close.Classes.Add("dialog-primary");
        close.Click += (_, _) => dialog.Close();
        var footer = new Border();
        footer.Classes.Add("dialog-footer");
        footer.Child = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { close }
        };
        Grid.SetRow(footer, 1);

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        root.Children.Add(text);
        root.Children.Add(footer);
        dialog.Content = root;

        await dialog.ShowDialog(this);
    }

    // Creates a blank Commodore disk image (D64/D71/D81) via CbmImageFactory.
    private async void OnNewCbmDisk(object? sender, RoutedEventArgs e)
    {
        // --- Small themed dialog: type + name + id ---
        var typeCombo = new ComboBox { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, SelectedIndex = 0 };
        typeCombo.Classes.Add("fluent-combobox");
        typeCombo.Items.Add(new ComboBoxItem { Content = "D64 — 1541 (170 KB)" });
        typeCombo.Items.Add(new ComboBoxItem { Content = "D71 — 1571 (340 KB)" });
        typeCombo.Items.Add(new ComboBoxItem { Content = "D81 — 1581 (800 KB)" });

        var nameBox = new TextBox { Text = "BLANK", MaxLength = 16, PlaceholderText = "Disk name (max 16)" };
        nameBox.Classes.Add("fluent-textbox");
        var idBox = new TextBox { Text = "01", MaxLength = 2, Width = 70 };
        idBox.Classes.Add("fluent-textbox");

        var createBtn = new Button { Content = "Create...", IsDefault = true };
        createBtn.Classes.Add("dialog-primary");
        var cancelBtn = new Button { Content = "Cancel", IsCancel = true };
        cancelBtn.Classes.Add("dialog-secondary");

        var dialog = new Window
        {
            Title = "New Commodore Disk",
            Width = 420,
            CanResize = false,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        if (this.TryFindResource("UiWindowBrush", out var bg) && bg is Avalonia.Media.IBrush brush)
            dialog.Background = brush;

        bool create = false;
        createBtn.Click += (_, _) => { create = true; dialog.Close(); };
        cancelBtn.Click += (_, _) => dialog.Close();

        TextBlock Label(string t)
        {
            var tb = new TextBlock { Text = t, Margin = new Avalonia.Thickness(0, 6, 0, 2) };
            tb.Classes.Add("fluent-text");
            return tb;
        }

        var idRow = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Children = { Label("Disk ID:"), idBox } };

        var body = new StackPanel
        {
            Margin = new Avalonia.Thickness(16),
            Spacing = 4,
            Children = { Label("Disk type:"), typeCombo, Label("Disk name:"), nameBox, idRow }
        };

        var footer = new Border();
        footer.Classes.Add("dialog-footer");
        footer.Child = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 10,
            Children = { createBtn, cancelBtn }
        };
        Grid.SetRow(footer, 1);

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        root.Children.Add(body);
        root.Children.Add(footer);
        dialog.Content = root;

        await dialog.ShowDialog(this);
        if (!create) return;

        RetroIO.Storage.Formats.CbmDiskType type = typeCombo.SelectedIndex switch
        {
            1 => RetroIO.Storage.Formats.CbmDiskType.D71,
            2 => RetroIO.Storage.Formats.CbmDiskType.D81,
            _ => RetroIO.Storage.Formats.CbmDiskType.D64
        };

        string ext = RetroIO.Storage.Formats.CbmImageFactory.ExtensionFor(type);
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Commodore Disk Image",
            DefaultExtension = ext.TrimStart('.'),
            SuggestedFileName = $"{(string.IsNullOrWhiteSpace(nameBox.Text) ? "blank" : nameBox.Text)}{ext}",
            FileTypeChoices = new List<FilePickerFileType>
            {
                new FilePickerFileType("Commodore Disk Images") { Patterns = new[] { "*.d64", "*.d71", "*.d81" } },
                new FilePickerFileType("All Files") { Patterns = new[] { "*.*" } }
            }
        });
        if (file == null) return;

        try
        {
            string path = file.Path.LocalPath;
            string name = string.IsNullOrWhiteSpace(nameBox.Text) ? "BLANK" : nameBox.Text!.Trim();
            string id = string.IsNullOrWhiteSpace(idBox.Text) ? "01" : idBox.Text!.Trim();
            RetroIO.Storage.Formats.CbmImageFactory.CreateBlankFile(type, path, name, id);
            SetStatus($"✓ Created {type} image: {System.IO.Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Create Commodore disk failed: {ex.Message}", ex);
            SetError($"Error creating disk: {ex.Message}");
        }
    }

    // Fired when the user clicks a drive/folder/mount/recent entry in the Quick Access bar.
    // Drive and folder entries carry a real filesystem path; we navigate the active panel there.
    private async void OnQuickAccessItemSelected(object? sender, QuickAccessItemSelectedEventArgs e)
    {
        try
        {
            string path = e.Item.Path;
            if (string.IsNullOrEmpty(path)) return;

            SetStatus($"Navigating to {e.Item.DisplayName}...");
            // A visited folder is not a recent: Recents lists mounted disk images only (AddMountToUi).
            await NavigateToPathAsync(path, _leftPanelActive);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Quick access navigation failed: {ex.Message}");
            SetError($"Error: {ex.Message}");
        }
    }

    private async void OnQuickAccessClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag == null) return;

        var folder = button.Tag.ToString();
        string? path = folder switch
        {
            "Desktop" => Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "Documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Downloads" => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            "Pictures" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "Music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            _ => null
        };

        if (path != null)
        {
            await NavigateToPathAsync(path);
        }
    }

    /* DISABLED - PathBox removed from UI
    private async void OnPathBoxKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter)
        {
            var path = PathBox.Text?.Trim();
            if (!string.IsNullOrEmpty(path))
            {
                await NavigateToPathAsync(path);
            }
            e.Handled = true;
        }
    }

    private async void OnGoClick(object? sender, RoutedEventArgs e)
    {
        // DISABLED - PathBox removed from UI
        /* var path = PathBox.Text?.Trim();
        if (!string.IsNullOrEmpty(path))
        {
            await NavigateToPathAsync(path);
        }
    }
    */ // END DISABLED PathBox handlers

    private async Task NavigateToPathAsync(string path, bool? targetPanel = null)
    {
        try
        {
            if (string.IsNullOrEmpty(path))
            {
                SetError("Invalid path");
                return;
            }

            SetStatus($"Navigating to {path}...");

            // Construct URN
            var urn = path.Contains("://")
                ? path
                : FileUrn.FromPath(path);

            // Create panel for this path
            var panel = await _factory.CreatePanelAsync(urn);

            // Navigate to target panel (use active panel if not specified)
            bool navigateToLeft = targetPanel ?? _leftPanelActive;
            if (navigateToLeft)
            {
                SetPane(left: true, panel);
                await RefreshLeftPanelAsync();
            }
            else
            {
                SetPane(left: false, panel);
                await RefreshRightPanelAsync();
            }

            UpdatePathBox();
            SetStatus($"✓ Navigated to {path}");
        }
        catch (Exception ex)
        {
            SetError($"Navigation failed: {ex.Message}");
            _logger?.LogError($"Failed to navigate to {path}", ex);
            throw; // Re-throw so caller can handle it
        }
    }

    // Load existing mounts from MountManager and populate sidebar
    // Registers a mount in BOTH mount surfaces: the sidebar "Mounts" section and the toolbar's
    // "Mounts" dropdown (QuickAccessBar). Keeping them in sync here means every mount path only
    // has to call one method.
    private void AddMountToUi(string name, string urn, string fileSystemType)
    {
        NavigationSidebar.ViewModel.AddMount(name, urn, fileSystemType);
        ShowMountCount();

        // Recents lists the disk images mounted lately, by their file, so a click mounts that image again. A mount
        // that is not an image file (a server) is not a recent image. The file has just been opened as an image, so it is
        // not looked into again here, on the window's thread.
        string imagePath = PathCleaner.ExtractFilePathFromUri(urn);
        if (Path.IsPathRooted(imagePath) && File.Exists(imagePath))
            NavigationSidebar.ViewModel.AddRecentItem(Path.GetFullPath(imagePath), fileSystemType);

        // A pane that shows it was filled before its name was in the list.
        ShowSubject(_leftPanelActive ? _leftPanel : _rightPanel);
    }

    // Removes a mount from both the sidebar and the toolbar dropdown.
    private void RemoveMountFromUi(string path)
    {
        NavigationSidebar.ViewModel.RemoveMount(path);
        ShowMountCount();
    }

    // The mount count at the right of the bottom row, from the sidebar's Mounts section.
    private void ShowMountCount()
    {
        int n = NavigationSidebar.ViewModel.MountsSection.Items.Count;
        MountCountText.Text = n == 0 ? "No mounts" : n == 1 ? "1 mount" : n + " mounts";
        Frame.SidePanelSummary = MountCountText.Text;
    }

    private void LoadExistingMounts()
    {
        try
        {
            foreach (var mountPoint in _mountManager.MountPoints.Values)
            {
                AddMountToUi(
                    mountPoint.DisplayName,
                    mountPoint.Urn,
                    mountPoint.FileSystemType);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError($"Failed to load existing mounts: {ex.Message}", ex);
        }
    }

    // Open a Mount favorite: reuse the live mount if it is still mounted, otherwise re-mount the
    // disk image from the favorite's URN (which encodes the file path + scheme) and re-register it
    // in the Mounts surfaces. This is what makes favorites survive auto-unmount.
    private async Task OpenFavoriteMountAsync(SidebarItemViewModel favorite, bool toLeft)
    {
        try
        {
            string urn = favorite.Path;

            // 1) Already mounted? Just open its panel.
            MountPoint? live = _mountManager.MountPoints.Values.FirstOrDefault(mp =>
                string.Equals(mp.Urn, urn, StringComparison.OrdinalIgnoreCase));

            IFileSystemPanel? panel = live != null ? _panelManager.GetPanel(live.Id) : null;

            // 2) Not mounted, and the favorite is a disk image file: open it the way a click on
            // the file does, so the layout the user chose for it (which machine wrote it) is used
            // again instead of a fresh guess, and a choice is asked for when there is none.
            if (panel == null)
            {
                string imagePath = PathCleaner.ExtractFilePathFromUri(urn);
                if (KnownDiskImageTypes.IsImageFile(imagePath))
                {
                    await MountImageFileAsync(Path.GetFullPath(imagePath), toLeft);
                    return;
                }
            }

            // 3) Not mounted (or panel gone) -> (re)mount from the URN.
            if (panel == null)
            {
                SetStatus($"Mounting {favorite.Name}...");
                var result = await _mountManager.MountAsync(urn, new MountOptions { AutoNavigateToPath = false });
                if (!result.HasValue)
                {
                    SetError($"Failed to mount favorite: {favorite.Name}");
                    return;
                }

                panel = result.Value.Panel;
                MountPoint mp = result.Value.MountPoint;

                // Re-register in the sidebar Mounts list + toolbar dropdown if it isn't there yet.
                AddMountToUi(mp.DisplayName, mp.Urn, mp.FileSystemType);
            }

            if (toLeft)
            {
                SetPane(left: true, panel);
                await RefreshLeftPanelAsync();
            }
            else
            {
                SetPane(left: false, panel);
                await RefreshRightPanelAsync();
            }
            SetStatus($"✓ Opened favorite {favorite.Name}");
        }
        catch (Exception ex)
        {
            SetError($"Failed to open favorite: {ex.Message}");
            _logger?.LogError($"OpenFavoriteMount failed for {favorite.Name}", ex);
        }
    }

    // New Fluent UI Event Handlers
    // Internal so headless tests can drive a sidebar click; only the sidebar calls it otherwise.
    internal async void OnSidebarItemSelected(object? sender, SidebarItemSelectedEventArgs e)
    {
        Tabs.Show(FilesTab);
        try
        {
            _logger?.LogInfo($"Sidebar item selected: {e.Item.Name} -> {e.Item.Path}");

            // Honour an explicit "Open in Left/Right Panel" choice; a normal click uses the active panel.
            bool toLeft = e.PanelExplicit ? e.OpenInLeftPanel : _leftPanelActive;

            // A Favorite is a shortcut. A Mount favorite re-mounts by URN if its disk is no longer
            // mounted (important once auto-unmount is enabled); any other kind just navigates.
            if (e.Item.ItemType == SidebarItemType.Favorite)
            {
                if (e.Item.OriginType == SidebarItemType.Mount)
                {
                    await OpenFavoriteMountAsync(e.Item, toLeft);
                }
                else
                {
                    await NavigateToPathAsync(e.Item.Path, toLeft);
                }
                return;
            }

            // A saved connection opens at once when everything is kept; otherwise the Open window
            // shows it, filled in, to give the password or correct it.
            if (e.Item.ItemType == SidebarItemType.Server)
            {
                await OpenSavedServerAsync(e.Item.Path, toLeft);
                return;
            }

            // If it's already a mount, just navigate to it (it's already mounted)
            if (e.Item.ItemType == SidebarItemType.Mount)
            {
                _logger?.LogInfo($"Mount item clicked: {e.Item.Name} -> {e.Item.Path}");

                // Try multiple strategies to find the mount point
                MountPoint? mountPoint = null;

                // Strategy 1: Exact URN match
                mountPoint = _mountManager.MountPoints.Values.FirstOrDefault(mp => mp.Urn == e.Item.Path);

                // Strategy 2: Try matching by normalized file path
                if (mountPoint == null)
                {
                    string sidebarPath = PathOfSidebarItem(e.Item.Path);

                    // Try to find mount by matching file paths
                    mountPoint = _mountManager.MountPoints.Values.FirstOrDefault(mp =>
                        string.Equals(PathOfSidebarItem(mp.Urn), sidebarPath, StringComparison.OrdinalIgnoreCase));
                }

                // Strategy 3: Try matching by display name (fallback)
                if (mountPoint == null)
                {
                    mountPoint = _mountManager.MountPoints.Values.FirstOrDefault(mp =>
                        string.Equals(mp.DisplayName, e.Item.Name, StringComparison.OrdinalIgnoreCase));
                }

                if (mountPoint != null)
                {
                    // Get the panel for this mount
                    var panel = _panelManager.GetPanel(mountPoint.Id);
                    if (panel == null)
                    {
                        // Panel not found - try to get it from MountManager (will recreate if needed)
                        _logger?.LogWarning($"Panel not found for mount {mountPoint.Id}, requesting from MountManager");
                        var mountResult = await _mountManager.MountAsync(mountPoint.Urn, new MountOptions { AutoNavigateToPath = false });
                        if (mountResult.HasValue)
                        {
                            panel = mountResult.Value.Panel;
                            mountPoint = mountResult.Value.MountPoint; // Update in case ID changed
                        }
                    }

                    if (panel != null)
                    {
                        // Navigate to the mounted panel (honouring an explicit panel choice)
                        if (toLeft)
                        {
                            SetPane(left: true, panel);
                            await RefreshLeftPanelAsync();
                            SetStatus($"✓ Navigated to {e.Item.Name}");
                        }
                        else
                        {
                            SetPane(left: false, panel);
                            await RefreshRightPanelAsync();
                            SetStatus($"✓ Navigated to {e.Item.Name}");
                        }

                        _logger?.LogInfo($"Successfully navigated to mounted volume: {mountPoint.Urn} (ID: {mountPoint.Id})");
                        return;
                    }
                    else
                    {
                        _logger?.LogError($"Failed to get panel for mount {mountPoint.Id} even after MountManager request");
                        SetError($"Failed to access mount: {e.Item.Name}");
                        return; // Don't try to remount
                    }
                }
                else
                {
                    _logger?.LogWarning($"Mount point not found for {e.Item.Path}, but item is marked as Mount type");
                    SetError($"Mount not found: {e.Item.Name}. It may have been unmounted.");
                    return; // Don't try to remount - the mount should already exist
                }
            }

            string actualPath = PathOfSidebarItem(e.Item.Path);
            _logger?.LogInfo($"Sidebar item {e.Item.Path} is {actualPath}");

            // Final check - ensure path exists and is absolute
            if (!Path.IsPathRooted(actualPath))
            {
                _logger?.LogError($"Path is not absolute after extraction: {actualPath} (original: {e.Item.Path})");
                SetError($"Invalid path: {actualPath}");
                return;
            }

            // Check if it's a directory (drive or user folder) - navigate directly
            if (Directory.Exists(actualPath))
            {
                _logger?.LogInfo($"Navigating to directory: {actualPath}");
                // A visited folder is not a recent: Recents lists mounted disk images only (AddMountToUi).
                await NavigateToPathAsync(actualPath, toLeft);

                _logger?.LogInfo($"Successfully navigated to directory: {actualPath}");
                return;
            }

            // A disk image file: mount it with the same helper as the panel double-click and the
            // startup image (detection, the mount dialog when unsure, the retry dialog on failure,
            // and the guard against mounting twice at once). It goes to the panel the user chose
            // ("Open in Left/Right Panel"), else the active one; the old copy of this code always
            // used the active panel and ignored that choice for disk images.
            if (KnownDiskImageTypes.IsImageFile(actualPath))
            {
                await MountImageFileAsync(actualPath, toLeft);
                return; // Never navigate into an image file
            }
            // Regular navigation for directories/drives
            SetStatus($"Navigating to {e.Item.Name}...");
            // A visited folder is not a recent: Recents lists mounted disk images only (AddMountToUi).
            await NavigateToPathAsync(e.Item.Path, toLeft);

            _logger?.LogInfo($"Successfully navigated to {e.Item.Path}");
        }
        catch (Exception ex)
        {
            SetError($"Navigation failed: {ex.Message}");
            _logger?.LogError($"Error navigating to {e.Item.Path}: {ex.Message}", ex);
        }
    }

    private void OnSidebarMountRequested(object? sender, SidebarItemSelectedEventArgs e)
    {
        // NavigationSidebar only raises this for SidebarItemType.Drive (see CanMount in
        // NavigationSidebarViewModel). MountDialog has no path-seeding support, so this opens the
        // exact same "Mount New..." flow the toolbar's Mount button already uses, into whichever
        // panel is currently active — same behavior as OnMountClick.
        _logger?.LogInfo($"Mount requested from sidebar: {e.Item.Name}");
        OnMountClick(sender, null);
    }

    private async void OnSidebarUnmountRequested(object? sender, SidebarItemSelectedEventArgs e)
    {
        try
        {
            if (e.Item.ItemType != SidebarItemType.Mount)
                return;

            _logger?.LogInfo($"Unmount requested: {e.Item.Name} -> {e.Item.Path}");
            SetStatus($"Unmounting {e.Item.Name}...");

            // Find mount point by URN/path
            var mountPoint = _mountManager.MountPoints.Values.FirstOrDefault(mp => mp.Urn == e.Item.Path);

            if (mountPoint != null)
            {
                // Unmount via MountManager
                var success = _mountManager.Unmount(mountPoint.Id);

                if (success)
                {
                    // Remove from sidebar
                    RemoveMountFromUi(e.Item.Path);

                    // If this mount is currently displayed in a panel, clear it
                    if (_leftPanel?.Id == mountPoint.Id)
                    {
                        SetPane(left: true, null);
                        _leftEntries.Clear();
                    }
                    if (_rightPanel?.Id == mountPoint.Id)
                    {
                        SetPane(left: false, null);
                        _rightEntries.Clear();
                    }

                    SetStatus($"✓ Unmounted {e.Item.Name}");
                    _logger?.LogInfo($"Successfully unmounted {e.Item.Name}");
                }
                else
                {
                    SetError($"Failed to unmount {e.Item.Name}");
                    _logger?.LogError($"Unmount failed for {e.Item.Name}");
                }
            }
            else
            {
                SetError($"Mount point not found: {e.Item.Name}");
                _logger?.LogWarning($"Mount point not found in MountManager: {e.Item.Path}");
            }
        }
        catch (Exception ex)
        {
            SetError($"Unmount failed: {ex.Message}");
            _logger?.LogError($"Error unmounting {e.Item.Name}: {ex.Message}", ex);
        }
    }

    private async void OnLeftPanelRowClick(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        // Panel row clicks are handled by OnLeftDoubleClick - keep this for compatibility
    }

    private async void OnRightPanelRowClick(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        // Panel row clicks are handled by OnRightDoubleClick - keep this for compatibility
    }

    private void OnLeftPanelKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter)
            RunInPane("ui.pane.enter", left: true);
    }

    private void OnRightPanelKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter)
            RunInPane("ui.pane.enter", left: false);
    }

    private async void OnLeftUpClick(object? sender, RoutedEventArgs e)
    {
        if (_leftPanel != null)
        {
            if (_leftPanel.CanNavigateUp())
            {
                await _leftPanel.NavigateUpAsync();
                await RefreshLeftPanelAsync();
            }
            else
            {
                SetStatus("Already at root directory");
            }
        }
    }

    private async void OnRightUpClick(object? sender, RoutedEventArgs e)
    {
        if (_rightPanel != null)
        {
            if (_rightPanel.CanNavigateUp())
            {
                await _rightPanel.NavigateUpAsync();
                await RefreshRightPanelAsync();
            }
            else
            {
                SetStatus("Already at root directory");
            }
        }
    }

    // A yes/no question in RetroFrame's blocking window (UI style guide section 7): the question, one plain sentence,
    // the main button that says what it does (Enter) and Cancel (Esc); a main action that destroys something has the
    // danger style.
    private Task<bool> ShowConfirmationDialogAsync(string heading, string? text, string action, DialogKind kind, bool danger)
    {
        return Dialogs.ConfirmAsync(this, new DialogRequest
        {
            AppName = "RetroCommander",
            Kind = kind,
            Heading = heading,
            Text = text,
            Buttons = new[] { action },
            Danger = danger,
        });
    }

    // Asks for a name in RetroFrame's blocking window: the question, one sentence, a text box that starts selected, the
    // main button (Enter, off while the box is blank) and Cancel. Returns the text trimmed, or null for Cancel/Esc/X.
    private Task<string?> ShowInputDialogAsync(string heading, string message, string action, string defaultValue)
    {
        return Dialogs.AskTextAsync(this, new DialogRequest
        {
            AppName = "RetroCommander",
            Kind = DialogKind.Question,
            Heading = heading,
            Text = message,
            Input = defaultValue,
            Buttons = new[] { action },
        });
    }
}

/// <summary>
/// One row in a file panel's grid: either a file system entry or the "go up" row for the parent directory.
/// </summary>
public class FileEntryViewModel
{
    private readonly IFileSystemEntry? _entry;
    private readonly string? _parentDirName;
    private readonly ListingColumns _columns;

    /// <summary>
    /// Creates a row for an entry, or a parent-directory row when <paramref name="parentDirName"/> is given.
    /// </summary>
    /// <param name="entry">
    /// The file system entry this row shows, or null for a row with no entry.
    /// </param>
    /// <param name="parentDirName">
    /// The text to show as the name of a parent-directory row, or null for a normal row.
    /// </param>
    /// <param name="nameImage">
    /// The name drawn the way the disk's machine shows it, shown instead of the text; null to show the text.
    /// </param>
    /// <param name="columns">
    /// What the volume's file system shows besides name, size and date (a UNIX disk's mode, for example); null
    /// for nothing.
    /// </param>
    public FileEntryViewModel(IFileSystemEntry? entry, string? parentDirName = null, Avalonia.Media.Imaging.Bitmap? nameImage = null, ListingColumns? columns = null)
    {
        _entry = entry;
        _parentDirName = parentDirName;
        NameImage = nameImage;
        _columns = columns ?? ListingColumns.None;

        // The texts are worked out once: the grid asks for them each time a row comes into view.
        string[] extra = new string[_columns.Columns.Count];
        for (int i = 0; i < extra.Length; i++)
        {
            extra[i] = _entry == null || _parentDirName != null ? string.Empty : _columns.Text(_entry, _columns.Columns[i]);
        }

        ExtraTexts = extra;
        NameSuffix = _entry == null || _parentDirName != null ? string.Empty : _columns.NameSuffix(_entry);
    }

    /// <summary>
    /// Gets the texts of the volume's own columns (<see cref="ListingColumns.Columns"/>), in their order; the grid's
    /// extra columns bind to them by index.
    /// </summary>
    public IReadOnlyList<string> ExtraTexts { get; }

    /// <summary>
    /// Gets the text shown after the name, " -> target" for a symbolic link, or an empty string.
    /// </summary>
    public string NameSuffix { get; }

    /// <summary>
    /// Gets whether there is a text after the name.
    /// </summary>
    public bool HasNameSuffix => NameSuffix.Length > 0;

    /// <summary>
    /// Gets the name drawn from the character ROM (one bitmap pixel per ROM pixel), or null when the name is
    /// shown as text.
    /// </summary>
    public Avalonia.Media.Imaging.Bitmap? NameImage { get; }

    /// <summary>
    /// Gets whether the name is shown as a drawing (<see cref="NameImage"/>) rather than as text.
    /// </summary>
    public bool HasNameImage => NameImage != null;

    /// <summary>
    /// Gets whether the name is shown as text.
    /// </summary>
    public bool HasNoNameImage => NameImage == null;

    /// <summary>
    /// Gets the drawn name's width on screen: each ROM pixel twice as wide and high, so 8-pixel glyphs fill a row.
    /// </summary>
    public double NameImageWidth => NameImage == null ? 0 : NameImage.PixelSize.Width * 2;

    /// <summary>
    /// Gets the drawn name's height on screen (see <see cref="NameImageWidth"/>).
    /// </summary>
    public double NameImageHeight => NameImage == null ? 0 : NameImage.PixelSize.Height * 2;

    /// <summary>
    /// Gets the file system entry this row shows, or null if the row has none.
    /// </summary>
    public IFileSystemEntry? Entry => _entry;

    /// <summary>
    /// Gets whether this row was made with a parent-directory name, which marks it as the "go up" row.
    /// </summary>
    public bool IsParentDirectory => _parentDirName != null;

    /// <summary>
    /// Gets the name shown in the grid: the parent-directory text for the "go up" row, otherwise the entry's own
    /// name, or an empty string when there is no entry.
    /// </summary>
    /// <remarks>
    /// A folder is told apart by its icon (<see cref="IsFolder"/>), not by brackets round its name.
    /// </remarks>
    public string Name
    {
        get
        {
            if (_parentDirName != null) return _parentDirName;
            return _entry?.Name ?? "";
        }
    }

    /// <summary>
    /// Gets whether the row is a folder, shown with a folder icon.
    /// </summary>
    public bool IsFolder => _parentDirName == null && _entry != null && _entry.IsDirectory;

    /// <summary>
    /// Gets whether the row is a file, shown with a file icon.
    /// </summary>
    public bool IsFile => _parentDirName == null && _entry != null && !_entry.IsDirectory;

    /// <summary>
    /// Gets the size column text: the size in bytes with thousands separators for a file, and an empty string for a
    /// folder, the "go up" row, or a row with no entry.
    /// </summary>
    public string SizeFormatted
    {
        get
        {
            if (_parentDirName != null || _entry == null) return "";

            // A property the file system shows in place of the size (a UNIX device's major and minor number).
            string? instead = _columns.SizeText(_entry);
            if (instead != null) return instead;
            if (_entry.IsDirectory) return "";
            return $"{_entry.Size:N0}";
        }
    }

    /// <summary>
    /// Gets the modified date as yyyy-MM-dd HH:mm, or an empty string for the "go up" row or when there is no date.
    /// </summary>
    public string ModifiedFormatted
    {
        get
        {
            if (_parentDirName != null) return "";
            return EntryTimes.Shown(_entry?.ModifiedDate)?.ToString("yyyy-MM-dd HH:mm") ?? "";
        }
    }
}
