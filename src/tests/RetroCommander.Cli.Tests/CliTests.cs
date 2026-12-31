//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroCommander.Core.Tests;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Cli.Tests
{
    /// <summary>
    /// retrocommander-cli run in-process: every expectation is taken from the drivers' own metadata.
    /// </summary>
    [TestFixture]
    public sealed class CliTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc-cli-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_dir, true);
        }

        private static async Task<(int Code, string Out, string Err)> Run(params string[] args)
        {
            StringWriter o = new StringWriter();
            StringWriter e = new StringWriter();
            int code = await new CliApp(o, e).RunAsync(args);
            return (code, o.ToString(), e.ToString());
        }

        [Test]
        public async Task Help_ListsEveryCommand()
        {
            (int code, string output, _) = await Run("--help");
            Assert.That(code, Is.EqualTo(0));
            string[] commands =
            {
                "formats", "new", "ls", "info", "copy-out", "copy-in", "conversions", "copy", "move",
                "mkdir", "rm", "rename", "layouts", "props", "setprop", "view", "convert", "assoc", "script"
            };
            for (int i = 0; i < commands.Length; i++)
            {
                Assert.That(output, Does.Contain("  " + commands[i] + " "), commands[i]);
            }
        }

        // Commodore names may hold a slash, as PLUS/4 on the floppy of the game Bridgehead does. It is no folder.
        [Test]
        public async Task ANameWithASlash_IsFound_OnADiskWithoutFolders()
        {
            byte[] content = { 1, 2, 3, 4, 5 };
            string disk = Path.Combine(_dir, "slash.d64");
            CbmImageFactory.CreateBlankFile(CbmDiskType.D64, disk, "TEST", "01");
            using (FileStream stream = new FileStream(disk, FileMode.Open, FileAccess.ReadWrite))
            using (CommodoreDiskDriver driver = new CommodoreDiskDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.WriteFile("PLUS-4", content);
                driver.WriteFile("4", new byte[] { 9 });
                IRawDirectoryNames names = driver;
                RawDirectoryEntry entry = names.ReadRawDirectory()[0];
                entry.Name[4] = (byte)'/';
                names.WriteRawName(entry.Index, entry.Name);
            }

            string folder = Directory.CreateDirectory(Path.Combine(_dir, "out")).FullName;
            (int code, _, string error) = await Run("copy-out", disk + ":PLUS/4", folder);
            Assert.That(code, Is.EqualTo(0), error);
            string[] copied = Directory.GetFiles(folder, "PLUS*4");
            Assert.That(copied, Has.Length.EqualTo(1));
            Assert.That(File.ReadAllBytes(copied[0]), Is.EqualTo(content));

            // A move to where the file already is would delete the only copy.
            (code, _, error) = await Run("move", disk + ":PLUS/4", disk + ":/");
            Assert.That(code, Is.Not.EqualTo(0));
            Assert.That(error, Does.Contain("is already in /"));

            (code, _, error) = await Run("copy-out", disk + ":NONE/4", folder);
            Assert.That(code, Is.Not.EqualTo(0), "the file 4 is no answer to NONE/4");
            Assert.That(error, Does.Contain("/NONE"));

            Assert.That((await Run("rename", disk + ":PLUS/4", "PLUS4")).Code, Is.EqualTo(0));
            Assert.That((await Run("ls", disk)).Out, Does.Contain("PLUS4").And.Not.Contain("PLUS/4"));
        }

        // A backslash is an ordinary letter in an Amiga name. Two real archives hold a file named #?+-\ .
        [Test]
        public async Task AnAmigaNameWithABackslash_IsOneName()
        {
            byte[] content = { 1, 2, 3, 4, 5 };
            string disk = Path.Combine(_dir, "backslash.adf");
            Assert.That((await Run("new", disk, "--disk", "amiga-880k")).Code, Is.EqualTo(0));
            string file = Path.Combine(_dir, "GAME");
            File.WriteAllBytes(file, content);
            Assert.That((await Run("copy-in", file, disk)).Code, Is.EqualTo(0));

            (int code, _, string error) = await Run("rename", disk + ":GAME", "GAME\\");
            Assert.That(code, Is.EqualTo(0), error);
            Assert.That((await Run("ls", disk)).Out, Does.Contain("GAME\\"));

            // A move to where the file already is would delete the only copy.
            (code, _, error) = await Run("move", disk + ":GAME\\", disk + ":/");
            Assert.That(code, Is.Not.EqualTo(0));
            Assert.That(error, Does.Contain("is already in /"));

            string folder = Directory.CreateDirectory(Path.Combine(_dir, "out")).FullName;
            (code, _, error) = await Run("copy-out", disk + ":GAME\\", folder);
            Assert.That(code, Is.EqualTo(0), error);
            Assert.That(File.ReadAllBytes(Path.Combine(folder, "GAME_")), Is.EqualTo(content));

            // A folder with such a name is made, entered and filled.
            (code, _, error) = await Run("mkdir", disk + ":A\\B");
            Assert.That(code, Is.EqualTo(0), error);
            (code, _, error) = await Run("copy-in", file, disk + ":/A\\B");
            Assert.That(code, Is.EqualTo(0), error);
            Assert.That((await Run("ls", disk + ":/A\\B")).Out, Does.Contain("GAME"));

            Assert.That((await Run("rm", disk + ":GAME\\")).Code, Is.EqualTo(0));
            Assert.That((await Run("ls", disk)).Out, Does.Not.Contain("GAME"));
        }

        [Test]
        public async Task Rm_OfSeveralFiles_LooksForEachInItsOwnFolder()
        {
            string disk = Path.Combine(_dir, "folders.st");
            string a = Path.Combine(_dir, "A.TXT");
            string b = Path.Combine(_dir, "B.TXT");
            File.WriteAllText(a, "a");
            File.WriteAllText(b, "b");
            Assert.That((await Run("new", disk, "--disk", "atari-720k")).Code, Is.EqualTo(0));
            Assert.That((await Run("mkdir", disk + ":/SUB")).Code, Is.EqualTo(0));
            Assert.That((await Run("copy-in", a, b, disk + ":/SUB")).Code, Is.EqualTo(0));
            Assert.That((await Run("copy-in", b, disk)).Code, Is.EqualTo(0));

            (int code, _, string error) = await Run("rm", disk + ":/SUB/A.TXT", disk + ":/B.TXT");
            Assert.That(code, Is.EqualTo(0), error);
            Assert.That((await Run("ls", disk + ":/SUB")).Out, Does.Contain("B.TXT"), "the one in SUB stays");
            Assert.That((await Run("ls", disk)).Out, Does.Not.Contain("B.TXT"), "the one at the top is gone");
        }

        // Picking the first of two files with one name would give, or delete, the wrong one without a word.
        [Test]
        public async Task TwoFilesWithOneName_AreNotGuessed_AndEachIsReachedByItsPath()
        {
            string disk = Path.Combine(_dir, "same.d64");
            SameNameDisk.Create(disk);
            string folder = Directory.CreateDirectory(Path.Combine(_dir, "out")).FullName;

            (int code, _, string error) = await Run("copy-out", disk + ":NOTE", folder);
            Assert.That(code, Is.Not.EqualTo(0));
            Assert.That(error, Does.Contain("/NOTE{1}").And.Contain("/NOTE{2}"));
            Assert.That(Directory.GetFiles(folder), Is.Empty);

            (code, _, error) = await Run("copy-out", disk + ":NOTE{2}", folder);
            Assert.That(code, Is.EqualTo(0), error);
            Assert.That(File.ReadAllText(Path.Combine(folder, "NOTE")), Is.EqualTo("second"));

            (code, _, error) = await Run("rm", disk + ":/NOTE{2}");
            Assert.That(code, Is.EqualTo(0), error);
            Assert.That(SameNameDisk.Read(disk), Is.EqualTo(new[] { "first" }));
        }

        // One directory sector of a 1581 disk holds 8 names. The ninth file needs a second sector, which
        // a blank disk made by an older RetroIO did not have room for ("Directory full").
        [Test]
        public async Task ABlankD81_TakesMoreFilesThanOneDirectorySectorHolds()
        {
            string disk = Path.Combine(_dir, "many.d81");
            Assert.That((await Run("new", disk, "--disk", "cbm-d81")).Code, Is.EqualTo(0));
            string[] copy = new string[22];
            copy[0] = "copy-in";
            for (int i = 0; i < 20; i++)
            {
                copy[i + 1] = Path.Combine(_dir, "FILE" + i);
                File.WriteAllBytes(copy[i + 1], new byte[] { (byte)i });
            }

            copy[21] = disk;
            (int code, _, string err) = await Run(copy);
            Assert.That(code, Is.EqualTo(0), err);

            (_, string listed, _) = await Run("ls", disk);
            string[] names = listed.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.That(names.Length, Is.EqualTo(20));
        }

        // A GEOS file leaves a Commodore disk as one .CVT file (RetroIO) and says so in its name; from
        // disk to disk it stays a GEOS file under its own name. An ordinary file's name is not touched.
        [Test]
        public async Task AGeosFile_IsCopiedOutAsCvt_AndStaysGeosFromDiskToDisk()
        {
            string from = Path.Combine(_dir, "geos.d64");
            string to = Path.Combine(_dir, "to.d81");
            string plain = Path.Combine(_dir, "PLAIN");
            File.WriteAllBytes(plain, new byte[] { 1, 2, 3 });
            Assert.That((await Run("new", from, "--disk", "cbm-d64")).Code, Is.EqualTo(0));
            Assert.That((await Run("new", to, "--disk", "cbm-d81")).Code, Is.EqualTo(0));
            Assert.That((await Run("copy-in", plain, from)).Code, Is.EqualTo(0));
            byte[] convert = GeosConvertFile();
            using (FileStream stream = new FileStream(from, FileMode.Open, FileAccess.ReadWrite))
            using (RetroIO.Storage.Formats.Drivers.CommodoreDiskDriver driver = new RetroIO.Storage.Formats.Drivers.CommodoreDiskDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.WriteFile("/Letter", convert);
            }

            (int code, _, string err) = await Run("copy", from + ":Letter", to);
            Assert.That(code, Is.EqualTo(0), err);
            (_, string props, _) = await Run("props", to + ":Letter");
            Assert.That(props, Does.Match(@"cbm\.geos\s+yes"), "still a GEOS file on the other disk");

            string outFolder = Path.Combine(_dir, "out");
            Directory.CreateDirectory(outFolder);
            (code, _, err) = await Run("copy-out", to + ":Letter", outFolder);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That((await Run("copy-out", from + ":PLAIN", outFolder)).Code, Is.EqualTo(0));
            Assert.That(File.Exists(Path.Combine(outFolder, "PLAIN")), Is.True);

            // The bytes come back, but for the four that say where on the disk the file lay.
            byte[] copied = File.ReadAllBytes(Path.Combine(outFolder, "Letter.CVT"));
            int[] place = { 1, 2, 19, 20 };
            for (int i = 0; i < place.Length; i++)
            {
                copied[place[i]] = convert[place[i]];
            }
            Assert.That(copied, Is.EqualTo(convert));
        }

        // On the way in .CVT comes off, or a GEOS name of 16 letters could not go back. A damaged .CVT
        // file is stored as it is, so it keeps its name.
        [Test]
        public async Task ACvtFile_LosesTheEndingOnADisk_ADamagedOneKeepsIt()
        {
            string disk = Path.Combine(_dir, "in.d64");
            string sound = Path.Combine(_dir, "SIXTEEN LETTERS1.cvt");
            string damaged = Path.Combine(_dir, "BROKEN.CVT");
            byte[] convert = GeosConvertFile();
            File.WriteAllBytes(sound, convert);
            convert[256] = 0; // no longer how an info block starts
            File.WriteAllBytes(damaged, convert);
            Assert.That((await Run("new", disk, "--disk", "cbm-d64")).Code, Is.EqualTo(0));

            (int code, _, string err) = await Run("copy-in", sound, disk);
            Assert.That(code, Is.EqualTo(0), err);
            (code, _, err) = await Run("copy-in", damaged, disk);
            Assert.That(code, Is.EqualTo(0), err);
            (_, string props, _) = await Run("props", disk + ":SIXTEEN LETTERS1");
            Assert.That(props, Does.Match(@"cbm\.geos\s+yes"));
            (_, props, _) = await Run("props", disk + ":BROKEN.CVT");
            Assert.That(props, Does.Match(@"cbm\.geos\s+no"));

            // A GEOS file that is called .CVT on its own disk keeps that name on another one.
            string other = Path.Combine(_dir, "other.d81");
            Assert.That((await Run("new", other, "--disk", "cbm-d81")).Code, Is.EqualTo(0));
            Assert.That((await Run("rename", disk + ":SIXTEEN LETTERS1", "OWN.CVT")).Code, Is.EqualTo(0));
            Assert.That((await Run("copy", disk + ":OWN.CVT", other)).Code, Is.EqualTo(0));
            (code, props, _) = await Run("props", other + ":OWN.CVT");
            Assert.That(code, Is.EqualTo(0));
            Assert.That(props, Does.Match(@"cbm\.geos\s+yes"));
        }

        // A relative file (REL) is no use without its record length. It goes along from disk to disk,
        // and in the side file through a folder on this computer.
        [Test]
        public async Task ARelFile_KeepsItsRecordLength()
        {
            string from = Path.Combine(_dir, "rel.d64");
            string to = Path.Combine(_dir, "rel.d81");
            string back = Path.Combine(_dir, "back.d64");
            string folder = Path.Combine(_dir, "rel");
            Directory.CreateDirectory(folder);
            Assert.That((await Run("new", from, "--disk", "cbm-d64")).Code, Is.EqualTo(0));
            Assert.That((await Run("new", to, "--disk", "cbm-d81")).Code, Is.EqualTo(0));
            Assert.That((await Run("new", back, "--disk", "cbm-d64")).Code, Is.EqualTo(0));
            using (FileStream stream = new FileStream(from, FileMode.Open, FileAccess.ReadWrite))
            using (RetroIO.Storage.Formats.Drivers.CommodoreDiskDriver driver = new RetroIO.Storage.Formats.Drivers.CommodoreDiskDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.WriteFileWithProperties("/RECORDS", new byte[400], new Dictionary<string, object>
                {
                    [RetroIO.Storage.Formats.Drivers.CommodoreDiskDriver.FileTypeKey] = "REL",
                    [RetroIO.Storage.Formats.Drivers.CommodoreDiskDriver.RecordLengthKey] = 40
                });
            }

            (int code, _, string err) = await Run("copy", from + ":RECORDS", to);
            Assert.That(code, Is.EqualTo(0), err);
            (code, _, err) = await Run("copy-out", to + ":RECORDS", folder);
            Assert.That(code, Is.EqualTo(0), err);
            (code, _, err) = await Run("copy-in", Path.Combine(folder, "RECORDS"), back);
            Assert.That(code, Is.EqualTo(0), err);
            (_, string props, _) = await Run("props", back + ":RECORDS");
            Assert.That(props, Does.Match(@"cbm\.file_type\s+REL"));
            Assert.That(props, Does.Match(@"cbm\.record_length\s+40"));
        }

        // A # in a file name is not the start of a partition (RetroIO's PathCleaner.SplitPartition).
        [Test]
        public async Task ADiskWithAHashInItsName_CanBeUsed()
        {
            string disk = Path.Combine(_dir, "Game #1.d64");
            string plain = Path.Combine(_dir, "HELLO");
            File.WriteAllBytes(plain, new byte[] { 1, 2, 3 });
            Assert.That((await Run("new", disk, "--disk", "cbm-d64")).Code, Is.EqualTo(0));
            (int code, _, string err) = await Run("copy-in", plain, disk);
            Assert.That(code, Is.EqualTo(0), err);
            (_, string listing, _) = await Run("ls", disk);
            Assert.That(listing, Does.Contain("HELLO"));
        }

        // A small sequential GEOS file in the form of the GEOS program CONVERT: its directory entry and
        // the mark, its info block, then its data; 254 bytes to a block.
        private static byte[] GeosConvertFile()
        {
            byte[] file = new byte[(2 * 254) + 600];
            file[0] = 0x83; // closed USR
            for (int i = 3; i < 19; i++)
            {
                file[i] = 0xA0;
            }
            System.Text.Encoding.ASCII.GetBytes("Letter").CopyTo(file, 3);
            file[22] = 7;   // GEOS type
            file[28] = 4;   // blocks: the info block and three of data
            System.Text.Encoding.ASCII.GetBytes("PRG formatted GEOS file V1.0").CopyTo(file, 30);
            file[254] = 3;  // how an info block starts
            file[255] = 21;
            file[256] = 0xBF;
            for (int i = 508; i < file.Length; i++)
            {
                file[i] = (byte)(i * 7);
            }
            return file;
        }

        // info shows the free space RetroIO counts for the disk: a blank 1581 disk has 3160 blocks of
        // 256 bytes for files (1581 User's Guide), a blank 1541 disk 664.
        [TestCase("cbm-d81", "b.d81", 3160)]
        [TestCase("cbm-d64", "b.d64", 664)]
        public async Task Info_ShowsTheFreeSpace(string id, string name, int blocks)
        {
            string disk = Path.Combine(_dir, name);
            Assert.That((await Run("new", disk, "--disk", id)).Code, Is.EqualTo(0));

            (int code, string shown, string err) = await Run("info", disk);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(shown, Does.Match("Free space +" + (blocks * 256).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " bytes"));
            Assert.That(shown, Does.Contain(blocks.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " blocks of 256 bytes"));
        }

        // props shows RetroIO's labels with * on what can change; setprop changes it in place and
        // prints what the disk now holds; a refused value names the property and changes nothing.
        [Test]
        public async Task SetProp_ChangesAPropertyInPlace_AndRefusesABadValue()
        {
            string host = Path.Combine(_dir, "HELLO");
            File.WriteAllBytes(host, new byte[] { 1, 2, 3 });
            string disk = Path.Combine(_dir, "p.d64");
            Assert.That((await Run("new", disk, "--disk", "cbm-d64")).Code, Is.EqualTo(0));
            Assert.That((await Run("copy-in", host, disk)).Code, Is.EqualTo(0));

            (int code, string shown, string err) = await Run("props", disk + ":HELLO");
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(shown, Does.Match(@"\* .*cbm\.locked\s+no"));

            (code, string changed, err) = await Run("setprop", disk + ":HELLO", "cbm.locked=true");
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(changed, Does.Contain("(cbm.locked) = yes"));

            (_, shown, _) = await Run("props", disk + ":HELLO");
            Assert.That(shown, Does.Match(@"cbm\.locked\s+yes"), "the change did not stay on the disk");

            (code, _, err) = await Run("setprop", disk + ":HELLO", "cbm.file_type=NOT-A-TYPE");
            Assert.That(code, Is.Not.EqualTo(0));
            Assert.That(err, Does.Contain("cbm.file_type"));

            (code, _, err) = await Run("setprop", disk + ":HELLO", "nonsense");
            Assert.That(code, Is.EqualTo(2), err);
        }

        // An address names one of RetroIO's kinds; the CLI opens it through RetroIO, the same way
        // the window does. A folder on this computer proves the way without a network; the TNFS
        // server test in Core proves it against a real server.
        [Test]
        public async Task AnAddress_OpensThroughRetroIO_AndABadSettingIsNamed()
        {
            string folder = Path.Combine(_dir, "share");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "THERE.TXT"), "x");
            string address = "local:///" + folder.Replace('\\', '/');

            (int code, string listed, string err) = await Run("ls", address);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(listed, Does.Contain("THERE.TXT"));

            string host = Path.Combine(_dir, "NEW.TXT");
            File.WriteAllText(host, "new");
            (code, _, err) = await Run("copy-in", host, address);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(File.ReadAllText(Path.Combine(folder, "NEW.TXT")), Is.EqualTo("new"));

            (code, _, err) = await Run("ls", "tnfs://127.0.0.1:99999/");
            Assert.That(code, Is.Not.EqualTo(0));
            Assert.That(err, Does.Contain("Port"));
        }

        // layouts lists RetroIO's candidates for a disk several machines share; --as opens it as one
        // of them; an id that does not fit is refused by name.
        [Test]
        public async Task Layouts_ListsTheMachines_AndAsOpensWithOne()
        {
            string disk = Path.Combine(_dir, "shared.img");
            Assert.That((await Run("new", disk, "--disk", "kaypro2")).Code, Is.EqualTo(0));

            (int code, string listed, string err) = await Run("layouts", disk);
            Assert.That(code, Is.EqualTo(0), err);
            System.Collections.Generic.List<LayoutOffer> offers = LayoutChooser.Find(disk);
            for (int i = 0; i < offers.Count; i++)
            {
                Assert.That(listed, Does.Contain(offers[i].Candidate.Id), offers[i].Candidate.Id);
            }

            Assert.That(listed, Does.Contain("--as"));

            string other = offers[offers.Count - 1].Candidate.Id;
            (code, _, err) = await Run("ls", disk, "--as", other);
            Assert.That(code, Is.EqualTo(0), err);

            (code, _, err) = await Run("ls", disk, "--as", "no-such-layout");
            Assert.That(code, Is.Not.EqualTo(0));
            Assert.That(err, Does.Contain("no-such-layout"));

            // The typed-in form is listed with RetroIO's setting ids, and a Kaypro II layout typed
            // in opens the disk; a value RetroIO refuses is its message.
            System.Collections.Generic.List<CustomLayoutForm> forms = LayoutChooser.CustomForms();
            for (int f = 0; f < forms.Count; f++)
            {
                for (int i = 0; i < forms[f].Provider.CustomLayoutOptions.Count; i++)
                {
                    Assert.That(listed, Does.Contain(forms[f].Provider.CustomLayoutOptions[i].Id));
                }
            }

            string[] kaypro =
            {
                "sector_size=512", "sectors_per_track=10", "tracks=40", "reserved_tracks=1",
                "block_size=1024", "directory_entries=64", "skew=1",
            };
            System.Collections.Generic.List<string> args = new() { "ls", disk };
            for (int i = 0; i < kaypro.Length; i++)
            {
                args.Add("--layout");
                args.Add(kaypro[i]);
            }

            if (forms.Count > 1)
            {
                args.Add("--as");
                args.Add(forms[0].FileSystemType);
            }

            (code, _, err) = await Run(args.ToArray());
            Assert.That(code, Is.EqualTo(0), err);

            args.Add("--layout");
            args.Add("directory_entries=3");
            (code, _, err) = await Run(args.ToArray());
            Assert.That(code, Is.Not.EqualTo(0));
            Assert.That(err, Does.Contain("with that layout"));
        }

        [Test]
        public async Task UnknownCommand_ExitCode2()
        {
            (int code, _, string err) = await Run("nosuchcommand");
            Assert.That(code, Is.EqualTo(2));
            Assert.That(err, Does.Contain("nosuchcommand"));
        }

        [Test]
        public async Task Formats_ListsEveryFormatTheDriversPublish()
        {
            (int code, string output, _) = await Run("formats");
            Assert.That(code, Is.EqualTo(0));
            SupportedFormat[] formats = SupportedFormats.List();
            for (int i = 0; i < formats.Length; i++)
            {
                Assert.That(output, Does.Contain(formats[i].Description));
            }
        }

        [Test]
        public async Task NewList_ListsEveryLayoutAndOption()
        {
            (int code, string output, _) = await Run("new", "--list");
            Assert.That(code, Is.EqualTo(0));
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                Assert.That(output, Does.Contain(all[i].Layout.Id));
                for (int k = 0; k < all[i].Layout.Options.Count; k++)
                {
                    Assert.That(output, Does.Contain("--set " + all[i].Layout.Options[k].Id + "="));
                }
            }
        }

        // Every blank disk the drivers describe: made by the CLI, a file copied in, listed, copied
        // out byte for byte. Opened with --as, since some empty disks are the same bytes on
        // several machines.
        [Test]
        public async Task EveryWritableLayout_NewCopyInLsCopyOut_RoundTrips()
        {
            BlankImageChoice[] all = BlankImageCatalogue.List();
            Assert.That(all, Is.Not.Empty);
            byte[] data = new byte[700];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)('A' + (i % 26));
            }
            string host = Path.Combine(_dir, "DATA");
            File.WriteAllBytes(host, data);

            for (int i = 0; i < all.Length; i++)
            {
                string id = all[i].Layout.Id;
                string disk = Path.Combine(_dir, "d" + i + all[i].Layout.Extension);
                (int code, _, string err) = await Run("new", disk, "--disk", id);
                Assert.That(code, Is.EqualTo(0), id + ": " + err);
                Assert.That(new FileInfo(disk).Length, Is.EqualTo(all[i].Layout.SizeBytes), id);

                // The first level of a disk with a partition table holds only its partitions. A new disk has one, and nothing else.
                (_, string top, _) = await Run("ls", disk, "--as", id);
                string target = top.Trim().EndsWith('/') ? disk + ":" + top.Trim().TrimEnd('/') : disk;
                (code, string copied, err) = await Run("copy-in", host, target, "--as", id);
                Assert.That(code, Is.EqualTo(0), id + " copy-in: " + err);

                // Where the file landed and what it is called there is the driver's business
                // (NDFS puts it under the SYSTEM user and writes DATA as DATA:), so the path is
                // taken from what copy-in reports: "copied HOST -> /PATH (N bytes)".
                int from = copied.IndexOf(" -> ", StringComparison.Ordinal) + 4;
                string onDisk = copied.Substring(from, copied.IndexOf(" (", from, StringComparison.Ordinal) - from);
                int slash = onDisk.LastIndexOf('/');
                string folder = slash > 0 ? onDisk.Substring(0, slash) : "/";

                (code, string listing, err) = await Run("ls", disk + ":" + folder, "--as", id);
                Assert.That(code, Is.EqualTo(0), id + " ls: " + err);
                Assert.That(listing, Does.Contain(onDisk.Substring(slash + 1)), id);

                string back = Path.Combine(_dir, "back" + i);
                Directory.CreateDirectory(back);
                (code, _, err) = await Run("copy-out", disk + ":" + onDisk, back, "--as", id);
                Assert.That(code, Is.EqualTo(0), id + " copy-out: " + err);
                // The file, plus a .xat only if the driver declares properties.
                string[] outFiles = Directory.GetFiles(back);
                string? dataFile = null;
                for (int f = 0; f < outFiles.Length; f++)
                {
                    if (!outFiles[f].EndsWith(".xat", StringComparison.OrdinalIgnoreCase))
                    {
                        Assert.That(dataFile, Is.Null, id + ": more than one file copied out");
                        dataFile = outFiles[f];
                    }
                }
                Assert.That(dataFile, Is.Not.Null, id);
                byte[] got = File.ReadAllBytes(dataFile!);
                Assert.That(got.Length, Is.GreaterThanOrEqualTo(data.Length), id);
                Assert.That(got.AsSpan(0, data.Length).SequenceEqual(data), Is.True, id);

                // All blank disks together are several GB, too much to keep at once.
                File.Delete(disk);
            }
        }

        [Test]
        public async Task Partition_AddSetFormatRemove_AndNothingIsLostWithoutYes()
        {
            string disk = Path.Combine(_dir, "work.hdf");
            string host = Path.Combine(_dir, "DATA");
            File.WriteAllText(host, "hello");
            await Run("new", disk, "--disk", "amiga-hd-rdb-20m");
            await Run("copy-in", host, disk + ":DH0");

            byte[] before = File.ReadAllBytes(disk);
            (int code, _, string err) = await Run("partition", "set", disk, "DH0", "--size", "8");
            Assert.That(code, Is.EqualTo(1));
            Assert.That(err, Does.Contain("DH0").And.Contain("--yes"));
            Assert.That(File.ReadAllBytes(disk), Is.EqualTo(before), "nothing is written");

            (code, _, err) = await Run("partition", "set", disk, "DH0", "--size", "8", "--yes");
            Assert.That(code, Is.EqualTo(0), err);
            (code, string text, err) = await Run("partition", "add", disk, "--size", "5", "--set", "deviceName=WORK", "--set", "diskName=Things");
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(text, Does.Contain("added WORK"));
            (code, _, err) = await Run("copy-in", host, disk + ":WORK");
            Assert.That(code, Is.EqualTo(0), err);

            // Another name keeps the files.
            (code, _, err) = await Run("partition", "set", disk, "WORK", "--set", "deviceName=DH1");
            Assert.That(code, Is.EqualTo(0), err);
            (_, text, _) = await Run("ls", disk + ":DH1");
            Assert.That(text, Does.Contain("DATA"));

            (code, text, err) = await Run("partition", "list", disk);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(text, Does.Contain("DH0").And.Contain("DH1").And.Contain("(free)"));

            (code, _, err) = await Run("partition", "format", disk, "DH1", "--yes");
            Assert.That(code, Is.EqualTo(0), err);
            (_, text, _) = await Run("ls", disk + ":DH1");
            Assert.That(text, Does.Not.Contain("DATA"));

            (code, _, err) = await Run("partition", "remove", disk, "DH1", "--yes");
            Assert.That(code, Is.EqualTo(0), err);
            (_, text, _) = await Run("ls", disk);
            Assert.That(text.Trim(), Is.EqualTo("DH0/"));
        }

        // The partitions of an Atari have letters by their place on the disk, and no name that can be set.
        [Test]
        public async Task Partition_OnAnAtariDisk_GoesByLetter()
        {
            string disk = Path.Combine(_dir, "atari.img");
            string host = Path.Combine(_dir, "DATA");
            File.WriteAllText(host, "hello");
            await Run("new", disk, "--disk", "atari-hd-20m");
            (int code, _, string err) = await Run("partition", "set", disk, "C", "--size", "6", "--yes");
            Assert.That(code, Is.EqualTo(0), err);
            (code, string text, err) = await Run("partition", "add", disk, "--size", "6");
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(text, Does.Contain("added D"));
            (_, text, _) = await Run("partition", "add", disk);
            Assert.That(text, Does.Contain("added E"));
            (code, _, err) = await Run("copy-in", host, disk + ":E");
            Assert.That(code, Is.EqualTo(0), err);

            (code, text, err) = await Run("partition", "list", disk);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(text, Does.Contain("C  kind=GEM").And.Contain("E  kind=GEM"));

            (code, text, err) = await Run("partition", "remove", disk, "D", "--yes");
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(text, Does.Contain("removed D").And.Contain("E gets another name"));
            (_, text, _) = await Run("ls", disk + ":D");
            Assert.That(text, Does.Contain("DATA"));
        }

        [Test]
        public async Task Partition_OnADiskWithoutATable_SaysSo()
        {
            string disk = Path.Combine(_dir, "floppy.adf");
            await Run("new", disk, "--disk", "amiga-880k");
            (int code, _, string err) = await Run("partition", "list", disk);
            Assert.That(code, Is.EqualTo(1));
            Assert.That(err, Does.Contain("no partition table"));
            (code, _, _) = await Run("partition", "add");
            Assert.That(code, Is.EqualTo(2));
        }

        [Test]
        public async Task NewList_NamesTheChoices_ThatHaveANameOfTheirOwn()
        {
            (int code, string list, string err) = await Run("new", "--list");
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(list, Does.Contain("one of: 0 = OFS (every Amiga) | 1 = FFS | "));
        }

        [Test]
        public async Task New_ATypedSize_IsTheSizeOfTheDisk()
        {
            string disk = Path.Combine(_dir, "small.hdf");
            (int code, _, string err) = await Run("new", disk, "--disk", "amiga-hd-custom", "--set", "sizeMegabytes=3");
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(new FileInfo(disk).Length, Is.EqualTo(3 * 1024 * 1024));
        }

        [Test]
        public async Task New_BadOptionValue_GivesTheDriversOwnMessage()
        {
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                for (int k = 0; k < all[i].Layout.Options.Count; k++)
                {
                    RetroIO.Storage.Core.OptionDescription opt = all[i].Layout.Options[k];
                    string bad = new string('X', 300);
                    string? message = opt.Check(bad);
                    if (message == null)
                    {
                        continue;
                    }
                    (int code, _, string err) = await Run("new", Path.Combine(_dir, "bad"), "--disk", all[i].Layout.Id, "--set", opt.Id + "=" + bad);
                    Assert.That(code, Is.EqualTo(2));
                    Assert.That(err, Does.Contain(message));
                    Assert.That(File.Exists(Path.Combine(_dir, "bad" + all[i].Layout.Extension)), Is.False);
                    return;
                }
            }
            Assert.Fail("no driver option refuses a 300-character value; nothing to test");
        }

        [Test]
        public async Task New_Unformatted_IsAllZeros()
        {
            BlankImageChoice first = BlankImageCatalogue.List()[0];
            string disk = Path.Combine(_dir, "z" + first.Layout.Extension);
            (int code, _, _) = await Run("new", disk, "--disk", first.Layout.Id, "--unformatted");
            Assert.That(code, Is.EqualTo(0));
            byte[] bytes = File.ReadAllBytes(disk);
            Assert.That(bytes.Length, Is.EqualTo(first.Layout.SizeBytes));
            Assert.That(Array.IndexOf(bytes, (byte)0) == 0 && Array.FindIndex(bytes, b => b != 0) < 0, Is.True);
        }

        [Test]
        public async Task New_ExistingFile_Refused()
        {
            BlankImageChoice first = BlankImageCatalogue.List()[0];
            string disk = Path.Combine(_dir, "e" + first.Layout.Extension);
            File.WriteAllText(disk, "keep");
            (int code, _, _) = await Run("new", disk, "--disk", first.Layout.Id);
            Assert.That(code, Is.EqualTo(1));
            Assert.That(File.ReadAllText(disk), Is.EqualTo("keep"));
        }

        [Test]
        public async Task CopyIn_WithRo_Refused()
        {
            BlankImageChoice first = BlankImageCatalogue.List()[0];
            string disk = Path.Combine(_dir, "r" + first.Layout.Extension);
            await Run("new", disk, "--disk", first.Layout.Id);
            string host = Path.Combine(_dir, "F");
            File.WriteAllText(host, "x");
            (int code, _, string err) = await Run("copy-in", host, disk, "--ro");
            Assert.That(code, Is.EqualTo(1));
            Assert.That(err, Does.Contain("--ro"));
        }

        [Test]
        public async Task CopyOut_MissingFile_ExitCode1()
        {
            BlankImageChoice first = BlankImageCatalogue.List()[0];
            string disk = Path.Combine(_dir, "m" + first.Layout.Extension);
            await Run("new", disk, "--disk", first.Layout.Id);
            (int code, _, string err) = await Run("copy-out", disk + ":NOPE", _dir, "--as", first.Layout.Id);
            Assert.That(code, Is.EqualTo(1));
            Assert.That(err, Does.Contain("NOPE"));
        }

        // Every conversion every disk format offers: plain text copied in and out through it comes
        // back as it went in. The text has no line ends, so no line-end option matters.
        //
        // A conversion belongs to the format's provider, not to a disk size, so each provider is
        // tried once, on its smallest blank disk. The first version made every layout, the ND hard
        // disks of 300 to 600 MB included; those tested nothing more, and one of them
        // failed with OutOfMemoryException while the machine had 6 GB of commit space left.
        [Test]
        public async Task EveryOfferedConversion_CopyInThenOut_GivesTheTextBack()
        {
            string host = Path.Combine(_dir, "NOTE.TXT");
            File.WriteAllText(host, "HELLO World 123");
            BlankImageChoice[] all = BlankImageCatalogue.List();
            int tried = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Provider is not RetroIO.Storage.Core.ITransferConversionProvider provider)
                {
                    continue;
                }
                bool smallest = true;
                for (int j = 0; j < all.Length; j++)
                {
                    if (ReferenceEquals(all[j].Provider, all[i].Provider)
                        && (all[j].Layout.SizeBytes < all[i].Layout.SizeBytes
                            || (all[j].Layout.SizeBytes == all[i].Layout.SizeBytes && j < i)))
                    {
                        smallest = false;
                        break;
                    }
                }
                if (!smallest)
                {
                    continue;
                }
                string id = all[i].Layout.Id;
                for (int c = 0; c < provider.Conversions.Count; c++)
                {
                    RetroIO.Storage.Core.TransferConversion conv = provider.Conversions[c];
                    if (conv.Directions != RetroIO.Storage.Core.TransferDirections.Both)
                    {
                        continue;
                    }
                    string disk = Path.Combine(_dir, "c" + i + "-" + c + all[i].Layout.Extension);
                    await Run("new", disk, "--disk", id);
                    (int code, string copied, string err) = await Run("copy-in", host, disk, "--as", id, "--convert", conv.Id);
                    Assert.That(code, Is.EqualTo(0), id + " " + conv.Id + " in: " + err);
                    int from = copied.IndexOf(" -> ", StringComparison.Ordinal) + 4;
                    string onDisk = copied.Substring(from, copied.IndexOf(" (", from, StringComparison.Ordinal) - from);

                    string back = Path.Combine(_dir, "cb" + i + "-" + c);
                    Directory.CreateDirectory(back);
                    (code, _, err) = await Run("copy-out", disk + ":" + onDisk, back, "--as", id, "--convert", conv.Id);
                    Assert.That(code, Is.EqualTo(0), id + " " + conv.Id + " out: " + err);
                    string[] files = Directory.GetFiles(back, "*", SearchOption.TopDirectoryOnly);
                    string text = string.Empty;
                    for (int f = 0; f < files.Length; f++)
                    {
                        if (!files[f].EndsWith(".xat", StringComparison.OrdinalIgnoreCase))
                        {
                            text = File.ReadAllText(files[f]);
                        }
                    }
                    Assert.That(text, Is.EqualTo("HELLO World 123"), id + " " + conv.Id);
                    tried++;
                }
            }
            Assert.That(tried, Is.GreaterThan(0), "no blank disk offers a conversion; nothing was tested");

            // Every two-way conversion of every provider was tried once: none was skipped by
            // picking only the smallest disk.
            List<object> seen = new List<object>();
            int expected = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Provider is RetroIO.Storage.Core.ITransferConversionProvider p && !seen.Contains(p))
                {
                    seen.Add(p);
                    for (int c = 0; c < p.Conversions.Count; c++)
                    {
                        if (p.Conversions[c].Directions == RetroIO.Storage.Core.TransferDirections.Both)
                        {
                            expected++;
                        }
                    }
                }
            }
            Assert.That(tried, Is.EqualTo(expected), "every conversion of every format");
        }

        [Test]
        public async Task Convert_NotOfferedByTheDisk_ExitCode2()
        {
            BlankImageChoice first = BlankImageCatalogue.List()[0];
            string disk = Path.Combine(_dir, "nc" + first.Layout.Extension);
            await Run("new", disk, "--disk", first.Layout.Id);
            string host = Path.Combine(_dir, "F");
            File.WriteAllText(host, "x");
            (int code, _, string err) = await Run("copy-in", host, disk, "--as", first.Layout.Id, "--convert", "no-such-conversion");
            Assert.That(code, Is.EqualTo(2));
            Assert.That(err, Does.Contain("no-such-conversion"));
        }

        // The CLI must name no format: every machine, layout id, extension, option id and
        // format name comes from the drivers. A quoted one in the source fails this test.
        [Test]
        public void CliCode_NamesNoFormat()
        {
            string dir = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "..", "RetroCommander.Cli"));
            string[] files = Directory.GetFiles(dir, "*.cs");
            Assert.That(files, Is.Not.Empty, dir);
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int f = 0; f < files.Length; f++)
            {
                string src = File.ReadAllText(files[f]);
                for (int i = 0; i < all.Length; i++)
                {
                    string[] names = { all[i].Layout.Id, all[i].Layout.Machine, all[i].Layout.Extension, all[i].FileSystemType };
                    for (int n = 0; n < names.Length; n++)
                    {
                        Assert.That(src, Does.Not.Contain("\"" + names[n] + "\""), Path.GetFileName(files[f]) + " hard-codes " + names[n]);
                    }
                    for (int k = 0; k < all[i].Layout.Options.Count; k++)
                    {
                        Assert.That(src, Does.Not.Contain("\"" + all[i].Layout.Options[k].Id + "\""), Path.GetFileName(files[f]) + " hard-codes an option id");
                    }
                    if (all[i].Provider is RetroIO.Storage.Core.ITransferConversionProvider conversions)
                    {
                        for (int c = 0; c < conversions.Conversions.Count; c++)
                        {
                            Assert.That(src, Does.Not.Contain("\"" + conversions.Conversions[c].Id + "\""), Path.GetFileName(files[f]) + " hard-codes a conversion id");
                        }
                    }
                }
            }
        }
    }
}
