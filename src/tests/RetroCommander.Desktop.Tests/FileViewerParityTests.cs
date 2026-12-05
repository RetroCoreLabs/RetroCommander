//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using Avalonia.Headless.NUnit;
using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    // A file whose every byte has even parity (SINTRAN III text) opens in the viewer with bit 7 cleared.
    [TestFixture]
    public class FileViewerParityTests
    {
        [AvaloniaTest]
        public void ParityText_OpensWithBit7Cleared()
        {
            FileViewerDialog viewer = new FileViewerDialog("HELLO:SYMB", WithEvenParity("HELLO WORLD\r\n"u8.ToArray()));
            Assert.That(viewer.ClearBit7CheckBox.IsChecked, Is.True);
            Assert.That(viewer.ContentViewer.Text, Does.Contain("HELLO WORLD"));
        }

        // Plain 7-bit text has nothing to clear, even where its bytes happen to be even.
        [AvaloniaTest]
        public void PlainText_KeepsBit7()
        {
            FileViewerDialog viewer = new FileViewerDialog("plain.txt", "AAAA"u8.ToArray());
            Assert.That(viewer.ClearBit7CheckBox.IsChecked, Is.False);
        }

        // One byte with odd parity means the file is not parity text: every byte must have it.
        [AvaloniaTest]
        public void OneOddByte_KeepsBit7()
        {
            byte[] data = WithEvenParity("HELLO WORLD\r\n"u8.ToArray());
            data[3] ^= 0x80;
            FileViewerDialog viewer = new FileViewerDialog("mixed.bin", data);
            Assert.That(viewer.ClearBit7CheckBox.IsChecked, Is.False);
        }

        // Bit 7 set where the low seven bits hold an odd number of ones, so each byte holds an even number.
        private static byte[] WithEvenParity(byte[] plain)
        {
            byte[] stored = new byte[plain.Length];
            for (int i = 0; i < plain.Length; i++)
            {
                int ones = System.Numerics.BitOperations.PopCount((uint)(plain[i] & 0x7F));
                stored[i] = (byte)((ones & 1) != 0 ? plain[i] | 0x80 : plain[i]);
            }

            return stored;
        }
    }
}
