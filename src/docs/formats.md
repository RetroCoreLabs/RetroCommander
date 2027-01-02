# Disk and file formats

Every kind of disk, tape and archive RetroCommander opens, and what it can do with each. Back to the [front page](https://github.com/RetroCoreLabs/RetroCommander#readme).

RetroCommander does not only read retro disks: on every format marked **Write** it copies files onto the disk,
renames, deletes and makes folders (where the filesystem has them), and changes the file properties the disk lets
you change (`retrocommander props` marks them with `*`). **New disk** means it can also make a blank,
formatted disk image of that kind (F2, or `retrocommander new`).

<!-- generated: retrocommander formats --markdown; FormatsTableTests fails when this differs -->
| Filesystem | Machines | File types | Read | Write | New disk |
|---|---|---|:-:|:-:|:-:|
| Amiga floppy images (ADF, AmigaDOS OFS and FFS) | Commodore Amiga | `.adf` | ✅ | ✅ | ✅ |
| Amiga hard disk images (HDF, with or without a partition table) | Commodore Amiga | `.hdf` | ✅ | ✅ | ✅ |
| Amiga packed floppy images (DMS, only reading) | Commodore Amiga | `.dms` | ✅ | — | — |
| Amiga Unix boot floppy | Commodore Amiga (Amiga Unix) | `.adf` | ✅ | — | — |
| Amiga Unix install tape (index.tape) | Commodore Amiga (Amiga Unix) | `.tape` | ✅ | — | — |
| Atari ST floppy images (.st) | Atari ST | `.st` | ✅ | ✅ | ✅ |
| Atari ST floppy images with copy protection (.stx) | Atari ST | `.stx` | ✅ | — | — |
| Atari ST hard disk images | Atari ST | `.img` | ✅ | ✅ | ✅ |
| Atari ST packed floppy images (.msa) | Atari ST | `.msa` | ✅ | ✅ | ✅ |
| Berkeley Fast File System (FFS/UFS) | — | `.ffs .ufs .img .dsk` | ✅ | — | — |
| CMD hard disk image (DHD) | Commodore 64, Commodore 128 | `.dhd` | ✅ | ✅ | ✅ |
| Commodore 1541 disk images with raw tracks (.g64) | Commodore 64 (1541) | `.g64` | ✅ | — | — |
| Commodore CRT cartridge image | Commodore 64 | `.crt` | ✅ | — | — |
| Commodore disk images (D64/D71/D81) | Commodore 64 (1541), Commodore 128 (1571, 1581) | `.d64 .d71 .d81` | ✅ | ✅ | ✅ |
| Commodore PC64 program container (.P00) | Commodore 64 | `.p00` | ✅ | — | — |
| Commodore PRG program file | Commodore 8-bit computers | `.prg` | ✅ | — | — |
| Commodore T64 tape archive | Commodore 64 | `.t64` | ✅ | — | — |
| Commodore TAP tape image | Commodore 8-bit computers | `.tap` | ✅ | — | — |
| CP/M disk (Commodore 128 and 64 CP/M on D64, D71 and D81 images; Kaypro II and 4 and Osborne 1 raw or ImageDisk images; Amstrad CPC DSK; Amstrad PCW DSK; CP/M-86 on 160 KB IBM PC and 320 KB IBM PC-XT floppies; TIKI-100 floppies and 8 MB hard disk) | Commodore 128, Commodore 64, Kaypro II, Kaypro 4, Osborne 1, Amstrad CPC, Amstrad PCW, IBM PC (CP/M-86), IBM PC-XT (CP/M-86), TIKI-100 | `.d64 .d71 .d81 .img .dsk .imd` | ✅ | ✅ | ✅ |
| Dragon 32/64 DSK/JVC disk images (35/40/80 tracks, DragonDOS) | Dragon 32, Dragon 64, TRS-80 Color Computer | `.dsk .jvc` | ✅ | ✅ | ✅ |
| Dragon 32/64 VDK disk images (40/80 tracks, DragonDOS) | Dragon 32, Dragon 64 | `.vdk` | ✅ | ✅ | ✅ |
| Dragon and Color Computer DMK disk images (DragonDOS, DECB, OS-9) | Dragon 32, Dragon 64, TRS-80 Color Computer | `.dmk` | ✅ | ✅ | ✅ |
| LhA archive (also WHDLoad installs) | Commodore Amiga | `.lha .lzh` | ✅ | — | — |
| LZX archive | Commodore Amiga | `.lzx` | ✅ | — | — |
| Nord Disk File System | Norsk Data ND-100, Norsk Data ND-500 | `.nd .ndfs .nord .ndf` | ✅ | ✅ | ✅ |
| PC floppy disk images (360KB-2.88MB, FAT12/FAT16) | IBM PC | `.img .ima .vfd .flp .hdd .vhd` | ✅ | ✅ | ✅ |
| Unix cpio archive (also packed with compress) | Unix, Commodore Amiga (Amiga Unix) | `.cpio` | ✅ | — | — |
| Unix System V disk (s5) | Commodore Amiga (Amiga Unix) | `.adf .img` | ✅ | — | — |
| UNIX V7 filesystem (1979) | — | `.bsd .img .dsk` | ✅ | — | — |
| ZIP archive | — | `.zip` | ✅ | — | — |
<!-- end of generated table -->

Ordinary folders on your own computer are read and written as usual. The remote servers the
[file manager](../RetroCommander.Desktop/README.md#connecting-to-a-server) connects to — FTP, FTPS, SFTP, TNFS, Econet and COSMOS — are
described there.

The table is made from RetroIO, the library that does the work: `retrocommander formats --markdown` prints it
for the build you have, and a test fails when this page's copy differs.

## About the disk formats

A disk image is a byte-for-byte copy of a floppy or a hard disk, and the bytes mean nothing
until you know the filesystem that wrote them. Between roughly 1975 and 1995 almost every
machine had its own, and they do not resemble each other.

**D64** is a Commodore 64 floppy: 35 tracks, a directory at track 18, and a sector-chain
layout that predates the idea of a file allocation table. **NDFS** is what a Norsk Data
ND-100 minicomputer boots SINTRAN III from. **DragonDOS** belongs to the Dragon 32/64.
**CP/M** ran on hundreds of 8-bit machines, the TIKI-100 among them, and **OS-9** on the
Color Computer and the Dragon. **UNIX V7** and **FFS** are the early UNIX filesystems, which
is where most of the ideas in a modern one come from. **FAT12 and 16** are the DOS ones, the
family still in everyday use. The full list is [above](#disk-and-file-formats).

Getting a file out of one of these usually means a format-specific command-line tool, if one
exists at all, and a different tool for the next format. Copying *between* two formats means
both tools and an intermediate directory. This is the ordinary answer: mount them all in one
namespace, and drag.
