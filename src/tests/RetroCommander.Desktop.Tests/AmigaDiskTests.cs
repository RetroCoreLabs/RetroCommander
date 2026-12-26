//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroIO.Storage.Local.Drivers;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// An Amiga floppy (.adf) in the real window.
    /// </summary>
    [TestFixture]
    public class AmigaDiskTests
    {
        [AvaloniaTest]
        public void AFile_IsCopiedIn_Renamed_AndCopiedOut_InAFolder()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            string disk = Path.Combine(host.Folder, "Work.adf");
            AmigaFloppyDriverProvider provider = new AmigaFloppyDriverProvider();
            File.WriteAllBytes(disk, provider.CreateBlank("amiga-880k", new Dictionary<string, string>()));
            using (FileStream stream = new FileStream(disk, FileMode.Open, FileAccess.ReadWrite))
            using (AmigaFloppyDriver driver = new AmigaFloppyDriver())
            {
                driver.Mount(stream, readOnly: false);
                driver.CreateDirectory("/Letters");
            }

            string folder = host.OpenBesideAFolder(disk);
            byte[] content = new byte[5000];
            for (int i = 0; i < content.Length; i++)
            {
                content[i] = (byte)(i * 7);
            }

            host.CopyRenameAndCopyBackInAFolder("Letters", folder, content);
        }
    }
}
