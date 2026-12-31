//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// When the window asks for a partition: by the table on the disk, not by how a name starts.
    /// </summary>
    [TestFixture]
    public class PartitionChoiceTests
    {
        [TestCase("FFS", PartitionTableType.Unknown, 0, true)]
        [TestCase("BSD", PartitionTableType.Unknown, 0, true)]
        [TestCase("FFS-Amiga", PartitionTableType.Unknown, 0, false)]
        [TestCase("Commodore", PartitionTableType.Unknown, 0, false)]
        [TestCase("PC-Floppy", PartitionTableType.Mbr, 1, false)]
        [TestCase("AnyName", PartitionTableType.SunLabel, 2, true)]
        [TestCase("AnyName", PartitionTableType.BsdDiskLabel, 1, true)]
        public void IsNeeded_GoesByTheTable(string type, PartitionTableType table, int count, bool asked)
        {
            PartitionDetectionResult found = new PartitionDetectionResult { TableType = table, Partitions = Partitions(table, count) };
            Assert.That(PartitionChoice.IsNeeded(type, found), Is.EqualTo(asked));
        }

        // A 1541 disk is not made of 512-byte sectors, which the partition search refuses.
        [Test]
        public void ADiskWhoseDriverHasNoPartitions_IsNotSearched()
        {
            string image = Path.Combine(Path.GetTempPath(), "rc-choice-" + Guid.NewGuid().ToString("N") + ".d64");
            RetroIO.Storage.Formats.CbmImageFactory.CreateBlankFile(RetroIO.Storage.Formats.CbmDiskType.D64, image, "TEST", "01");
            try
            {
                Assert.That(PartitionChoice.IsNeededFor("Commodore", image), Is.False);
            }
            finally
            {
                File.Delete(image);
            }
        }

        private static List<PartitionMetadata> Partitions(PartitionTableType table, int count)
        {
            List<PartitionMetadata> list = new List<PartitionMetadata>();
            for (int i = 0; i < count; i++)
            {
                list.Add(new PartitionMetadata
                {
                    Id = "P" + i,
                    DisplayText = "P" + i,
                    OffsetSectors = 1,
                    SizeSectors = 1,
                    FileSystemTypeCode = 1,
                    RecommendedUrn = string.Empty,
                    TableType = table
                });
            }

            return list;
        }
    }
}
