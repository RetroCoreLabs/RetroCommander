//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- at a window's minimum size no button is cut off (UI style guide section 8). What
// scrolls is left out: it can be reached by scrolling.

using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class MinimumSizeTests
    {
        [AvaloniaTest]
        public void MainWindow_NoButtonIsCutOff()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            Check(host.Window);
        }

        [AvaloniaTest]
        public void Dialogs_NoButtonIsCutOff()
        {
            Check(new ConvertDiskImageDialog());
            Check(new DirectoryListingWindow());
            Check(new DiskInfoWindow());
            Check(new EditFileDialog());
            Check(new FileViewerDialog());
            Check(new GenericMountDialog());
            Check(new LayoutChoiceDialog());
            Check(new LoginDialog());

            // Its stores are in a temporary folder that is never made, so the user's saved connections are not read.
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroCommander MinimumSizeTests " + System.Guid.NewGuid().ToString("N"));
            Check(new MountDialog(new FileSourceConnections(), new SharedSettingsStore(System.IO.Path.Combine(dir, "s.json")), new SavedConnectionStore(System.IO.Path.Combine(dir, "c.json"))));
            Check(new SharedSettingsDialog((ISharedSettingsKind)new FileSourceConnections().Find("cosmos")!, new SharedSettingsStore(System.IO.Path.Combine(dir, "s.json"))));
            Assert.That(System.IO.Directory.Exists(dir), Is.False);
            Check(new NdfsDiskInfoWindow());
            Check(new NdfsInfoDialog());
            Check(new NdfsUserInfoWindow());
            Check(new NewImageDialog());
            Check(new PropertiesDialog());
            Check(new SupportedFormatsWindow());
        }

        private static void Check(Window window)
        {
            string name = window.GetType().Name;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.That(window.MinWidth, Is.GreaterThan(0), name + " has a minimum width");
            window.Width = window.MinWidth;
            if (window.SizeToContent == SizeToContent.Manual)
            {
                Assert.That(window.MinHeight, Is.GreaterThan(0), name + " has a minimum height");
                window.Height = window.MinHeight;
            }

            Dispatcher.UIThread.RunJobs();
            int checkedButtons = 0;
            List<string> cut = new List<string>();
            using (IEnumerator<Visual> e = window.GetVisualDescendants().GetEnumerator())
            {
                while (e.MoveNext())
                {
                    if (e.Current is not Button { IsEffectivelyVisible: true } button || button.FindAncestorOfType<ScrollViewer>() != null)
                        continue;
                    Point? at = button.TranslatePoint(new Point(0, 0), window);
                    Size all = window.ClientSize;
                    checkedButtons++;

                    // The button's own room, and the window's edges.
                    bool narrow = button.Bounds.Width + 0.5 < button.DesiredSize.Width - button.Margin.Left - button.Margin.Right;
                    if (at == null || narrow || at.Value.X < 0 || at.Value.Y < 0 || at.Value.X + button.Bounds.Width > all.Width + 0.5 || at.Value.Y + button.Bounds.Height > all.Height + 0.5)
                        cut.Add(button.Name + "/" + button.Content + " at " + at + " size " + button.Bounds.Size + " in " + all);
                }
            }

            window.Close();
            Assert.That(cut, Is.Empty, name);
            Assert.That(checkedButtons, Is.GreaterThan(0), name + ": the check saw no button");
        }
    }
}
