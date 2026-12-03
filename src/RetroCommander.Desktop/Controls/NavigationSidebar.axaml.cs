//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RetroFrame.Avalonia.Controls;
using RetroCommander.Desktop.ViewModels;

namespace RetroCommander.Desktop.Controls
{
    /// <summary>
    /// The left-hand navigation sidebar: collapsible sections for This PC, user folders,
    /// favorites, recents and mounts, with a context menu on each item.
    /// </summary>
    public partial class NavigationSidebar : UserControl
    {
        /// <summary>
        /// Gets the view model that holds the sidebar sections. The constructor creates it and
        /// sets it as the control's data context.
        /// </summary>
        public NavigationSidebarViewModel ViewModel { get; }

        /// <summary>
        /// Identifies the <see cref="SelectedItem"/> styled property.
        /// </summary>
        public static readonly StyledProperty<SidebarItemViewModel?> SelectedItemProperty =
            AvaloniaProperty.Register<NavigationSidebar, SidebarItemViewModel?>(nameof(SelectedItem));

        /// <summary>
        /// Gets or sets the sidebar item the user last clicked or right-clicked, or null when none.
        /// </summary>
        public SidebarItemViewModel? SelectedItem
        {
            get => GetValue(SelectedItemProperty);
            set => SetValue(SelectedItemProperty, value);
        }

        /// <summary>
        /// Identifies the bubbling routed event registered for <see cref="ItemSelected"/>.
        /// </summary>
        /// <remarks>
        /// The control raises <see cref="ItemSelected"/> as a plain CLR event; this routed event
        /// is registered but not raised by the code in this class.
        /// </remarks>
        public static readonly RoutedEvent<SidebarItemSelectedEventArgs> ItemSelectedEvent =
            RoutedEvent.Register<NavigationSidebar, SidebarItemSelectedEventArgs>(nameof(ItemSelected), RoutingStrategies.Bubble);

        /// <summary>
        /// Raised when the user clicks a sidebar item, or picks "Open in Left Panel" or
        /// "Open in Right Panel" from its context menu.
        /// </summary>
        public event EventHandler<SidebarItemSelectedEventArgs>? ItemSelected;

        /// <summary>
        /// Identifies the bubbling routed event registered for <see cref="UnmountRequested"/>.
        /// </summary>
        /// <remarks>
        /// The control raises <see cref="UnmountRequested"/> as a plain CLR event; this routed
        /// event is registered but not raised by the code in this class.
        /// </remarks>
        public static readonly RoutedEvent<SidebarItemSelectedEventArgs> UnmountRequestedEvent =
            RoutedEvent.Register<NavigationSidebar, SidebarItemSelectedEventArgs>(nameof(UnmountRequested), RoutingStrategies.Bubble);

        /// <summary>
        /// Raised when the user picks "Unmount" from the context menu and the selected item is a
        /// <see cref="SidebarItemType.Mount"/> item.
        /// </summary>
        public event EventHandler<SidebarItemSelectedEventArgs>? UnmountRequested;

        // Raised when the user picks "Mount" on a drive item; MainWindow opens the same Mount
        // dialog the toolbar's Mount button does (MountDialog has no path-seeding support, so
        // there's nothing more specific to pass through than which item triggered it).
        /// <summary>
        /// Identifies the bubbling routed event registered for <see cref="MountRequested"/>.
        /// </summary>
        /// <remarks>
        /// The control raises <see cref="MountRequested"/> as a plain CLR event; this routed
        /// event is registered but not raised by the code in this class.
        /// </remarks>
        public static readonly RoutedEvent<SidebarItemSelectedEventArgs> MountRequestedEvent =
            RoutedEvent.Register<NavigationSidebar, SidebarItemSelectedEventArgs>(nameof(MountRequested), RoutingStrategies.Bubble);

        /// <summary>
        /// Raised when the user picks "Mount" from the context menu of a sidebar item.
        /// </summary>
        public event EventHandler<SidebarItemSelectedEventArgs>? MountRequested;

