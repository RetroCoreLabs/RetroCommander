//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using RetroIO.Storage.Formats;
using RetroIO.Storage.Formats.Drivers;
using RetroIO.Storage.Ndfs.Drivers;

namespace RetroCommander.Core.Services
{
    /// <summary>
    /// Builder for creating DriverFactory with all standard drivers registered.
    /// Centralizes driver registration to keep it OUT of UI layer.
    /// </summary>
    public static class DriverFactoryBuilder
    {
        /// <summary>
        /// Creates a DriverFactory with ALL standard RetroFS drivers registered.
        /// </summary>
        public static DriverFactory CreateWithAllDrivers()
        {
            var factory = new DriverFactory();

            // Register all standard RetroFS drivers
            factory.Register(new NdfsDriverProvider());                  // Nord Disk File System
            factory.Register(new CommodoreDiskDriverProvider());        // Commodore D64/D71/D81
            factory.Register(new G64DriverProvider());                  // Commodore 1541 disks with raw tracks (.g64), only read
            factory.Register(new CmdHdDriverProvider());                // CMD hard disk for the Commodore 64/128 (.dhd)
            factory.Register(new AmigaFloppyDriverProvider());          // Amiga floppies (.adf), OFS and FFS
            factory.Register(new AmigaHardDiskDriverProvider());        // Amiga hard disks (.hdf), with or without a partition table
            factory.Register(new T64DriverProvider());                  // Commodore T64 tape archives
            factory.Register(new P00DriverProvider());                  // Commodore PC64 .P00 program container
            factory.Register(new PrgDriverProvider());                  // Commodore PRG program file
            factory.Register(new CrtDriverProvider());                  // Commodore CRT cartridge image
            factory.Register(new TapDriverProvider());                  // Commodore TAP tape image
            factory.Register(new DragonDskDriverProvider());            // DragonDOS DSK
            factory.Register(new DragonVdkDriverProvider());            // DragonDOS VDK
            factory.Register(new DragonDmkDriverProvider());            // DragonDOS DMK (track-level floppy image)
            factory.Register(new PcFloppyDriverProvider());             // PC Floppy (FAT12/16/32)
            factory.Register(new AtariFloppyDriverProvider());          // Atari ST floppies (.st)
            factory.Register(new AtariMsaDriverProvider());             // Packed Atari ST floppies (.msa)
            factory.Register(new AtariStxDriverProvider());             // Atari ST floppies with copy protection (.stx), only read
            factory.Register(new AtariHardDiskDriverProvider());        // Atari ST hard disks (.img), known by their partition table
            factory.Register(new V7DriverProvider());                   // UNIX V7 filesystem (BSD 2.11)
            factory.Register(new FfsDriverProvider());                  // Berkeley Fast File System (FFS/UFS) for SunOS 3.4 / 4.2BSD
            factory.Register(new S5DriverProvider());                   // UNIX System V (s5), such as the root floppy of Amiga Unix
            factory.Register(new AmigaUnixBootDriverProvider());        // Boot floppy of Amiga Unix: its loader and kernel
            factory.Register(new CpioDriverProvider());                 // Unix cpio archives, such as the files of the Amiga Unix install tape
            factory.Register(new AmigaUnixTapeDriverProvider());        // A whole Amiga Unix install tape, through its index.tape
            factory.Register(new DmsDriverProvider());                  // Packed Amiga floppies (.dms), only read
            factory.Register(new LhaDriverProvider());                  // LhA archives (.lha), such as WHDLoad installs
            factory.Register(new LzxDriverProvider());                  // LZX archives (.lzx) of the Amiga, only read
            factory.Register(new ZipDriverProvider());                  // ZIP archives (.zip), only read
            // CP/M: C128/C64 on D64/D71/D81, Kaypro .img, Amstrad CPC .dsk, CP/M-86 PC floppies.
            // It shares extensions with the Commodore, Dragon and PC floppy drivers; the
            // DriverFactory picks by the confidence each driver gives the image's own bytes.
            factory.Register(new CpmDriverProvider());

            return factory;
        }
    }
}
