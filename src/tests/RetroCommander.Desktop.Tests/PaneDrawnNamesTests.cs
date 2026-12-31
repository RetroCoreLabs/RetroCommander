//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NUnit.Framework;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// A disk that draws its names (a Commodore disk) shows them in the two panes the way the
    /// machine shows them, from the character ROM the user chose: PETSCII graphics in the file list,
    /// not question marks. Without a ROM the names stay text.
    /// </summary>
    [TestFixture]
    public class PaneDrawnNamesTests
    {
        [AvaloniaTest]
        public void ACommodoreName_IsDrawnFromTheRom_InThePane()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            string rom = WriteFileAndRom(host);
            string? before = Themes.UiSettings.Instance.CharacterRomPath;
            Themes.UiSettings.Instance.CharacterRomPath = rom;
            try
            {
                host.Window.Show();
                host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");

                FileEntryViewModel row = Row(host, "A");
                Assert.That(row.HasNameImage, Is.True, "the name is drawn, not written as text");
                Assert.That(row.NameImage!.PixelSize.Height, Is.EqualTo(8), "one glyph high");
                Assert.That(Pixel(row.NameImage, 0, 0), Is.EqualTo(0xFF6C5EB5u), "the first column of A's glyph is ink (light blue)");
                Assert.That(Pixel(row.NameImage, 1, 0), Is.EqualTo(0xFF352879u), "the rest is paper (dark blue)");
            }
            finally
            {
                Themes.UiSettings.Instance.CharacterRomPath = before;
            }
        }

        [AvaloniaTest]
        public void WithNoRom_TheNameIsText()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: true);
            WriteFileAndRom(host);
            string? before = Themes.UiSettings.Instance.CharacterRomPath;
            Themes.UiSettings.Instance.CharacterRomPath = null;
            try
            {
                host.Window.Show();
                host.WaitForStatus("✓ Mounted " + MainWindowTestHost.ImageName + " on left panel");
                Assert.That(Row(host, "A").HasNameImage, Is.False);
            }
            finally
            {
                Themes.UiSettings.Instance.CharacterRomPath = before;
            }
        }

        // Writes the file "A" onto the host's disk and a ROM beside it whose every glyph is blank
        // except A's (41h) in the first set: a left pixel column.
        private static string WriteFileAndRom(MainWindowTestHost host)
        {
            RawDirectoryLayout layout;
            using (FileStream stream = new FileStream(host.ImagePath, FileMode.Open, FileAccess.ReadWrite))
            using (CommodoreDiskDriver driver = new CommodoreDiskDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.WriteFile("A", new byte[254]);
                layout = ((IRawDirectoryNames)driver).RawLayout;
            }

            byte[] rom = new byte[layout.CharacterRomSize];
            int start = layout.CharacterSets[0].Offset + (layout.GlyphIndex[0x41] * layout.GlyphHeight);
            for (int r = 0; r < layout.GlyphHeight; r++)
            {
                rom[start + r] = 0x80;
            }

            string path = Path.Combine(host.Folder, "rom.bin");
            File.WriteAllBytes(path, rom);
            return path;
        }

        private static FileEntryViewModel Row(MainWindowTestHost host, string name)
        {
            System.Collections.IList rows = (System.Collections.IList)host.Window.LeftPanel.ItemsSource!;
            for (int i = 0; i < rows.Count; i++)
            {
                FileEntryViewModel vm = (FileEntryViewModel)rows[i]!;
                if (vm.Entry != null && vm.Entry.Name == name)
                {
                    return vm;
                }
            }

            Assert.Fail("the left pane does not list " + name);
            return null!;
        }

        // One pixel as a BGRA word read little-endian, so it reads 0xAARRGGBB.
        private static uint Pixel(Bitmap bitmap, int x, int y)
        {
            using ILockedFramebuffer frame = ((WriteableBitmap)bitmap).Lock();
            int[] one = new int[1];
            Marshal.Copy(frame.Address + (y * frame.RowBytes) + (x * 4), one, 0, 1);
            return unchecked((uint)one[0]);
        }
    }
}