        // Raised when the user picks "Properties" on a sidebar item; MainWindow shows the details.
        /// <summary>
        /// Raised when the user picks "Properties" from the context menu of a sidebar item.
        /// </summary>
        public event EventHandler<SidebarItemSelectedEventArgs>? PropertiesRequested;

        /// <summary>
        /// Creates the sidebar, builds its view model and sets that view model as the data context.
        /// </summary>
        public NavigationSidebar()
        {
            InitializeComponent();
            ViewModel = new NavigationSidebarViewModel();
            DataContext = ViewModel;
            SidebarSectionViewModel[] sections = Sections();
            for (int i = 0; i < sections.Length; i++)
                sections[i].Items.CollectionChanged += OnItemsChanged;
            ShowRows();
        }

        // The sections, top to bottom.
        private SidebarSectionViewModel[] Sections() => new[]
        {
            ViewModel.ThisPcSection, ViewModel.UserFoldersSection, ViewModel.FavoritesSection,
            ViewModel.RecentsSection, ViewModel.MountsSection, ViewModel.ServersSection,
        };

        private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ShowRows();

        // The frame around the window, whose side panel can be the narrow strip.
        private AppFrame? _frame;

        /// <inheritdoc/>
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _frame = this.FindAncestorOfType<AppFrame>();
            if (_frame != null)
                _frame.PropertyChanged += OnFramePropertyChanged;
            ShowStrip();
        }

