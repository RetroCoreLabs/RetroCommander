//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// Floppies of the Commodore 1541 with raw tracks (.g64) in the real window. They are only read.
    /// </summary>
    [TestFixture]
    public class G64DiskTests
    {
        private const int Tracks = 35;

        // What the drive writes for four bits: the table in the 1541's ROM, as in gcr.c of VICE.
        private static readonly int[] Code = { 0x0A, 0x0B, 0x12, 0x13, 0x0E, 0x0F, 0x16, 0x17, 0x09, 0x19, 0x1A, 0x1B, 0x0D, 0x1D, 0x1E, 0x15 };

        // Sectors on a track, by speed zone.
        private static readonly int[] SectorsInZone = { 17, 18, 19, 21 };

        [AvaloniaTest]
        public void AFile_IsCopiedOut_AndAFileWithAProtectedSector_SaysWhyNot()
        {
            byte[] content = new byte[30000];
            new Random(6).NextBytes(content);
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = NewDisk(host, content, out string badSector);
            host.CopyOutABadAndAGoodFile(disk, "BAD", badSector + " has a wrong checksum", "GOOD", content);
        }

        [AvaloniaTest]
        public void NothingIsCopiedIn_AndTheImageStaysTheSame()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.CopyInIsRefused(NewDisk(host, new byte[600], out _));
        }

        // Makes a plain disk with the files BAD and GOOD, and writes its tracks as the drive does (VICE manual, section 17.3.1, and
        // gcr.c of VICE). The first sector of BAD gets a wrong checksum.
        private static string NewDisk(MainWindowTestHost host, byte[] good, out string badSector)
        {
            string plain = Path.Combine(host.Folder, "plain.d64");
            CbmImageFactory.CreateBlankFile(CbmDiskType.D64, plain, "GAME", "01");
            int badTrack;
            int badNumber;
            using (FileStream stream = new FileStream(plain, FileMode.Open, FileAccess.ReadWrite))
            using (CommodoreDiskDriver driver = new CommodoreDiskDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.WriteFile("/BAD", new byte[100]);
                driver.WriteFile("/GOOD", good);
                FileMetadata bad = driver.GetMetadata("/BAD")!;
                badTrack = Convert.ToInt32(bad.GetProperty<object>("StartTrack"));
                badNumber = Convert.ToInt32(bad.GetProperty<object>("StartSector"));
            }

            badSector = "Sector " + badNumber + " of track " + badTrack;
            byte[] sectors = File.ReadAllBytes(plain);
            const int places = Tracks * 2; // the file has a place for each half track
            const int largest = 7928;
            byte[] lists = new byte[places * 8];
            using MemoryStream data = new MemoryStream();
            int at = 0;
            for (int track = 1; track <= Tracks; track++)
            {
                int zone = track <= 17 ? 3 : track <= 24 ? 2 : track <= 30 ? 1 : 0;
                int count = SectorsInZone[zone];
                byte[] raw = Track(track, sectors.AsSpan(at, count * 256), track == badTrack ? badNumber : -1);
                at += count * 256;
                int place = (track - 1) * 2;
                BinaryPrimitives.WriteInt32LittleEndian(lists.AsSpan(place * 4), 12 + lists.Length + (int)data.Length);
                BinaryPrimitives.WriteInt32LittleEndian(lists.AsSpan((places + place) * 4), zone);
                data.Write(new byte[] { (byte)raw.Length, (byte)(raw.Length >> 8) });
                data.Write(raw);
            }

            string path = Path.Combine(host.Folder, "Game.g64");
            using FileStream file = new FileStream(path, FileMode.Create);
            file.Write("GCR-1541"u8);
            file.Write(new byte[] { 0, places, largest & 0xFF, largest >> 8 });
            file.Write(lists);
            data.WriteTo(file);
            return path;
        }

        // Each sector is a header and a block of data, both after a run of one bits.
        private static byte[] Track(int track, ReadOnlySpan<byte> sectors, int badSector)
        {
            List<byte> raw = new List<byte>();
            for (int i = 0; i < sectors.Length / 256; i++)
            {
                AddBlock(raw, new byte[] { 0x08, (byte)(i ^ track ^ '0' ^ '1'), (byte)i, (byte)track, (byte)'0', (byte)'1', 0x0F, 0x0F });
                byte[] block = new byte[260];
                block[0] = 0x07;
                sectors.Slice(i * 256, 256).CopyTo(block.AsSpan(1));
                byte sum = (byte)(i == badSector ? 1 : 0);
                for (int j = 1; j <= 256; j++)
                {
                    sum ^= block[j];
                }

                block[257] = sum;
                AddBlock(raw, block);
            }

            return raw.ToArray();
        }

        // Four bytes become five on the disk. The lengths used here are whole groups of four, so every block ends on a byte.
        private static void AddBlock(List<byte> raw, byte[] block)
        {
            raw.AddRange(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF });
            for (int i = 0; i < block.Length; i += 4)
            {
                long bits = 0;
                for (int j = 0; j < 4; j++)
                {
                    bits = bits << 10 | (long)(Code[block[i + j] >> 4] << 5 | Code[block[i + j] & 15]);
                }

                for (int shift = 32; shift >= 0; shift -= 8)
                {
                    raw.Add((byte)(bits >> shift));
                }
            }

            raw.AddRange(new byte[] { 0x55, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55 });
        }
    }
}
