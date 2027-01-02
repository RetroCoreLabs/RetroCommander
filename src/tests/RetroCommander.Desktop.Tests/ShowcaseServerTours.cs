//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// The server tours: the Open window (F9) filled in for a file server, the server's folders walked
// in the left pane, and one file copied from the server to an empty folder on this computer in the
// right pane. The folder lives in the tour's own temporary folder, which the tear-down deletes, so
// the file received is never left for the next run. Nothing is written to any server.
//
// Needs, besides the showcase tours' two variables:
//  - FTP, FTPS, SFTP: the Linux test machine ubuntudev (user demo), with demo's password in the
//    environment variable RETROCOMMANDER_TOUR_PASSWORD. The password is never written anywhere.
//  - TNFS: the public server tnfs.fujinet.online, reached over the internet.
//  - COSMOS: RetroCore's D100 (SINTRAN, system 100) with HDLC line 2 listening on TCP 10362; we
//    are system 19999, logged in as SYSTEM.
// The window is given its own empty saved-connection and shared-settings files in the tour's
// folder, so the user's own are never read or changed.

using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop.Tests
{
    public partial class ShowcaseTours
    {
        private const string TourPasswordVariable = "RETROCOMMANDER_TOUR_PASSWORD";

        [AvaloniaTest]
        [Category("RealNetwork")]
        public void Ftp() => ServerTour("ftp", "ftp", Login("ftp"), "/etc", "os-release");

        [AvaloniaTest]
        [Category("RealNetwork")]
        public void Ftps()
        {
            // The test machine's certificate is its own, not signed by a known authority: the
            // window's "Accept any certificate" setting is ticked, which the picture shows.
            Dictionary<string, string> settings = Login("ftps");
            settings["allow_invalid_certificate"] = "true";
            ServerTour("ftps", "ftps", settings, "/etc", "os-release");
        }

        [AvaloniaTest]
        [Category("RealNetwork")]
        public void Sftp()
        {
            // The server's host key, as it gave it when first asked (ubuntudev is on the local
            // network): put in the window's "Host key" field, so the user's own list of known hosts
            // is not read or changed.
            Dictionary<string, string> settings = Login("sftp");
            settings["host_key"] = "SHA256:Q1otyP3iy0gZ0cp0Lz6nv0gwbsRD9eBCbraJpPETrWQ";
            ServerTour("sftp", "sftp", settings, "/etc", "os-release");
        }

        [AvaloniaTest]
        [Category("RealNetwork")]
        public void Cosmos()
        {
            // How this PC reaches D100 is shared by every COSMOS connection (the "COSMOS link..."
            // button); it is put in the tour's own shared-settings file.
            _shared = new Dictionary<string, string>
            {
                ["system"] = "19999",
                ["link"] = "hdlc",
                ["hdlc_port"] = "10362",
            };
            // The machines the link reaches are the folders at the top; D100 is opened as one.
            ServerTour("cosmos", "cosmos", new Dictionary<string, string>(), "/D100", "RONNY:TXT");
        }

        [AvaloniaTest]
        [Category("RealNetwork")]
        public void Tnfs()
        {
            // The FujiNet project's public TNFS server, over UDP, as in the README picture.
            // TCP works too.
            ServerTour("tnfs", "tnfs", new Dictionary<string, string>
            {
                ["host"] = "tnfs.fujinet.online",
                ["transport"] = "udp",
            }, "/CBM", "sidtester.prg");
        }

        [AvaloniaTest]
        [Category("RealNetwork")]
        public void FrontPageServer()
        {
            // The same server in the smaller window of the front page pictures (ShowcaseFrontPage.cs).
            _small = true;
            ServerTour("front-server", "tnfs", new Dictionary<string, string>
            {
                ["host"] = "tnfs.fujinet.online",
                ["transport"] = "udp",
            }, "/CBM", "sidtester.prg");
        }

        // The smaller window, without the side panel.
        private bool _small;

        private Dictionary<string, string>? _shared;

        private static Dictionary<string, string> Login(string kind)
        {
            string? password = Environment.GetEnvironmentVariable(TourPasswordVariable);
            if (string.IsNullOrEmpty(password))
                Assert.Ignore(TourPasswordVariable + " must hold the test machine's password for the " + kind + " tour");
            return new Dictionary<string, string>
            {
                ["host"] = "ubuntudev",
                ["user"] = "demo",
                ["password"] = password!,
            };
        }

        private void ServerTour(string tour, string kind, Dictionary<string, string> settings, string? folder, string file)
        {
            _tour = tour;
            _frame = 0;
            Directory.CreateDirectory(Path.Combine(_out, tour));
            string received = Path.Combine(_root, "Received files");
            Directory.CreateDirectory(received);

            MainWindow w = new MainWindow(Path.Combine(_root, "test.log"));
            w.SavedConnections = new SavedConnectionStore(Path.Combine(_root, "connections.json"));
            w.SharedSettings = new SharedSettingsStore(Path.Combine(_root, "shared-settings.json"));
            if (_shared != null)
                w.SharedSettings.Set(kind, _shared);
            _windows.Add(w);
            w.Width = _small ? 1120 : 1280;
            w.Height = _small ? 630 : 760;
            w.Show();
            if (_small)
                w.Commands["ui.sidepanel.set"].Invoke(new[] { "hidden" });
            w.Commands["ui.pane.goto"].Invoke(new[] { received, "left" });
            w.Commands["ui.pane.goto"].Invoke(new[] { received, "right" });
            Assert.That(MainWindowTestHost.PollUntil(() => w.RightPanelPath.Text == received), Is.True);
            w.Commands["ui.pane.activate"].Invoke(new[] { "left" });
            Frame(w);

            // F9: the Open window, the kind picked and its settings filled in.
            w.Commands["ui.mount.open"].Invoke(Array.Empty<string>());
            Assert.That(MainWindowTestHost.PollUntil(() => AskingWindow(w) is MountDialog), Is.True, "the Open window shows" + OpenWindows(w));
            MountDialog open = (MountDialog)AskingWindow(w)!;
            open.Select(kind);
            Settle();
            foreach (KeyValuePair<string, string> setting in settings)
                Fill(open, kind, setting.Key, setting.Value);
            Settle();
            Save(open);
            w.Commands["ui.dialog.answer"].Invoke(new[] { "Open" });
            Assert.That(MainWindowTestHost.PollUntil(() => (AskingWindow(w) == null && w.LeftPanelFsType.Text != NativeFileSystemPanel.SystemName) || HasError(w)), Is.True,
                kind + " opens: " + w.Frame.StatusText + OpenWindows(w));
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, kind + ": the error strip");
            MainWindowTestHost.PollUntil(() => Rows(w, true) > 0);
            Frame(w);

            if (folder != null)
            {
                string[] parts = folder.Trim('/').Split('/');
                for (int i = 0; i < parts.Length; i++)
                {
                    // A server folder can take a while: D100's root, about 250 files, is listed one
                    // entry at a time over COSMOS and took 60 to 70 s when measured.
                    string path = w.LeftPanelPath.Text ?? string.Empty;
                    Select(w, parts[i]);
                    w.Commands["ui.pane.enter"].Invoke(new[] { "left" });
                    WaitBriefly(() => ((w.LeftPanelPath.Text ?? string.Empty) != path && Rows(w, true) > 0) || HasError(w), 180000);
                    Assert.That((w.LeftPanelPath.Text ?? string.Empty) != path && Rows(w, true) > 0, Is.True,
                        "into " + parts[i] + ": " + w.Frame.StatusText + " " + w.Frame.ErrorMessage);
                    Settle();
                    Frame(w);
                }
                ScrollTo(w, 0.5);
                Frame(w);
            }

            // The file copied to the empty folder on the right (F5).
            int before = Rows(w, false);
            Select(w, file);
            Frame(w);
            w.Commands["ui.file.copy"].Invoke(Array.Empty<string>());
            AnswerCopyWindow(w, () => Rows(w, false) > before);
            Assert.That(MainWindowTestHost.PollUntil(() => Rows(w, false) > before || HasError(w)), Is.True,
                file + " copied: " + w.Frame.StatusText + " " + w.Frame.ErrorMessage);
            Assert.That(w.Frame.ErrorMessage ?? string.Empty, Is.Empty, file + ": the error strip");
            Assert.That(Directory.GetFiles(received).Length, Is.GreaterThan(0), "the file is in " + received);
            Frame(w);
            w.Close();
        }

        // Puts a value in the editor of one of the kind's settings, by RetroIO's id; a setting the
        // kind does not have fails with the ids it does have.
        private static void Fill(MountDialog open, string kind, string id, string value)
        {
            Control? editor = open.EditorFor(id);
            if (editor == null)
            {
                IReadOnlyList<IFileSourceKind> kinds = new FileSourceConnections().Offered;
                string ids = string.Empty;
                for (int i = 0; i < kinds.Count; i++)
                {
                    if (kinds[i].Id != kind)
                        continue;
                    for (int j = 0; j < kinds[i].ConnectionOptions.Count; j++)
                        ids += kinds[i].ConnectionOptions[j].Id + " ";
                }
                Assert.Fail("the " + kind + " kind has no setting '" + id + "'; it has: " + ids);
                return;
            }

            switch (editor)
            {
                case TextBox box:
                    box.Text = value;
                    break;
                case CheckBox check:
                    check.IsChecked = value == "true";
                    break;
                case ComboBox list:
                    for (int i = 0; i < list.Items.Count; i++)
                    {
                        object? item = list.Items[i];
                        string text = item is ComboBoxItem c ? (c.Tag?.ToString() ?? c.Content?.ToString() ?? string.Empty) : item?.ToString() ?? string.Empty;
                        if (string.Equals(text, value, StringComparison.OrdinalIgnoreCase))
                        {
                            list.SelectedIndex = i;
                            return;
                        }
                    }
                    Assert.Fail("the " + kind + " setting '" + id + "' has no choice '" + value + "'");
                    break;
                default:
                    Assert.Fail("the " + kind + " setting '" + id + "' is a " + editor.GetType().Name);
                    break;
            }
        }
    }
}