        /// <inheritdoc/>
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            if (_frame != null)
                _frame.PropertyChanged -= OnFramePropertyChanged;
            _frame = null;
            base.OnDetachedFromVisualTree(e);
        }

        private void OnFramePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == AppFrame.SidePanelStateProperty)
                ShowStrip();
        }

        // In the strip a section with no icons to show, empty or folded, would only be a second line under the one
        // above, so it is hidden there. Done here and not by a style: the frame tells only a side menu that is its side
        // panel about the strip, and this control holds the menu.
        private void ShowStrip()
        {
            if (Menu.Rows is not Panel rows)
                return;
            bool strip = _frame?.SidePanelState == SidePanelState.Narrow;
            for (int i = 0; i < rows.Children.Count; i++)
            {
                if (rows.Children[i] is SideNavGroup { Tag: SidebarSectionViewModel section } group)
                    group.IsVisible = !strip || (section.Items.Count != 0 && section.IsExpanded);
            }
        }

        // A heading per section that folds, then a row per item. Built again whenever a section's items change: the
        // menu reads its rows when it is given new ones.
        private void ShowRows()
        {
            StackPanel rows = new StackPanel { Spacing = 2 };
            SidebarSectionViewModel[] sections = Sections();
            for (int s = 0; s < sections.Length; s++)
            {
                SidebarSectionViewModel section = sections[s];
                SideNavGroup group = new SideNavGroup { Text = section.Title, Picture = section.Icon, CanFold = true };
                group[!!SideNavGroup.IsExpandedProperty] = new Binding(nameof(SidebarSectionViewModel.IsExpanded)) { Source = section, Mode = BindingMode.TwoWay };

                group.Tag = section;
                group.PropertyChanged += (_, e) =>
                {
                    if (e.Property == SideNavGroup.IsExpandedProperty)
                        ShowStrip();
                };
                rows.Children.Add(group);

                ContextMenu menu = (ContextMenu)Resources[section == ViewModel.FavoritesSection ? "FavoriteItemContextMenu" : "SidebarItemContextMenu"]!;
                for (int i = 0; i < section.Items.Count; i++)
                    rows.Children.Add(Row(section.Items[i], menu));
            }

            Menu.Rows = rows;
            ShowStrip();
        }

        private SideNavItem Row(SidebarItemViewModel place, ContextMenu menu)
        {
            SideNavItem row = new SideNavItem
            {
                DataContext = place,
                Tag = place,
                Kind = place.Kind,
                Icon = place.Icon,
                Indent = 1,
                ContextMenu = menu,
            };
            row[!SideNavItem.TextProperty] = new Binding(nameof(SidebarItemViewModel.Name));
            row[!SideNavItem.NoteProperty] = new Binding(nameof(SidebarItemViewModel.FilesystemType));
            row.Click += OnItemButtonClicked;
            row.AddHandler(PointerPressedEvent, OnItemPointerPressed, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            return row;
        }

        private void OnItemPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            // Set selected item when right-clicking (before context menu opens)
            if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            {
                if (sender is Button button && button.Tag is SidebarItemViewModel item)
                {
                    SelectedItem = item;
                    ViewModel.SelectedItem = item;
                }
            }
        }

        private void OnItemButtonClicked(object? sender, RoutedEventArgs e)
        {
            if (sender is Button button)
            {
                // Try to get item directly from Tag first
                if (button.Tag is SidebarItemViewModel item)
                {
                    SelectedItem = item;
                    ViewModel.SelectedItem = item; // Also update ViewModel
                    var args = new SidebarItemSelectedEventArgs(item);
                    ItemSelected?.Invoke(this, args);
                    return;
                }

                // Fallback to path lookup
                if (button.Tag is string path)
                {
                    var foundItem = FindItemByPath(path);
                    if (foundItem != null)
                    {
                        SelectedItem = foundItem;
                        ViewModel.SelectedItem = foundItem; // Also update ViewModel
                        var args = new SidebarItemSelectedEventArgs(foundItem);
                        ItemSelected?.Invoke(this, args);
                    }
                }
            }
        }

        private void OnItemClicked(object? sender, PointerPressedEventArgs e)
        {
            if (sender is Border border && border.Tag is string path)
            {
                e.Handled = true; // Prevent event bubbling

                // Find the item that matches this path
                var item = FindItemByPath(path);
                if (item != null)
                {
                    SelectedItem = item;
                    // Raise the event
                    var args = new SidebarItemSelectedEventArgs(item);
                    ItemSelected?.Invoke(this, args);
                }
            }
        }

        private void OnItemTapped(object? sender, Avalonia.Input.TappedEventArgs e)
        {
            if (sender is Border border && border.Tag is string path)
            {
                e.Handled = true;

                // Find the item that matches this path
                var item = FindItemByPath(path);
                if (item != null)
                {
                    SelectedItem = item;
                    // Raise the event
                    var args = new SidebarItemSelectedEventArgs(item);
                    ItemSelected?.Invoke(this, args);
                }
            }
        }

        private void OnItemHover(object? sender, PointerEventArgs e)
        {
            if (sender is Border border)
            {
                border.Classes.Add("hover");
            }
        }

        private void OnItemUnhover(object? sender, PointerEventArgs e)
        {
            if (sender is Border border)
            {
                border.Classes.Remove("hover");
            }
        }

        private SidebarItemViewModel? FindItemByPath(string path)
        {
            foreach (var section in new[] { ViewModel.ThisPcSection, ViewModel.UserFoldersSection, ViewModel.FavoritesSection, ViewModel.RecentsSection, ViewModel.MountsSection })
            {
                foreach (var item in section.Items)
                {
                    if (item.Path == path)
                        return item;
                }
            }
            return null;
        }

        // Context Menu Handlers
        private void OnOpenInLeftPanel(object? sender, RoutedEventArgs e)
        {
            if (SelectedItem != null)
            {
                ItemSelected?.Invoke(this, new SidebarItemSelectedEventArgs(SelectedItem, true));
            }
        }

        private void OnOpenInRightPanel(object? sender, RoutedEventArgs e)
        {
            if (SelectedItem != null)
            {
                ItemSelected?.Invoke(this, new SidebarItemSelectedEventArgs(SelectedItem, false));
            }
        }

        private void OnMount(object? sender, RoutedEventArgs e)
        {
            if (SelectedItem != null)
            {
                MountRequested?.Invoke(this, new SidebarItemSelectedEventArgs(SelectedItem));
            }
        }

        private void OnUnmount(object? sender, RoutedEventArgs e)
        {
            // Use ViewModel.SelectedItem which is updated when items are clicked
            if (ViewModel.SelectedItem != null && ViewModel.SelectedItem.ItemType == SidebarItemType.Mount)
            {
                // Raise unmount event
                var args = new SidebarItemSelectedEventArgs(ViewModel.SelectedItem);
                UnmountRequested?.Invoke(this, args);
            }
        }

        private void OnProperties(object? sender, RoutedEventArgs e)
        {
            var item = SelectedItem ?? ViewModel.SelectedItem;
            if (item != null)
            {
                PropertiesRequested?.Invoke(this, new SidebarItemSelectedEventArgs(item));
            }
        }

        private void OnPinToFavorites(object? sender, RoutedEventArgs e)
        {
            var item = SelectedItem ?? ViewModel.SelectedItem;
            if (item != null)
                TogglePin(item);
        }

        // Pins a place to the favorites, or takes it off when it is pinned.
        internal void TogglePin(SidebarItemViewModel item)
        {
            // Toggle: if this exact target is already a favorite, un-pin it; otherwise add it.
            if (ViewModel.IsFavorite(item.Path))
            {
                ViewModel.RemoveFavorite(item.Path);
                item.IsPinned = false;
                return;
            }

            // Preserve what the favorite points at (Mount vs Recent/folder) so the click handler
            // knows whether to re-mount by URN or simply navigate to the path.
            ViewModel.AddFavorite(item.Name, item.Path, item.FilesystemType, item.ItemType);
            item.IsPinned = true;
        }

        // Remove-from-Favorites: only meaningful for items already in the Favorites section.
        private void OnRemoveFromFavorites(object? sender, RoutedEventArgs e)
        {
            var item = SelectedItem ?? ViewModel.SelectedItem;
            if (item != null)
            {
                ViewModel.RemoveFavorite(item.Path);
            }
        }
    }

    /// <summary>
    /// Event data for the <see cref="NavigationSidebar"/> events: the item the user acted on and,
    /// for "Open in Left/Right Panel", which panel was chosen.
    /// </summary>
    public class SidebarItemSelectedEventArgs : RoutedEventArgs
    {
        /// <summary>
        /// Gets the sidebar item the event is about.
        /// </summary>
        public SidebarItemViewModel Item { get; }

        /// <summary>
        /// Which panel to target. Only meaningful when <see cref="PanelExplicit"/> is true.
        /// </summary>
        public bool OpenInLeftPanel { get; }

        /// <summary>True when the target panel was chosen explicitly (context menu), false for a
        /// normal click (which should use the active panel).</summary>
        public bool PanelExplicit { get; }

        // Normal click: no explicit panel choice -> caller uses the active panel.
        /// <summary>
        /// Creates event data for a normal click, with no explicit panel choice.
        /// <see cref="PanelExplicit"/> is false and <see cref="OpenInLeftPanel"/> is true.
        /// </summary>
        /// <param name="item">
        /// The sidebar item the event is about.
        /// </param>
        public SidebarItemSelectedEventArgs(SidebarItemViewModel item)
        {
            Item = item;
            OpenInLeftPanel = true;
            PanelExplicit = false;
        }

        // Explicit "Open in Left/Right Panel".
        /// <summary>
        /// Creates event data for an explicit panel choice. <see cref="PanelExplicit"/> is true.
        /// </summary>
        /// <param name="item">
        /// The sidebar item the event is about.
        /// </param>
        /// <param name="openInLeftPanel">
        /// True to open the item in the left panel, false for the right panel.
        /// </param>
        public SidebarItemSelectedEventArgs(SidebarItemViewModel item, bool openInLeftPanel)
        {
            Item = item;
            OpenInLeftPanel = openInLeftPanel;
            PanelExplicit = true;
        }
    }
}
