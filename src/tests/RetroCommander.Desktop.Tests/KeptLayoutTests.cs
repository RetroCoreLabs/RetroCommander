//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroCommander.Desktop.Controls;
using RetroCommander.Desktop.ViewModels;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// A disk image whose layout (which machine wrote it) the user chose once opens with that
    /// choice again from the sidebar, without asking: from the recent list, and from the mounts
    /// list after the pane showed something else. Headless, on the real main window.
    /// </summary>
    [TestFixture]
    public class KeptLayoutTests
    {
        [AvaloniaTest]
        public void AKeptLayout_IsUsed_WhenTheImageIsOpenedAgainFromTheSidebar()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string image = Path.Combine(host.Folder, "kaypro.img");
            BlankImageChoice[] all = BlankImageCatalogue.List();
            BlankImageChoice? kaypro = null;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Layout.Id == "kaypro2")
                    kaypro = all[i];
            }

            Assert.That(kaypro, Is.Not.Null, "RetroIO offers a blank kaypro2 disk");
            BlankImageCatalogue.Create(kaypro!, new Dictionary<string, string>(), image);
            List<LayoutOffer> offers = LayoutChooser.Find(image);
            Assert.That(LayoutChooser.NeedsChoice(offers), Is.True, "this disk needs a choice, else the test proves nothing");

            // The last offer is kept as the user's choice, so it is not simply the first one.
            LayoutOffer chosen = offers[offers.Count - 1];
            LayoutMemory memory = new LayoutMemory(Path.Combine(host.Folder, "layouts.json"));
            memory.Set(image, new RememberedLayout { FileSystemType = chosen.FileSystemType, LayoutId = chosen.Candidate.Id });
            host.Window.Layouts = memory;
            host.Window.Show();
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status.StartsWith("Ready - Left:")), Is.True, host.Status);

            SidebarItemViewModel recent = new SidebarItemViewModel { Name = "kaypro.img", Path = image, ItemType = SidebarItemType.Recent };
            host.Window.OnSidebarItemSelected(null, new SidebarItemSelectedEventArgs(recent, openInLeftPanel: true));
            host.WaitForStatus("✓ Mounted kaypro.img on left panel");
            string firstType = host.Window.LeftPanelFsType.Text ?? string.Empty;

            // Made a favorite while it is mounted; the pane then shows something else, which
            // closes the image, and the favorite opens it again.
            SidebarItemViewModel? mount = null;
            System.Collections.ObjectModel.ObservableCollection<SidebarItemViewModel> mounts = host.Window.NavigationSidebar.ViewModel.MountsSection.Items;
            for (int i = 0; i < mounts.Count; i++)
            {
                if (mounts[i].Name.StartsWith("kaypro.img", System.StringComparison.Ordinal))
                    mount = mounts[i];
            }

            Assert.That(mount, Is.Not.Null, "the image is in the mounts list while it is open");
            SidebarItemViewModel favorite = new SidebarItemViewModel
            {
                Name = mount!.Name,
                Path = mount.Path,
                ItemType = SidebarItemType.Favorite,
                OriginType = SidebarItemType.Mount,
            };

            host.Window.OnSidebarItemSelected(null, new SidebarItemSelectedEventArgs(
                new SidebarItemViewModel { Name = "folder", Path = host.Folder, ItemType = SidebarItemType.Recent }, openInLeftPanel: true));
            Assert.That(MainWindowTestHost.PollUntil(() => host.Window.LeftPanelFsType.Text != firstType), Is.True);

            // Without the kept choice this disk would need the choice window, which a headless
            // test never answers, and the status would not come.
            host.Window.OnSidebarItemSelected(null, new SidebarItemSelectedEventArgs(favorite, openInLeftPanel: true));
            host.WaitForStatus("✓ Mounted kaypro.img on left panel");
            Assert.That(host.Window.LeftPanelFsType.Text, Is.EqualTo(firstType));
            Assert.That(memory.Get(image)!.LayoutId, Is.EqualTo(chosen.Candidate.Id), "the kept choice is unchanged");
        }
    }
}
