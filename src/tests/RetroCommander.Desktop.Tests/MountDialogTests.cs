//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// The mount window is built from RetroIO: its entries are RetroIO's kinds, and the settings it
// shows are each kind's own, with the editor each one's kind calls for. Opening a folder on this
// computer goes through the same path a server does, so it proves the whole way without a network.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class MountDialogTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc-mount-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "a.txt"), "a");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }

        // Kept shared settings go in the test's own folder, never the user's settings.
        private SharedSettingsStore Store() => new SharedSettingsStore(Path.Combine(_dir, "shared-settings.json"));

        // Kept in a folder of the test's own beside the listed one, so a folder test lists only its file.
        private SavedConnectionStore Saved() => new SavedConnectionStore(Path.Combine(_dir + "-saved", "connections.json"));

        [TearDown]
        public void RemoveSavedFolder()
        {
            if (Directory.Exists(_dir + "-saved"))
                Directory.Delete(_dir + "-saved", recursive: true);
        }

        [AvaloniaTest]
        public async Task AConnection_IsSavedOnceOpened_AndFillsTheWindowAgain_WithTheWarningForAKeptPassword()
        {
            MountDialog first = new MountDialog(new FileSourceConnections(), Store(), Saved());
            first.Select("local");
            ((TextBox)first.EditorFor("path")!).Text = _dir;
            first.SetSaveAs("My folder", keepPassword: true);
            Assert.That(first.WarnsAboutKeptPassword, Is.True, "keeping a password says it is not secure");
            first.SetSaveAs("My folder", keepPassword: false);
            Assert.That(first.WarnsAboutKeptPassword, Is.False);

            await first.OpenAsync();
            Assert.That(first.Choice, Is.Not.Null, first.FindControl<TextBlock>("StatusText")!.Text);
            first.Choice!.Panel!.Dispose();
            Assert.That(first.SavedChanged, Is.True);

            // A new window lists it; picking it fills in the kind and the folder.
            MountDialog second = new MountDialog(new FileSourceConnections(), Store(), Saved());
            Assert.That(second.SelectSaved("my folder"), Is.True);
            Assert.That(((TextBox)second.EditorFor("path")!).Text, Is.EqualTo(_dir));
            Assert.That(second.FindControl<TextBox>("SaveNameBox")!.Text, Is.EqualTo("My folder"));
            Assert.That(second.IsComplete, Is.False, "saved without its password, so it is asked");

            await second.OpenAsync();
            Assert.That(second.Choice, Is.Not.Null);
            second.Choice!.Panel!.Dispose();
        }

        [AvaloniaTest]
        public void WithASafeStore_TheWindowSaysWhereThePasswordIsKept_InsteadOfNotSecure()
        {
            SavedConnectionStore withStore = new SavedConnectionStore(Path.Combine(_dir + "-saved", "connections.json"), new NamedStore());
            MountDialog safe = new MountDialog(new FileSourceConnections(), Store(), withStore);
            safe.SetSaveAs("x", keepPassword: true);
            string text = safe.FindControl<TextBlock>("KeepPasswordWarning")!.Text!;
            Assert.That(text, Does.Contain("kept in the Test Store").And.Not.Contain("Not secure"));

            MountDialog file = new MountDialog(new FileSourceConnections(), Store(), Saved());
            file.SetSaveAs("x", keepPassword: true);
            Assert.That(file.FindControl<TextBlock>("KeepPasswordWarning")!.Text, Does.StartWith("Not secure"));
        }

        private sealed class NamedStore : ISecretStore
        {
            public string Name => "Test Store";

            public bool TryWrite(string key, string secret) => false;

            public bool TryRead(string key, out string secret)
            {
                secret = string.Empty;
                return false;
            }

            public bool Delete(string key) => false;
        }

        [AvaloniaTest]
        public void TheRemoveButton_ForgetsTheChosenSavedConnection()
        {
            SavedConnectionStore saved = Saved();
            saved.Save(new FileSourceConnections().Find("local")!, "My folder", new Dictionary<string, string> { ["path"] = _dir }, keepSecrets: false);

            MountDialog dialog = new MountDialog(new FileSourceConnections(), Store(), Saved());
            Button remove = dialog.FindControl<Button>("RemoveSavedButton")!;
            Assert.That(remove.IsEnabled, Is.False, "nothing chosen yet");
            Assert.That(dialog.SelectSaved("My folder"), Is.True);
            Assert.That(remove.IsEnabled, Is.True);

            remove.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            Assert.That(dialog.FindControl<TextBlock>("StatusText")!.Text, Is.EqualTo("Forgot the saved connection My folder."));
            Assert.That(dialog.SavedChanged, Is.True);
            Assert.That(Saved().All(), Is.Empty, "gone from the file too");
            Assert.That(dialog.SelectSaved("My folder"), Is.False);
        }

        [AvaloniaTest]
        public void TheEntries_AreRetroIOsKinds_ThenTheDiskImage()
        {
            FileSourceConnections connections = new FileSourceConnections();
            MountDialog dialog = new MountDialog(connections, Store(), Saved());
            ComboBox combo = dialog.FindControl<ComboBox>("KindCombo")!;

            Assert.That(combo.Items.Count, Is.EqualTo(connections.Offered.Count + 1));
            for (int i = 0; i < connections.Offered.Count; i++)
            {
                Assert.That((combo.Items[i] as ComboBoxItem)!.Content, Is.EqualTo(connections.Offered[i].Name));
            }

            Assert.That((combo.Items[combo.Items.Count - 1] as ComboBoxItem)!.Content, Is.EqualTo(MountDialog.DiskImageName));
        }

        [AvaloniaTest]
        public void EachSetting_GetsTheEditorItsKindCallsFor()
        {
            MountDialog dialog = new MountDialog(new FileSourceConnections(), Store(), Saved());
            IFileSourceKind sftp = new FileSourceConnections().Find("sftp")!;
            dialog.Select("sftp");

            for (int i = 0; i < sftp.ConnectionOptions.Count; i++)
            {
                RetroIO.Storage.Core.OptionDescription d = sftp.ConnectionOptions[i];
                Control? editor = dialog.EditorFor(d.Id);
                Assert.That(editor, Is.Not.Null, d.Id + " has no editor");
                switch (d.Kind)
                {
                    case RetroIO.Storage.Core.OptionKind.Flag:
                        Assert.That(editor, Is.InstanceOf<CheckBox>(), d.Id);
                        break;
                    case RetroIO.Storage.Core.OptionKind.Choice:
                        Assert.That(editor, Is.InstanceOf<ComboBox>(), d.Id);
                        Assert.That(((ComboBox)editor!).Items.Count, Is.EqualTo(d.Choices.Count), d.Id);
                        break;
                    default:
                        Assert.That(editor, Is.InstanceOf<TextBox>(), d.Id);
                        Assert.That(((TextBox)editor!).PasswordChar, Is.EqualTo(d.Secret ? '•' : '\0'), d.Id + " masked only when secret");
                        break;
                }
            }
        }

        // A choice that opens a setting of its own (RetroIO's ShownWhenId): the setting is on the
        // screen only while that choice is picked, and a hidden one never reaches the kind. A
        // refused login says so and keeps the window open.
        [AvaloniaTest]
        public async Task ASettingUnderAChoice_ShowsOnlyForIt_AndARefusedLoginIsSaid()
        {
            StandInKind kind = new StandInKind();
            FileSourceKindRegistry registry = new FileSourceKindRegistry();
            registry.Add(kind);
            MountDialog dialog = new MountDialog(new FileSourceConnections(registry), Store(), Saved());
            dialog.Select(kind.Id);

            ComboBox mode = (ComboBox)dialog.EditorFor("mode")!;
            mode.SelectedIndex = 0; // "plain"
            Assert.That(dialog.IsShown("port"), Is.False);
            mode.SelectedIndex = 1; // "network"
            Assert.That(dialog.IsShown("port"), Is.True);
            ((TextBox)dialog.EditorFor("port")!).Text = "4242";

            await dialog.OpenAsync();
            Assert.That(kind.Given!["port"], Is.EqualTo("4242"));
            Assert.That(dialog.Choice, Is.Null);
            Assert.That(dialog.FindControl<TextBlock>("StatusText")!.Text, Does.StartWith("The login was refused"));

            mode.SelectedIndex = 0;
            await dialog.OpenAsync();
            Assert.That(kind.Given!.ContainsKey("port"), Is.False, "a hidden setting is not given");
        }

        // A kind whose settings are shared by all its connections: the Open window shows a button
        // named as the kind names them; until they are good, opening says why; the settings window
        // is built from the kind, refuses what the kind refuses, keeps the rest, and the kept
        // values reach the kind before it opens.
        [AvaloniaTest]
        public async Task SharedSettings_AreAskedFor_Kept_AndGivenBeforeOpening()
        {
            StandInSharedKind kind = new StandInSharedKind();
            FileSourceKindRegistry registry = new FileSourceKindRegistry();
            registry.Add(kind);
            SharedSettingsStore store = Store();
            MountDialog dialog = new MountDialog(new FileSourceConnections(registry), store, Saved());
            dialog.Select(kind.Id);

            Button button = dialog.FindControl<Button>("SharedButton")!;
            Assert.That(button.IsVisible, Is.True);
            Assert.That(button.Content, Is.EqualTo("Stand-in link..."));

            await dialog.OpenAsync();
            Assert.That(dialog.FindControl<TextBlock>("StatusText")!.Text, Does.StartWith("Stand-in link: give a port"));
            Assert.That(kind.Applied, Is.Null, "nothing opened with settings that are not good");

            SharedSettingsDialog settings = new SharedSettingsDialog(kind, store);
            ComboBox link = (ComboBox)settings.EditorFor("link")!;
            link.SelectedIndex = 0; // "none"
            Assert.That(settings.IsShown("link_port"), Is.False);
            link.SelectedIndex = 1; // "tcp"
            Assert.That(settings.IsShown("link_port"), Is.True);
            ((TextBox)settings.EditorFor("link_port")!).Text = string.Empty;
            Assert.That(settings.Save(), Is.False, "the kind's refusal keeps nothing");
            ((TextBox)settings.EditorFor("link_port")!).Text = "10364";
            Assert.That(settings.Save(), Is.True);

            await dialog.OpenAsync();
            Assert.That(kind.Applied!["link_port"], Is.EqualTo("10364"));
            Assert.That(new SharedSettingsDialog(kind, store).IsShown("link_port"), Is.True, "the kept choice comes back");
        }

        // RetroIO's own COSMOS link settings offer HDLC on a serial port; the window shows the port
        // and the speed (115200 unless changed) only while that is picked, from RetroIO's metadata.
        [AvaloniaTest]
        public void CosmosLinkSettings_OfferHdlcOnASerialPort_WithPortAndSpeed()
        {
            ISharedSettingsKind kind = (ISharedSettingsKind)new FileSourceConnections().Find("cosmos")!;
            SharedSettingsDialog settings = new SharedSettingsDialog(kind, Store());

            Pick((ComboBox)settings.EditorFor("link")!, "hdlc");
            Pick((ComboBox)settings.EditorFor("hdlc_mode")!, "serial");
            Assert.That(settings.IsShown("serial_port"), Is.True);
            Assert.That(settings.IsShown("serial_speed"), Is.True);
            ComboBox speed = (ComboBox)settings.EditorFor("serial_speed")!;
            Assert.That((speed.SelectedItem as ComboBoxItem)?.Tag, Is.EqualTo("115200"));
            Assert.That(speed.Items.Count, Is.EqualTo(8), "9600 to 921600");

            ComboBox mode = (ComboBox)settings.EditorFor("hdlc_mode")!;
            mode.SelectedIndex = (mode.SelectedItem as ComboBoxItem)?.Tag as string == (mode.Items[0] as ComboBoxItem)?.Tag as string ? 1 : 0;
            Assert.That((mode.SelectedItem as ComboBoxItem)?.Tag, Is.Not.EqualTo("serial"));
            Assert.That(settings.IsShown("serial_port"), Is.False, "only shown for the serial port");
        }

        // RetroIO's COSMOS link settings offer Ethernet straight on a network adapter; the window
        // shows the adapter (a list of Npcap's adapters, or a text box when Npcap lists none) and
        // the machine's system number, from RetroIO's metadata.
        [AvaloniaTest]
        public void CosmosLinkSettings_OfferEthernetOnANetworkAdapter()
        {
            ISharedSettingsKind kind = (ISharedSettingsKind)new FileSourceConnections().Find("cosmos")!;
            SharedSettingsDialog settings = new SharedSettingsDialog(kind, Store());

            Pick((ComboBox)settings.EditorFor("link")!, "ethernet");
            Pick((ComboBox)settings.EditorFor("ethernet_mode")!, "adapter");
            Assert.That(settings.IsShown("ethernet_adapter"), Is.True);
            Assert.That(settings.IsShown("peer_system"), Is.True);
            Assert.That(settings.IsShown("serial_port"), Is.False);
        }

        private static void Pick(ComboBox list, string value)
        {
            for (int i = 0; i < list.Items.Count; i++)
            {
                if ((list.Items[i] as ComboBoxItem)?.Tag as string == value)
                {
                    list.SelectedIndex = i;
                    return;
                }
            }

            Assert.Fail("'" + value + "' is not offered");
        }

        private sealed class StandInSharedKind : ISharedSettingsKind
        {
            private static readonly RetroIO.Storage.Core.OptionDescription[] s_shared =
            {
                new RetroIO.Storage.Core.OptionDescription
                {
                    Id = "link", Label = "Link", Kind = RetroIO.Storage.Core.OptionKind.Choice,
                    Choices = new[] { "none", "tcp" }, Default = "tcp",
                },
                new RetroIO.Storage.Core.OptionDescription
                {
                    Id = "link_port", Label = "Port", Kind = RetroIO.Storage.Core.OptionKind.Text,
                    ShownWhenId = "link", ShownWhenValues = new[] { "tcp" },
                },
            };

            public IReadOnlyDictionary<string, string>? Applied { get; private set; }

            public string Id => "standin-shared";

            public string Name => "Stand-in shared";

            public string Description => "A kind for this test.";

            public FileSourceGroup Group => FileSourceGroup.Server;

            public bool OfferInFileManager => true;

            public IReadOnlyList<RetroIO.Storage.Core.OptionDescription> ConnectionOptions => Array.Empty<RetroIO.Storage.Core.OptionDescription>();

            public string SharedSettingsName => "Stand-in link";

            public string SharedSettingsDescription => "How the stand-in is reached.";

            public IReadOnlyList<RetroIO.Storage.Core.OptionDescription> SharedSettingsOptions => s_shared;

            public string? CheckSharedSettings(IReadOnlyDictionary<string, string> values)
            {
                bool tcp = !values.TryGetValue("link", out string? l) || l == "tcp";
                return tcp && (!values.TryGetValue("link_port", out string? p) || p.Length == 0) ? "give a port" : null;
            }

            public void ApplySharedSettings(IReadOnlyDictionary<string, string> values)
            {
                Applied = new Dictionary<string, string>(values);
            }

            public Task<IFileSource> OpenAsync(IReadOnlyDictionary<string, string> options, System.Threading.CancellationToken cancellationToken = default)
            {
                throw new FileSourceException(FileSourceError.LoginRefused, "/", "No such user.");
            }
        }

        private sealed class StandInKind : IFileSourceKind
        {
            private static readonly RetroIO.Storage.Core.OptionDescription[] s_options =
            {
                new RetroIO.Storage.Core.OptionDescription
                {
                    Id = "mode", Label = "Mode", Kind = RetroIO.Storage.Core.OptionKind.Choice,
                    Choices = new[] { "plain", "network" }, Default = "plain",
                },
                new RetroIO.Storage.Core.OptionDescription
                {
                    Id = "port", Label = "Port", Kind = RetroIO.Storage.Core.OptionKind.Number,
                    Default = "1", ShownWhenId = "mode", ShownWhenValues = new[] { "network" },
                },
            };

            public Dictionary<string, string>? Given { get; private set; }

            public string Id => "standin";

            public string Name => "Stand-in";

            public string Description => "A kind for this test.";

            public FileSourceGroup Group => FileSourceGroup.Server;

            public bool OfferInFileManager => true;

            public IReadOnlyList<RetroIO.Storage.Core.OptionDescription> ConnectionOptions => s_options;

            public Task<IFileSource> OpenAsync(IReadOnlyDictionary<string, string> options, System.Threading.CancellationToken cancellationToken = default)
            {
                Given = new Dictionary<string, string>(options);
                throw new FileSourceException(FileSourceError.LoginRefused, "/", "No such user.");
            }
        }

        [AvaloniaTest]
        public async Task ABadSetting_IsRefusedBeforeConnecting_AndNamed()
        {
            MountDialog dialog = new MountDialog(new FileSourceConnections(), Store(), Saved());
            dialog.Select("tnfs");
            ((TextBox)dialog.EditorFor("host")!).Text = "127.0.0.1";
            ((TextBox)dialog.EditorFor("port")!).Text = "99999";

            await dialog.OpenAsync();

            Assert.That(dialog.Choice, Is.Null);
            Assert.That(dialog.FindControl<TextBlock>("StatusText")!.Text, Does.StartWith("Port"));
        }

        [AvaloniaTest]
        public async Task AFolder_OpensIntoAPanel_ThroughRetroIO()
        {
            MountDialog dialog = new MountDialog(new FileSourceConnections(), Store(), Saved());
            dialog.Select("local");
            ((TextBox)dialog.EditorFor("path")!).Text = _dir;

            await dialog.OpenAsync();

            Assert.That(dialog.Choice, Is.Not.Null, dialog.FindControl<TextBlock>("StatusText")!.Text);
            using RetroCommander.Core.Providers.FileSourcePanel panel = dialog.Choice!.Panel!;
            Assert.That(panel.Entries, Has.Count.EqualTo(1));
            Assert.That(panel.Entries[0].Name, Is.EqualTo("a.txt"));
            Assert.That(panel.IsRemote, Is.False);
        }

        [AvaloniaTest]
        public async Task ADiskImage_IsHandedBack_OnlyWhenTheFileExists()
        {
            MountDialog dialog = new MountDialog(new FileSourceConnections(), Store(), Saved());
            dialog.Select(null);

            dialog.ImagePathBox!.Text = Path.Combine(_dir, "missing.img");
            await dialog.OpenAsync();
            Assert.That(dialog.Choice, Is.Null);

            string image = Path.Combine(_dir, "a.txt");
            dialog.ImagePathBox!.Text = image;
            await dialog.OpenAsync();
            Assert.That(dialog.Choice!.ImagePath, Is.EqualTo(image));
            Assert.That(dialog.Choice.Panel, Is.Null);
        }

        [Test]
        public void MountWindowCode_NamesNoKindOrFormat()
        {
            // The window is built from RetroIO's kinds only. A kind's or format's name in its source
            // means someone added a fixed list again.
            string dir = FindDesktopSource();
            string source = File.ReadAllText(Path.Combine(dir, "MountDialog.axaml.cs"))
                + File.ReadAllText(Path.Combine(dir, "MountDialog.axaml"));
            string[] banned = { "ftp", "FTP", "tnfs", "TNFS", "econet", "Econet", "azure", "Azure", "ndfs", "NDFS", "d64", "D64", "zip://", "bsd://" };
            for (int i = 0; i < banned.Length; i++)
            {
                Assert.That(source, Does.Not.Contain(banned[i]), "the mount window names '" + banned[i] + "'");
            }
        }

        private static string FindDesktopSource()
        {
            DirectoryInfo? d = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (d != null)
            {
                string candidate = Path.Combine(d.FullName, "RetroCommander.Desktop");
                if (File.Exists(Path.Combine(candidate, "MountDialog.axaml.cs")))
                {
                    return candidate;
                }

                d = d.Parent;
            }

            Assert.Fail("the RetroCommander.Desktop source folder was not found above the test binary");
            return string.Empty;
        }
    }
}
