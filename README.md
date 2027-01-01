# RetroCommander

**A file manager for vintage disk images that reads _and writes_ them.** One window, two panes, and every format
RetroIO knows — D64, NDFS, DragonDOS, CP/M, FAT, UNIX V7, FFS and the rest — alongside ordinary directories and remote
shares. Copy files onto a disk image as easily as off it, rename, delete, make folders, and make new blank disks; see
[Supported filesystems](#supported-filesystems) for which formats can be written.

[![build](https://github.com/RetroCoreLabs/RetroCommander/actions/workflows/build.yml/badge.svg)](https://github.com/RetroCoreLabs/RetroCommander/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/RetroCoreLabs/RetroCommander)](https://github.com/RetroCoreLabs/RetroCommander/releases)
[![licence](https://img.shields.io/github/license/RetroCoreLabs/RetroCommander)](LICENSE)
[![downloads](https://img.shields.io/github/downloads/RetroCoreLabs/RetroCommander/total)](https://github.com/RetroCoreLabs/RetroCommander/releases)

[What it does](#why-this-repo-exists) · [Download](#download-and-run) · [Building](#building-from-source) · [See it at work](#see-it-at-work) · [Filesystems](#supported-filesystems) · [The formats](#what-it-sits-on) · [About the disk formats](#about-the-disk-formats) · [API documentation](https://retrocorelabs.github.io/RetroCommander/)

![RetroCommander opening a Norsk Data ND-100 SINTRAN disc: the disc's details, the list of users, into SYSTEM and down its files, then into NOTIS, the word processing system; a file copied out to a folder on the right and a text file copied back onto the disc.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-sintran.gif)

| | |
|---|---|
| ![A Commodore 64 D64 disk image open in the left pane, ten programs listed with their sizes and 132 KB free, and a folder of disk images in the right pane; dark theme.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/c64-dark.png) | ![A Norsk Data SINTRAN disc (NDFS) open in the left pane at user RONNY, four files with their SINTRAN types PLNC, PROG and SYMB; light theme.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/ndfs-light.png) |
| A Commodore 64 disk beside a folder | A Norsk Data SINTRAN disc, files by user |
| ![The New image window: a list of machines on the left, Norsk Data ND-100 chosen, and a 75 MB SINTRAN disc with its directory name, boot loader and size details; dark theme.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/new-image-dark.png) | ![The Open window with a saved SFTP connection filled in: host, port, user, key file and host key check; light theme.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/open-light.png) |
| New disk images for many machines | Saved connections to FTP, SFTP, TNFS and COSMOS servers |

## See it at work

Every picture here is the real program, opening real disk images. Each tour starts with both panes in the same folder, opens the disk image (the Mount window shows what was found on it), walks through it, then copies a file out to a folder and one back onto the disk.

**Commodore 64 and 128** - D64 and D81 disks, the directory drawn the way the C64 draws it, PETSCII art and all.

![Six Commodore disks one after another, the names drawn in PETSCII in the pane and in the listing window: separator lines, block letters and logos made of graphics characters, light blue on dark blue. A file whose name a PC cannot use is copied out: RetroCommander says why and asks for a new name.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-c64.gif)

Copying is the same for every format: pick the files, press F5. A folder is copied to your PC with everything in it.

![Three programs on a Commodore 64 disk picked one by one in the left pane, copied with F5, and shown in the folder in the right pane.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/demo.gif)

**TIKI-100 (CP/M)** - an 8 MB hard disk: user 0's files, then the user areas 1, 6 and 9 as folders, and a floppy beside it.

![A TIKI-100 hard disk scrolled through, its user areas USER1, USER6 and USER9 opened one after another, a file copied out and one copied in, and a TIKI-100 floppy opened in the right pane.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-tiki.gif)

**UNIX V7 filesystem** - a 2.11BSD boot disk: /bin, /etc and /dev.

![A 2.11BSD disk: the root folder, /bin scrolled through, /etc and /dev, and a file from /bin copied out to a folder.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-unix.gif)

**Berkeley Fast File System** - a Sun-2 disk with SunOS 3.2.

![A SunOS 3.2 disk: the partition picked in the Mount window, the root folder, /bin scrolled through, /etc and /dev, and a file from /bin copied out to a folder.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-ffs.gif)

**OS-9** - NitrOS-9 for the Tandy Color Computer 3: CMDS, SYS and DEFS.

![A NitrOS-9 disk: the root folder, CMDS scrolled through, SYS and DEFS, and a file copied out and one copied in.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-os9.gif)

**IBM PC (FAT12)** - an IBM PC-DOS 3.30 floppy.

![An IBM PC-DOS 3.30 floppy scrolled through, a file copied out and one copied in, then a TIKI-100 floppy opened beside it.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-pc.gif)

**PC/AT hard disk (FAT16)** - a 68 MB disk with MS-DOS 6.22 and Windows 3.11. The Mount window finds the partition table and opens the first partition.

![A PC/AT hard disk: the Mount window with partition 0, FAT16, picked; then DOS and WINDOWS scrolled through, a file copied out and one copied in.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-pc-at.gif)

**PC/XT hard disk (FAT12)** - a 32 MB XT-IDE disk in a .vhd file.

![A PC/XT hard disk in a .vhd file: two folders opened, a file copied out and one copied in.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-pc-xt.gif)

**File servers** - F9 opens a server the same way as a disk: the kind picked in the Open window, its
settings filled in, the server's folders walked in the left pane, and a file copied to a folder on
this computer in the right pane.

A Norsk Data SINTRAN machine over COSMOS: the machines the link reaches are folders; here D100.

![The Open window with COSMOS picked and the user SYSTEM; the machines D100 to D200 as folders; D100's files scrolled through, and RONNY:TXT copied to an empty folder on the right as RONNY.TXT.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-cosmos.gif)

TNFS, the FujiNet project's public server:

![The Open window with TNFS picked, the server tnfs.fujinet.online and the UDP transport; its folders for many machines, then CBM, and sidtester.prg copied to an empty folder on the right.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-tnfs.gif)

FTP, FTP with TLS and SFTP, to a Linux machine:

![The Open window with FTP picked and host, user and password filled in; the server's root, then /etc scrolled through, and os-release copied to an empty folder on the right.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-ftp.gif)

![The same with FTPS: the Open window with "Accept any certificate" ticked for the server's own certificate, then /etc, and os-release copied.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-ftps.gif)

![The same with SFTP: the Open window with the server's host key filled in, then /etc, and os-release copied.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/tour-sftp.gif)

## Supported filesystems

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
[file manager](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Desktop/README.md) connects to — FTP, FTPS, SFTP, TNFS, Econet and COSMOS — are
described there.

The table is made from RetroIO, the library that does the work: `retrocommander formats --markdown` prints it
for the build you have, and a test fails when this README's copy differs.

## How this code was written

Some of the code in this repository was written with the help of AI.
Ronny Hansen directs the work, tests it against real hardware and emulators, and is responsible for
what is in the repository. We say so plainly so you know what you are using.

## Why this repo exists

Getting a file out of a thirty-year-old disk image usually means a format-specific command-line tool, if one exists
at all, and a different one for the next format. Copying a file *between* two formats means both tools and an
intermediate directory.

This is the ordinary answer: mount them all in one namespace and drag. A D64 and a TNFS share and a folder on your
disk are all just volumes, so copying between them is one operation rather than three steps — and the file
properties a folder on your PC cannot hold are kept in a `.xat` side file beside the copy rather than dropped.

It is also the most demanding consumer of RetroIO. A file manager touches **every** driver, which makes it the place
a format bug shows up first.

## The application

| Application | What it is | README |
|---|---|---|
| `RetroCommander` | The file manager | [README](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Desktop/README.md) |
| `retrocommander` | The same work from a command line or a script: list, copy in and out, new disks, conversions, directory art | [README](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Cli/README.md) |

---

## Status

The latest release is on the [Releases page](https://github.com/RetroCoreLabs/RetroCommander/releases),
with self-contained builds for Windows, Linux and macOS. The application builds and runs.

- **The solution builds in Release with no errors**, and three test projects cover it (see [Tests](#tests)).
- **Every driver RetroIO has is reachable** from the two panes, alongside ordinary
  directories and remote shares. A file manager touches all of them, which makes this the
  place a format bug appears first.
- **File properties a folder on your PC cannot hold are kept in a `.xat` side file** rather than
  dropped, and set again when the file is copied back onto a disk.

---
## Download and run

Take the download for your system from the [Releases page](https://github.com/RetroCoreLabs/RetroCommander/releases)
and unpack it. Each download holds two programs: RetroCommander, the window program, and `retrocommander`, the
same work as commands for a terminal or a script. Each program is a single self-contained file; nothing
needs to be installed, not even .NET.

| System | Download | What is in it | Start it |
|---|---|---|---|
| Windows | `RetroCommander-win-x64.zip` | `RetroCommander.Desktop.exe` (the window program), `retrocommander.exe` | Double-click `RetroCommander.Desktop.exe` |
| Linux | `RetroCommander-linux-x64.tar.gz` | `RetroCommander.Desktop` (the window program), `retrocommander`, the menu entry and icon, `install.sh`, `uninstall.sh` | `./RetroCommander.Desktop`, or install it (below) |
| macOS 15 or later, Intel | `RetroCommander-osx-x64.tar.gz` | `RetroCommander.app`, `retrocommander` | Open `RetroCommander.app` |
| macOS 15 or later, Apple silicon | `RetroCommander-osx-arm64.tar.gz` | `RetroCommander.app`, `retrocommander` | Open `RetroCommander.app` |

**Linux.** Unpack the download in a folder of its own. `./install.sh` copies the two programs to
`~/.local/bin`, the icon to `~/.local/share/icons/hicolor/256x256/apps/` and the menu entry to
`~/.local/share/applications/`, for your user only; RetroCommander is then in the desktop's menu.
`./uninstall.sh` removes exactly those files.

```sh
mkdir RetroCommander && tar -xzf RetroCommander-linux-x64.tar.gz -C RetroCommander
cd RetroCommander && ./install.sh
```

**macOS.** The programs are not signed or notarised, so macOS stops them the first time. Take the
download mark off once, then open the app as usual:

```sh
tar -xzf RetroCommander-osx-arm64.tar.gz
xattr -dr com.apple.quarantine RetroCommander.app retrocommander
```

## Building from source

| # | Requirement | Needed for | How to check |
|---|---|---|---|
| P1 | The .NET SDK named in `src/global.json` | Everything | `dotnet --info` |
| P2 | The RetroIO and RetroFrame packages in a `localfeed` folder beside this repository: see [CONTRIBUTING](.github/CONTRIBUTING.md) | Restore - they are not on nuget.org yet | `dir ..\localfeed` |
| P3 | PowerShell 7+ | `build.ps1` only; `dotnet build` in `src` works without it | `$PSVersionTable.PSVersion` |

```powershell
# from the repository root
.\src\build.ps1
src\publish\win-x64\RetroCommander.Desktop.exe
```

`build.ps1` builds, runs the tests and publishes each program as a single file: `RetroCommander.Desktop.exe`,
the window program, and `retrocommander.exe`, the command-line program. The GitHub build packs RetroIO
itself, so it needs no local folder.

---

## What it sits on

```mermaid
flowchart TB
    APP["RetroCommander"]
    VFS["RetroVFS<br/>one namespace, many providers"]

    subgraph SRC["What can be mounted"]
        IMG["Disk images<br/>D64, NDFS, DragonDOS, FAT, V7, FFS ..."]
        NAT["Native directories"]
        TNFS["A TNFS server"]
        ECO["An Econet file server"]
        NET["FTP, FTPS, SFTP"]
        COS["COSMOS<br/>a network of ND machines"]
    end

    DRIVERS["RetroIO.Storage.Formats<br/>the format drivers"]
    XAT["Extended attributes<br/>.xat sidecars, so metadata survives a copy"]

    APP --> VFS
    VFS --> IMG --> DRIVERS
    VFS --> NAT
    VFS --> TNFS
    VFS --> ECO
    VFS --> NET
    VFS --> COS
    APP --> XAT

    classDef app   fill:#2196F3,stroke:#1565C0,stroke-width:2px,color:#fff
    classDef core  fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef media fill:#9C27B0,stroke:#7B1FA2,stroke-width:2px,color:#fff
    classDef sock  fill:#3F51B5,stroke:#283593,stroke-width:2px,color:#fff
    classDef ok    fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff

    class APP app
    class VFS,DRIVERS core
    class IMG,NAT media
    class TNFS,ECO,NET,COS sock
    class XAT ok
```

## Opening a disk image from Explorer

Start RetroCommander with a disk image as its argument - `RetroCommander.Desktop.exe "Game Disk 1.d64"`, or a
double-click on a linked file - and it mounts the image in the left pane and opens the image's folder
in the right pane. Every extension a RetroIO driver declares works this way.

On Windows, **Settings > File associations** lists those extensions with a tick box each. A tick
links the extension to this copy of RetroCommander when you press Save, for the current user only
(no administrator rights needed); removing the tick removes the link and leaves any other program's
claim on the extension alone. If Windows has a default app chosen for an extension through its own
"Open with" dialog, that choice still wins.

## Copying between filesystems that do not agree

```mermaid
flowchart TB
    SRC2["A file on an NDFS image<br/>owner, access, dates"]
    ASK{"Where does<br/>the copy go?"}
    DISK["Another disk image<br/>keeps the properties it understands"]
    XATF["A folder on the PC<br/>NAME.EXT.xat beside the file"]
    BACK["Copied onto a disk again:<br/>the .xat is read and its<br/>properties set on the new file"]

    SRC2 --> ASK
    ASK -->|"a disk"| DISK
    ASK -->|"a folder"| XATF --> BACK

    classDef media fill:#9C27B0,stroke:#7B1FA2,stroke-width:2px,color:#fff
    classDef q     fill:#FFA726,stroke:#F57C00,stroke-width:2px,color:#000
    classDef ok    fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff

    class SRC2 media
    class ASK q
    class DISK,XATF,BACK ok
```

Each disk's driver says which file properties it keeps, and RetroIO's `FileCopy` carries them. A `.xat` is a small
JSON file; what each filesystem puts in it, and what comes back from it, is in
[File properties and .xat files](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Cli/README.md#file-properties-and-xat-files).

---

## Tests

| Project | Covers |
|---|---|
| `src/tests/RetroCommander.Desktop.Tests` | The windows, run without a screen |
| `src/tests/RetroCommander.Cli.Tests` | The command-line tool |
| `src/tests/RetroCommander.Core.Tests` | The shared parts: panels, copying, `.xat` side files, paths |

Some tests read real disk images from `Documents\RetroFS\test-images` under your user profile (the Dragon and PC
images exist only there; RetroIO's `src\eng\setup-test-data.ps1` sets the folder up). **`RETROFS_DATA_PATH` must not
be set**: it moves that folder, and the images then seem to have vanished.

The CP/M tests (TIKI-100, Kaypro and Osborne disks) read a folder of disk images that the environment variable
`RETROIO_TEST_IMAGES` names. The images do not come with the code; without them the tests are skipped. The pictures in this
README are made by `src/eng/make-showcase-pictures.ps1`: it runs the explicit tests `ShowcaseScreenshots` and
`ShowcaseTours` without a screen and turns their frames into GIFs with ffmpeg. The tours open the disk images in the
`showcase` folder inside it.

The tests that need a real server (FTP and SFTP on a Linux machine, Econet's Level 3 server in an emulator,
COSMOS against a SINTRAN machine run by RetroCore) are marked explicit: they run only when asked for by name, and
when asked for and the server is not there, they fail rather than skip.

The **drivers** are tested in RetroIO, against real disk images — `src/RetroIO.Storage.Formats/tests`. A format bug
found here belongs there as a test, because a driver fixed only in the file manager is a driver still broken for
the servers.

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
family still in everyday use. The full list is in [Supported filesystems](#supported-filesystems).

Getting a file out of one of these usually means a format-specific command-line tool, if one
exists at all, and a different tool for the next format. Copying *between* two formats means
both tools and an intermediate directory. This is the ordinary answer: mount them all in one
namespace, and drag.

---
## Conventions

- `python src/eng/check-docs.py` checks every link and diagram here.
- `pwsh src/eng/check-paths.ps1` finds paths that are only right on one computer.

## Contributing

See [CONTRIBUTING.md](.github/CONTRIBUTING.md) for how to get a build running, what the code is
expected to look like, and what will get a change sent back. A security problem goes through
[SECURITY.md](.github/SECURITY.md) and never a public issue.

## Licence

MIT. See [LICENSE](LICENSE).