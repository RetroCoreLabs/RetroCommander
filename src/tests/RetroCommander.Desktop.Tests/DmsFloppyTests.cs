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
using System.Text;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// Packed Amiga floppies (.dms) in the real window: opened like a disk and copied out of. They are only read.
    /// </summary>
    [TestFixture]
    public class DmsFloppyTests
    {
        private const int Cylinder = 2 * 11 * 512;

        [AvaloniaTest]
        public void AFileIsCopiedOut()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string folder = host.OpenBesideAFolder(NewFloppy(host));
            host.Run("ui.pane.select", "Readme", "left");
            host.Run("ui.file.copy");
            Assert.That(MainWindowTestHost.PollUntil(() => host.Status == "\u2713 Copied Readme"), Is.True, host.Status + " " + host.Error);
            Assert.That(File.ReadAllText(Path.Combine(folder, "Readme")), Is.EqualTo("hello"));
        }

        [AvaloniaTest]
        public void NothingIsCopiedIn_AndTheFileStaysTheSame()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.CopyInIsRefused(NewFloppy(host));
        }

        // A floppy with one file, made as an ordinary image first.
        private static string NewFloppy(MainWindowTestHost host)
        {
            string plain = Path.Combine(host.Folder, "Work.adf");
            File.WriteAllBytes(plain, new AmigaFloppyDriverProvider().CreateBlank("amiga-880k", new Dictionary<string, string>()));
            using (FileStream stream = new FileStream(plain, FileMode.Open, FileAccess.ReadWrite))
            using (AmigaFloppyDriver driver = new AmigaFloppyDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.WriteFile("/Readme", Encoding.ASCII.GetBytes("hello"));
            }

            string path = Path.Combine(host.Folder, "Work.dms");
            File.WriteAllBytes(path, Pack(File.ReadAllBytes(plain)));
            File.Delete(plain);
            return path;
        }

        // Puts the cylinders in a .dms file as they are (method 0), each with a header of 20 bytes: its number, its length three times,
        // the sum of its bytes, and the checksums of the contents and of the header.
        private static byte[] Pack(byte[] floppy)
        {
            using MemoryStream file = new MemoryStream();
            byte[] start = new byte[56];
            "DMS!"u8.CopyTo(start);
            BinaryPrimitives.WriteUInt16BigEndian(start.AsSpan(54), Crc16(start.AsSpan(4, 50)));
            file.Write(start);
            for (int i = 0; i < floppy.Length / Cylinder; i++)
            {
                ReadOnlySpan<byte> content = floppy.AsSpan(i * Cylinder, Cylinder);
                byte[] header = new byte[20];
                "TR"u8.CopyTo(header);
                BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), (ushort)i);
                ushort sum = 0;
                for (int b = 0; b < content.Length; b++)
                {
                    sum += content[b];
                }

                for (int at = 6; at <= 10; at += 2)
                {
                    BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(at), Cylinder);
                }

                BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(14), sum);
                BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(16), Crc16(content));
                BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(18), Crc16(header.AsSpan(0, 18)));
                file.Write(header);
                file.Write(content);
            }

            return file.ToArray();
        }

        // CRC-16 with the polynomial 8005h, lowest bit first, starting at 0.
        private static ushort Crc16(ReadOnlySpan<byte> data)
        {
            int crc = 0;
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1;
                }
            }

            return (ushort)crc;
        }
    }
}
