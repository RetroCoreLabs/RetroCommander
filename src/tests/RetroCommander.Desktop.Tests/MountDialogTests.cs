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

        [AvaloniaTest]
        public void TheEntries_AreRetroIOsKinds_ThenTheDiskImage()
        {
            FileSourceConnections connections = new FileSourceConnections();
            MountDialog dialog = new MountDialog(connections);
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
            MountDialog dialog = new MountDialog();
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

        [AvaloniaTest]
        public async Task ABadSetting_IsRefusedBeforeConnecting_AndNamed()
        {
            MountDialog dialog = new MountDialog();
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
            MountDialog dialog = new MountDialog();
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
            MountDialog dialog = new MountDialog();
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
