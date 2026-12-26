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
        [TestCase("0", null)]
        [TestCase("-3", null)]
        [TestCase("many", null)]
        public void ATypedSize_IsInMegabytes(string typed, long? bytes) => Assert.That(PartitionDraft.FromMegabytes(typed), Is.EqualTo(bytes));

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
