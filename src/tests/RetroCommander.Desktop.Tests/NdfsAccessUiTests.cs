//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- Headless-driven tests for the NDFS access and friend controls:
// the friend add / change / delete and default-file-access boxes in NdfsUserInfoWindow, and the
// File Access section of PropertiesDialog. They mirror the SINTRAN commands @CREATE-FRIEND,
// @SET-FRIEND-ACCESS, @DELETE-FRIEND, @SET-DEFAULT-FILE-ACCESS and @SET-FILE-ACCESS. Each test
// builds its own small image (users ALICE and BOB, one file ALICE/DATA:SYMB), drives the REAL
// window by clicking its buttons, and checks the result again after closing and mounting the
// image a second time, so a change that only lived in memory fails.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core.FileSources;
using RetroIO.Storage.Ndfs.Creation;
using RetroIO.Storage.Ndfs.Drivers;
using RetroIO.Storage.Ndfs.Elements;
using RetroIO.Storage.Ndfs.FileSystems;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class NdfsAccessUiTests
    {
        private const string Owner = "ALICE";
        private const string Friend = "BOB";
        private const string DataFile = "ALICE/DATA:SYMB";

        private string _testDir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _testDir = Path.Combine(Path.GetTempPath(), "rc-ndfs-access-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_testDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_testDir))
                Directory.Delete(_testDir, true);
        }

        private static void Pump() => Dispatcher.UIThread.RunJobs();

        private static void Click(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        }

        /// <summary>
        /// Builds the test image and closes it again.
        /// </summary>
        private string MakeImage(string name)
        {
            string imagePath = Path.Combine(_testDir, name + ".img");
            NdfsImageCreator.CreateImageFromTemplate(
                imagePath,
                NdfsImageTemplate.Floppy360KB,
                directoryName: "ACCESS",
                bootLoaderType: NdfsBootLoaderType.Floppy);

            using (NdfsDriver driver = Open(imagePath, readOnly: false, out INdfsFileSystem fs))
            {
                driver.CreateDirectory("/" + Owner);
                driver.CreateDirectory("/" + Friend);
                fs.WriteFile(DataFile, Encoding.ASCII.GetBytes("HELLO\r\n"));
            }
            return imagePath;
        }

        private static NdfsDriver Open(string imagePath, bool readOnly, out INdfsFileSystem fs)
        {
            FileStream stream = new FileStream(imagePath, FileMode.Open, readOnly ? FileAccess.Read : FileAccess.ReadWrite);
            NdfsDriver driver = new NdfsDriver();
            driver.Mount(stream, readOnly: readOnly);
            INdfsFileSystem? mounted = driver.GetFileSystem();
            Assert.That(mounted, Is.Not.Null, "driver must expose the NDFS filesystem");
            fs = mounted!;
            return driver;
        }

        private static int IndexOf(INdfsFileSystem fs, string userName)
        {
            IReadOnlyList<UserEntry> users = fs.GetUsers();
            for (int i = 0; i < users.Count; i++)
            {
                if (users[i].UserName == userName)
                    return users[i].UserIndex;
            }
            Assert.Fail("no user " + userName);
            return -1;
        }

        private static int FriendRowCount(NdfsUserInfoWindow window)
        {
            int count = 0;
            if (window.FriendsList.ItemsSource is System.Collections.IEnumerable rows)
            {
                foreach (object _ in rows)
                    count++;
            }
            return count;
        }

        // ---------------------------------------------------------------
        // User window: friends
        // ---------------------------------------------------------------

        [AvaloniaTest]
        public void Friends_AddChangeDelete_PersistOnDisk()
        {
            string image = MakeImage("friends");

            using (Open(image, false, out INdfsFileSystem fs))
            {
                var window = new NdfsUserInfoWindow(fs, IndexOf(fs, Owner), isReadOnly: false);
                Pump();
                Assert.That(FriendRowCount(window), Is.EqualTo(0));

                // Add with an empty rights box gives RWA, as @CREATE-FRIEND does.
                window.FriendNameBox.Text = Friend;
                window.FriendRightsBox.Text = string.Empty;
                Click(window.AddFriendButton);
                Assert.That(FriendRowCount(window), Is.EqualTo(1), window.StatusText.Text);
            }

            using (Open(image, false, out INdfsFileSystem fs))
            {
                IReadOnlyList<NdfsFriendInfo> friends = fs.ListFriends(Owner);
                Assert.That(friends.Count, Is.EqualTo(1));
                Assert.That(friends[0].Rights, Is.EqualTo("RWA--"));

                // Selecting the row fills the boxes; change the rights to W (the manual's example).
                var window = new NdfsUserInfoWindow(fs, IndexOf(fs, Owner), isReadOnly: false);
                Pump();
                window.FriendsList.SelectedIndex = 0;
                Pump();
                Assert.That(window.FriendNameBox.Text, Is.EqualTo(Friend));
                Assert.That(window.FriendRightsBox.Text, Is.EqualTo("RWA"));
                window.FriendRightsBox.Text = "W";
                Click(window.SetFriendButton);
                Assert.That(window.StatusText.Text, Does.StartWith("✓"), window.StatusText.Text);
            }

            using (Open(image, false, out INdfsFileSystem fs))
            {
                Assert.That(fs.ListFriends(Owner)[0].Rights, Is.EqualTo("-W---"));

                var window = new NdfsUserInfoWindow(fs, IndexOf(fs, Owner), isReadOnly: false);
                Pump();
                window.FriendNameBox.Text = Friend;
                Click(window.DeleteFriendButton);
                Assert.That(FriendRowCount(window), Is.EqualTo(0), window.StatusText.Text);
            }

            using (Open(image, true, out INdfsFileSystem fs))
            {
                Assert.That(fs.ListFriends(Owner).Count, Is.EqualTo(0));
            }
        }

        [AvaloniaTest]
        public void Friends_BadRights_ShowErrorAndChangeNothing()
        {
            string image = MakeImage("friendbad");

            using (Open(image, false, out INdfsFileSystem fs))
            {
                var window = new NdfsUserInfoWindow(fs, IndexOf(fs, Owner), isReadOnly: false);
                Pump();

                // N must stand alone (@SET-FILE-ACCESS rule 2).
                window.FriendNameBox.Text = Friend;
                window.FriendRightsBox.Text = "NR";
                Click(window.AddFriendButton);
                Assert.That(window.StatusText.Text, Does.StartWith("Not changed"));
                Assert.That(FriendRowCount(window), Is.EqualTo(0));

                // Changing a user who is not a friend is refused.
                window.FriendRightsBox.Text = "R";
                Click(window.SetFriendButton);
                Assert.That(window.StatusText.Text, Does.StartWith("Not changed"));
            }

            using (Open(image, true, out INdfsFileSystem fs))
            {
                Assert.That(fs.ListFriends(Owner).Count, Is.EqualTo(0));
            }
        }

        // ---------------------------------------------------------------
        // User window: default file access
        // ---------------------------------------------------------------

        [AvaloniaTest]
        public void DefaultAccess_ShownInSintranFormAndSetPersists()
        {
            string image = MakeImage("default");

            using (Open(image, false, out INdfsFileSystem fs))
            {
                var window = new NdfsUserInfoWindow(fs, IndexOf(fs, Owner), isReadOnly: false);
                Pump();
                Assert.That(window.DefaultAccessSintranText.Text, Is.EqualTo("R,RWA,RWACD"), "SINTRAN's default 0x04FF");

                // Only PUBLIC changes; the empty fields keep FRIEND and OWN.
                window.DefaultAccessBox.Text = "N,,";
                Click(window.SetDefaultAccessButton);
                Assert.That(window.DefaultAccessSintranText.Text, Is.EqualTo("N,RWA,RWACD"), window.StatusText.Text);
            }

            using (Open(image, true, out INdfsFileSystem fs))
            {
                Assert.That(fs.GetDefaultFileAccess(Owner), Is.EqualTo((ushort)0x00FF));
            }
        }

        [AvaloniaTest]
        public void ReadOnlyMount_DisablesEveryChange()
        {
            string image = MakeImage("readonly");

            using (Open(image, true, out INdfsFileSystem fs))
            {
                var window = new NdfsUserInfoWindow(fs, IndexOf(fs, Owner), isReadOnly: true);
                Pump();
                Assert.That(window.SetDefaultAccessButton.IsEnabled, Is.False);
                Assert.That(window.AddFriendButton.IsEnabled, Is.False);
                Assert.That(window.SetFriendButton.IsEnabled, Is.False);
                Assert.That(window.DeleteFriendButton.IsEnabled, Is.False);
                Assert.That(window.DefaultAccessBox.IsEnabled, Is.False);
            }
        }

        // ---------------------------------------------------------------
        // Properties dialog: one file's access
        // ---------------------------------------------------------------

        private static DriverAdapterFileSystemEntry FindDataFile(NdfsDriver driver)
        {
            var listing = driver.ListDirectory("/" + Owner);
            foreach (var item in listing)
            {
                if (!item.Metadata.IsDirectory && item.Metadata.Name.StartsWith("DATA", StringComparison.Ordinal))
                    return new DriverAdapterFileSystemEntry(driver, item.Metadata);
            }
            Assert.Fail("DATA:SYMB not listed under " + Owner);
            return null!;
        }

        // The Properties window has no ND code of its own any more: the access is one of the rows
        // built from RetroIO's descriptions, typed in SINTRAN's PUBLIC,FRIEND,OWN form. These tests
        // keep what the old ND-only access box proved, through the general editor.

        // The source is not disposed: disposing it disposes the driver, which the using owns.
        private static PropertiesDialog OpenDialog(NdfsDriver driver, bool readOnly)
        {
            DriverFileSource source = new DriverFileSource(driver, "test", "test", readOnly);
            PropertiesDialog dialog = new PropertiesDialog(FindDataFile(driver), source);
            dialog.LoadAsync().GetAwaiter().GetResult();
            Pump();
            return dialog;
        }

        [AvaloniaTest]
        public void FileAccess_SetFromPropertiesDialogPersists()
        {
            string image = MakeImage("fileaccess");

            using (NdfsDriver driver = Open(image, false, out INdfsFileSystem fs))
            {
                PropertiesDialog dialog = OpenDialog(driver, readOnly: false);
                TextBox? access = dialog.EditorFor("ndfs.access_string") as TextBox;
                Assert.That(access, Is.Not.Null, "no editor for the access; " + dialog.StatusText.Text);

                access!.Text = "N,R,RWACD";
                dialog.ApplyAsync().GetAwaiter().GetResult();
                Pump();
                Assert.That(dialog.Changed, Is.True, dialog.StatusText.Text);
                Assert.That((dialog.EditorFor("ndfs.access_string") as TextBox)!.Text, Is.EqualTo("N,R,RWACD"), "read back after the change");
            }

            using (Open(image, true, out INdfsFileSystem fs))
            {
                Assert.That(fs.GetFileAccess(DataFile), Is.EqualTo((ushort)0x003F));
            }
        }

        [AvaloniaTest]
        public void FileAccess_BadInputAndReadOnlyChangeNothing()
        {
            string image = MakeImage("filebad");

            using (NdfsDriver driver = Open(image, false, out INdfsFileSystem fs))
            {
                ushort before = fs.GetFileAccess(DataFile);
                PropertiesDialog dialog = OpenDialog(driver, readOnly: false);
                ((TextBox)dialog.EditorFor("ndfs.access_string")!).Text = "R,R,R,R";
                dialog.ApplyAsync().GetAwaiter().GetResult();
                Pump();
                Assert.That(dialog.StatusText.Text, Does.StartWith("Not changed"));
                Assert.That(dialog.Changed, Is.False);
                Assert.That(fs.GetFileAccess(DataFile), Is.EqualTo(before));
            }

            using (NdfsDriver driver = Open(image, true, out INdfsFileSystem fs))
            {
                PropertiesDialog dialog = OpenDialog(driver, readOnly: true);
                Assert.That(dialog.EditorFor("ndfs.access_string"), Is.Null, "a read-only disk gets no editor");
                Assert.That(dialog.ShownFor("Access"), Is.Not.Null.And.Not.Empty, "the access is still shown");
                Assert.That(dialog.ApplyButton.IsVisible, Is.False);
                Assert.That(dialog.ReadOnlyText.IsVisible, Is.True);
            }
        }

        [AvaloniaTest]
        public void Dates_AreShownAsDates_NotAsPackedNumbers()
        {
            string image = MakeImage("dates");
            using (NdfsDriver driver = Open(image, true, out INdfsFileSystem fs))
            {
                PropertiesDialog dialog = OpenDialog(driver, readOnly: true);
                string? created = dialog.ShownFor("Created");
                Assert.That(created, Is.Not.Null, "no Created row");
                Assert.That(created, Does.Match(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}$|^\(not set\)$"));
            }
        }

        [Test]
        public void PropertiesWindowCode_NamesNoFormatOrKey()
        {
            // The window is built from RetroIO's descriptions only. A format's key prefix or name in
            // its source means someone added a special case again.
            string? dir = FindDesktopSource();
            if (dir == null)
            {
                Assert.Ignore("the RetroCommander.Desktop source folder was not found from the test binary");
                return;
            }

            string source = File.ReadAllText(Path.Combine(dir, "PropertiesDialog.axaml.cs"))
                + File.ReadAllText(Path.Combine(dir, "PropertiesDialog.axaml"));
            string[] banned = { "ndfs", "Ndfs", "NDFS", "cbm.", "cpm.", "fat.", "os9.", "dragon", "SINTRAN" };
            for (int i = 0; i < banned.Length; i++)
            {
                Assert.That(source, Does.Not.Contain(banned[i]), "the Properties window names '" + banned[i] + "'");
            }
        }

        private static string? FindDesktopSource()
        {
            DirectoryInfo? d = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (d != null)
            {
                string candidate = Path.Combine(d.FullName, "RetroCommander.Desktop");
                if (File.Exists(Path.Combine(candidate, "PropertiesDialog.axaml.cs")))
                {
                    return candidate;
                }
                d = d.Parent;
            }
            return null;
        }
    }
}
