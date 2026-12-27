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
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Local.Drivers;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// Changing the partitions of a hard disk through <see cref="PartitionDraft"/>, on a new Amiga disk of 20 MB with DH0.
    /// </summary>
    [TestFixture]
    public class PartitionDraftTests
    {
        private const long Megabyte = 1024 * 1024;

        private IFileSystemDriver _driver = null!;
        private DriverAdapterFileSystemPanel _panel = null!;
        private PartitionDraft _draft = null!;

        [SetUp]
        public void SetUp()
        {
            AmigaHardDiskDriverProvider provider = new AmigaHardDiskDriverProvider();
            MemoryStream stream = new MemoryStream();
            provider.CreateBlank("amiga-hd-rdb-20m", new Dictionary<string, string>(), stream);
            stream.Position = 0;
            _driver = provider.Mount(stream, readOnly: false, "amiga-hd-rdb-20m");
            _panel = new DriverAdapterFileSystemPanel("test", _driver, "file:///disk");
            _draft = PartitionDraft.Open(_panel)!;
        }

        [TearDown]
        public void TearDown()
        {
            _panel.Dispose();
            _driver.Dispose();
        }

        [Test]
        public void ANewDisk_HasDH0_AndNothingToWrite()
        {
            Assert.That(PartitionDraft.WhyNot(_panel), Is.Null);
            Assert.That(_draft.Partitions, Has.Count.EqualTo(1));
            Assert.That(_draft.NameOf(_draft.Partitions[0]), Is.EqualTo("DH0"));
            Assert.That(_draft.IsChanged, Is.False);
            Assert.That(_draft.Problems(), Is.Empty);
            Assert.That(_draft.LosesFiles(), Is.Empty);
        }

        // Ronny, 26 December 2026: "we need a partition tool". One disk is made into two, and files go into both.
        [Test]
        public async Task ASmallerPartitionAndANewOne_AreWritten_AndTakeFiles()
        {
            _driver.WriteFile("/DH0/OLD", new byte[] { 1 });
            DraftPartition first = _draft.Partitions[0];
            _draft.Resize(first, 8 * Megabyte);
            Assert.That(first.Format, Is.True, "a partition of another size has to be formatted");
            Assert.That(_draft.LosesFiles(), Is.EqualTo(new[] { "DH0" }));

            IReadOnlyList<DraftPiece> pieces = _draft.Pieces();
            Assert.That(pieces, Has.Count.EqualTo(2), "DH0 and the free room behind it");
            DraftPartition second = _draft.Add(pieces[1], 5 * Megabyte);
            Assert.That(_draft.NameOf(second), Is.EqualTo("DH1"), "the next free name");
            Assert.That(second.Size, Is.LessThanOrEqualTo(5 * Megabyte).And.GreaterThan(4 * Megabyte), "whole steps of the table");
            DraftPartition third = _draft.Add(_draft.Pieces()[2], long.MaxValue);
            Assert.That(_draft.NameOf(third), Is.EqualTo("DH2"));
            _draft.Remove(third);
            _draft.Set(second, _draft.Table.NameSetting, "WORK");
            Assert.That(_driver.ListDirectory("/"), Has.Length.EqualTo(1), "nothing is written yet");

            Assert.That(_draft.Write(), Is.Empty, "all are formatted");
            Assert.That(_draft.IsChanged, Is.False, "the draft shows the disk as it is now");
            await _panel.NavigateAsync("/");
            Assert.That(_panel.Entries, Has.Count.EqualTo(2));
            Assert.That(_driver.ListDirectory("/DH0"), Is.Empty);
            _driver.WriteFile("/DH0/A", new byte[] { 2 });
            _driver.WriteFile("/WORK/B", new byte[] { 3 });
            Assert.That(_driver.ReadFile("/DH0/A"), Is.EqualTo(new byte[] { 2 }));
            Assert.That(_driver.ReadFile("/WORK/B"), Is.EqualTo(new byte[] { 3 }));
        }

        [Test]
        public void AnotherNameKeepsTheFiles()
        {
            _driver.WriteFile("/DH0/KEEP", new byte[] { 7 });
            _draft.Set(_draft.Partitions[0], _draft.Table.NameSetting, "SYS");
            Assert.That(_draft.Partitions[0].Format, Is.False);
            Assert.That(_draft.LosesFiles(), Is.Empty);
            _draft.Write();
            Assert.That(_driver.ReadFile("/SYS/KEEP"), Is.EqualTo(new byte[] { 7 }));
        }

        [Test]
        public void AChangeTakenBack_SwitchesFormattingOffAgain_ButNotWhatTheUserAskedFor()
        {
            DraftPartition partition = _draft.Partitions[0];
            long size = partition.Size;
            _draft.Resize(partition, 8 * Megabyte);
            _draft.Resize(partition, size);
            Assert.That(partition.Format, Is.False);
            Assert.That(_draft.IsChanged, Is.False);

            partition.Format = true;
            _draft.Set(partition, _draft.Table.NameSetting, "SYS");
            Assert.That(partition.Format, Is.True, "another name says nothing about formatting");
        }

        [Test]
        public void FormattingAlone_EmptiesThePartition_AndSaysSoFirst()
        {
            _driver.WriteFile("/DH0/OLD", new byte[] { 1 });
            _draft.Partitions[0].Format = true;
            Assert.That(_draft.LosesFiles(), Is.EqualTo(new[] { "DH0" }));
            _draft.Write();
            Assert.That(_driver.ListDirectory("/DH0"), Is.Empty);
        }

        [Test]
        public void TwoPartitionsWithOneName_AreRefused_AndNothingIsWritten()
        {
            _draft.Resize(_draft.Partitions[0], 8 * Megabyte);
            DraftPartition second = _draft.Add(_draft.Pieces()[1], 5 * Megabyte);
            _draft.Set(second, _draft.Table.NameSetting, "DH0");
            Assert.That(_draft.Problems(), Is.Not.Empty);
            Assert.Throws<ArgumentException>(() => _draft.Write());
            Assert.That(_driver.ListDirectory("/"), Has.Length.EqualTo(1));
        }

        [TestCase("20", 20 * Megabyte)]
        [TestCase("1.5", 3 * Megabyte / 2)]
        [TestCase("1,5", 3 * Megabyte / 2)]
        [TestCase("120 kb", 120 * 1024)]
        [TestCase("0", null)]
        [TestCase("-3", null)]
        [TestCase("many", null)]
        public void ATypedSize_IsInMegabytes_UnlessItSaysOtherwise(string typed, long? bytes) => Assert.That(PartitionDraft.ParseSize(typed, "MB"), Is.EqualTo(bytes));

        // Files on a 1581 floppy lie beside its partitions, so the disk is not only partitions and free room.
        [Test]
        public void A1581Floppy_IsMeasuredInKB_AndAPartitionIsMadeBesideItsFiles()
        {
            CommodoreDiskDriverProvider provider = new CommodoreDiskDriverProvider();
            MemoryStream stream = new MemoryStream();
            stream.Write(provider.CreateBlank("cbm-d81", new Dictionary<string, string>()));
            stream.Position = 0;
            using IFileSystemDriver driver = provider.Mount(stream, readOnly: false, "cbm-d81");
            driver.WriteFile("/LETTER", new byte[600]);
            using DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel("test", driver, "file:///floppy");
            Assert.That(PartitionDraft.WhyNot(panel), Is.Null);
            PartitionDraft draft = PartitionDraft.Open(panel)!;
            Assert.That(draft.Unit, Is.EqualTo("KB"));

            IReadOnlyList<DraftPiece> pieces = draft.Pieces();
            DraftPiece taken = System.Linq.Enumerable.First(pieces, static p => p.IsTaken);
            Assert.That(taken.IsFree, Is.False);
            Assert.Throws<ArgumentException>(() => draft.Add(taken, 120 * 1024));

            DraftPiece free = System.Linq.Enumerable.First(pieces, static p => p.IsFree && p.Size >= 200 * 1024);
            DraftPartition partition = draft.Add(free, 125 * 1024);
            Assert.That(draft.InUnit(partition.Size), Is.EqualTo("120"), "whole tracks");
            draft.Set(partition, draft.Table.NameSetting, "LETTER");
            Assert.That(draft.Problems(), Is.Not.Empty, "a file has that name");
            draft.Set(partition, draft.Table.NameSetting, "WORK");
            Assert.That(draft.Problems(), Is.Empty);
            Assert.That(draft.Write(), Is.Empty);
            driver.WriteFile("/WORK/NOTE", new byte[] { 5 });
            Assert.That(driver.ReadFile("/LETTER"), Has.Length.EqualTo(600), "the file beside it is whole");
            Assert.That(driver.ListDirectory("/WORK"), Has.Length.EqualTo(1));
        }

        // A CMD hard disk keeps no gaps: what lies behind a deleted partition is moved down, files and all.
        [Test]
        public void ACmdHardDisk_MovesTheLaterPartitions_AndATypeBringsItsSize()
        {
            CmdHdDriverProvider provider = new CmdHdDriverProvider();
            MemoryStream stream = new MemoryStream();
            provider.CreateBlank("cmd-hd", new Dictionary<string, string>(), stream);
            stream.Position = 0;
            using IFileSystemDriver driver = provider.Mount(stream, readOnly: false, "cmd-hd");
            using DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel("test", driver, "file:///cmd");
            PartitionDraft draft = PartitionDraft.Open(panel)!;
            draft.Resize(draft.Partitions[0], Megabyte);
            AddLast(draft, 2 * Megabyte, "GAMES");
            DraftPartition floppy = AddLast(draft, Megabyte, "EMU");
            draft.Set(floppy, "type", "1581");
            Assert.That(draft.HasOneSize(floppy), Is.True);
            Assert.That(draft.InUnit(floppy.Size), Is.EqualTo("800"));
            AddLast(draft, Megabyte, "WORK");
            Assert.That(draft.Problems(), Is.Empty);
            Assert.That(draft.MovesFiles(), Is.Empty);
            draft.Write();

            byte[] content = new byte[70000];
            new Random(1).NextBytes(content);
            driver.WriteFile("/EMU/ONE", content);
            driver.WriteFile("/WORK/TWO", content);
            draft = PartitionDraft.Open(panel)!;
            draft.Remove(draft.Find("GAMES")!);
            Assert.That(draft.LosesFiles(), Is.EqualTo(new[] { "GAMES" }));
            Assert.That(draft.MovesFiles(), Is.EqualTo(new[] { "EMU", "WORK" }));
            draft.Write();
            Assert.That(driver.ReadFile("/EMU/ONE").AsSpan(0, content.Length).SequenceEqual(content), Is.True);
            Assert.That(driver.ReadFile("/WORK/TWO").AsSpan(0, content.Length).SequenceEqual(content), Is.True);
            Assert.That(driver.ListDirectory("/"), Has.Length.EqualTo(3));
        }

        // Partitions of an Atari have no name: TOS gives them letters by their place on the disk.
        [Test]
        public void AnAtariHardDisk_ShowsLetters_AndSaysWhichOnesChange()
        {
            AtariHardDiskDriverProvider provider = new AtariHardDiskDriverProvider();
            MemoryStream stream = new MemoryStream();
            provider.CreateBlank("atari-hd-20m", new Dictionary<string, string>(), stream);
            stream.Position = 0;
            using IFileSystemDriver driver = provider.Mount(stream, readOnly: false, "atari-hd-20m");
            using DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel("test", driver, "file:///atari");
            Assert.That(PartitionDraft.WhyNot(panel), Is.Null);
            PartitionDraft draft = PartitionDraft.Open(panel)!;
            Assert.That(draft.NameOf(draft.Partitions[0]), Is.EqualTo("C"));
            Assert.That(draft.Unit, Is.EqualTo("MB"));
            Assert.That(draft.InUnit(6 * Megabyte + 65536), Is.EqualTo("6.0625"), "one step of the table, whole");

            draft.Resize(draft.Partitions[0], 6 * Megabyte);
            DraftPartition second = draft.Add(draft.Pieces()[^1], 6 * Megabyte);
            Assert.That(draft.NameOf(second), Is.EqualTo("New partition"));
            DraftPartition third = draft.Add(draft.Pieces()[^1], 6 * Megabyte);
            Assert.That(draft.NameOf(third), Is.EqualTo("New partition 2"));
            Assert.That(draft.Problems(), Is.Empty);
            Assert.That(draft.LosesFiles(), Is.EqualTo(new[] { "C" }));
            Assert.That(draft.ChangesNames(), Is.Empty);
            Assert.That(draft.Write(), Is.Empty);
            Assert.That(draft.NameOf(second), Is.EqualTo("D"), "the letter it got");
            Assert.That(draft.NameOf(third), Is.EqualTo("E"));
            driver.WriteFile("/E/KEEP.TXT", new byte[] { 7 });

            draft.Remove(draft.Find("d")!);
            Assert.That(draft.LosesFiles(), Is.EqualTo(new[] { "D" }));
            Assert.That(draft.ChangesNames(), Is.EqualTo(new[] { "E" }));
            draft.Write();
            Assert.That(driver.ReadFile("/D/KEEP.TXT"), Is.EqualTo(new byte[] { 7 }), "the files stay and the letter changes");
            Assert.That(draft.NameOf(draft.Partitions[1]), Is.EqualTo("D"));

            // A new one in the gap: it is last in the draft but second on the disk.
            DraftPartition between = draft.Add(System.Linq.Enumerable.First(draft.Pieces(), static p => p.IsFree), 5 * Megabyte);
            Assert.That(draft.ChangesNames(), Is.EqualTo(new[] { "D" }));
            Assert.That(draft.Write(), Is.Empty);
            Assert.That(draft.NameOf(between), Is.EqualTo("D"));
            Assert.That(driver.ListDirectory("/D"), Is.Empty);
            Assert.That(driver.ReadFile("/E/KEEP.TXT"), Is.EqualTo(new byte[] { 7 }));
        }

        private static DraftPartition AddLast(PartitionDraft draft, long size, string name)
        {
            IReadOnlyList<DraftPiece> pieces = draft.Pieces();
            DraftPartition added = draft.Add(pieces[^1], size);
            draft.Set(added, draft.Table.NameSetting, name);
            return added;
        }

        [Test]
        public void ADiskWithoutATable_SaysWhyNot()
        {
            AmigaFloppyDriverProvider floppies = new AmigaFloppyDriverProvider();
            IFileSystemDriver floppy = floppies.Mount(new MemoryStream(floppies.CreateBlank("amiga-880k", new Dictionary<string, string>())), readOnly: false, "amiga-880k");
            using DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel("test", floppy, "file:///floppy");
            Assert.That(PartitionDraft.Open(panel), Is.Null);
            Assert.That(PartitionDraft.WhyNot(panel), Does.StartWith("Cannot change partitions"));
        }
    }
}
