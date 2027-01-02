<!-- front -->
# RetroCommander

[![build](https://github.com/RetroCoreLabs/RetroCommander/actions/workflows/build.yml/badge.svg)](https://github.com/RetroCoreLabs/RetroCommander/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/RetroCoreLabs/RetroCommander)](https://github.com/RetroCoreLabs/RetroCommander/releases)
![platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-blue)
[![downloads](https://img.shields.io/github/downloads/RetroCoreLabs/RetroCommander/total)](https://github.com/RetroCoreLabs/RetroCommander/releases)
[![licence](https://img.shields.io/github/license/RetroCoreLabs/RetroCommander)](LICENSE)

**Open the disks of old computers like folders, and copy files in, out and from one machine to another.**

<a href="https://github.com/RetroCoreLabs/RetroCommander/releases/latest"><img src="https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/button-download.svg" alt="Download" height="42"></a> <a href="#get-started"><img src="https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/button-get-started.svg" alt="Get started" height="42"></a> <a href="#guides"><img src="https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/button-guides.svg" alt="Guides" height="42"></a>
<!-- /front -->

The disks of four machines in one window: a Commodore 64, a Norsk Data ND-100, a Sun-2 and a TIKI-100. Then a file is copied to the PC.

![RetroCommander opening a Commodore 64 disk with its drawn directory, a SINTRAN disc, a SunOS disk and a TIKI-100 hard disk one after another, then copying KOPI.COM to a folder.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/demo.gif)

## Why

Getting a file out of a thirty-year-old disk image usually means a format-specific command-line tool, if one exists
at all, and a different one for the next format. Copying a file *between* two formats means both tools and an
intermediate directory.

RetroCommander is the ordinary answer: two panes, and everything you open is a folder. A Commodore disk, a file server and a folder on your PC stand
side by side, and a copy is one key. And it **writes** to the old disks too.

## What you can do

### Copy from one old machine to another

Two programs go from a TIKI-100 floppy straight onto a Norsk Data SINTRAN disc. The names follow the rules of the disc they land on: `KOPI.COM` becomes `KOPI:COM`.

![BJELKER.COM and KOPI.COM picked on a TIKI-100 CP/M floppy in the left pane and copied onto a SINTRAN disc in the right pane.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/copy.gif)

### See a Commodore disk as the machine drew it

Many disks have a picture in their directory, made of graphics characters. Give RetroCommander the character ROM of a Commodore 64 and it draws them.

![The directory listings of three Commodore 64 disks with logos and frames drawn in PETSCII characters.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/art.gif)

### Make a new blank disk

Choose the machine and the disk, and get an image that is formatted and ready for an emulator or a floppy drive replacement. Here a 75 MB disc for SINTRAN III.

![The New image window with a list of machines and the settings of a 75 MB SINTRAN disc for the ND-100.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/new-disk.png)

### Open a file server as if it were a disk

F9 opens FTP, FTPS, SFTP, TNFS, Econet and COSMOS, the network of Norsk Data machines. Here the public TNFS server of the FujiNet project, and a file fetched from it.

![The Open window with a TNFS server, its folders for many old machines, and sidtester.prg copied to a folder on the PC.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/server.gif)

### Do the same from a script

The download has a second program, `retrocommander`, that does it all as commands:

```text
retrocommander new games.d64 --disk cbm-d64 --set diskName=GAMES
retrocommander new dos.img --disk pc-360k
retrocommander copy-in HELLO.TXT games.d64
retrocommander copy games.d64:HELLO.TXT dos.img
retrocommander ls dos.img -l
```

### And more

- **The file's properties come along.** What a folder on your PC cannot hold, such as the owner or the file type, goes into a small [`.xat` file](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Desktop/README.md#copying-between-filesystems-that-do-not-agree)
  beside the copy, and comes back when the file is copied onto a disk again.
- **[Partitions](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Cli/README.md#partition)** of Amiga, Atari ST and CMD hard disks: add, change, format and delete.
- **View and edit** a file where it is, and change its properties.
- **[Open a disk from Explorer](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Desktop/README.md#opening-a-disk-image-from-explorer)** with a double-click.
- **Let an AI assistant do it:** the window has an [MCP server](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Desktop/README.md#the-mcp-server) inside, and you see everything it does.
- **See it all** in [the tour](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/docs/tour.md): fifteen short recordings.

## Get started

1. **Download RetroCommander** from the [Releases page](https://github.com/RetroCoreLabs/RetroCommander/releases/latest) and unpack it. It holds
   two programs, the window and `retrocommander`, the commands. Each is a single file; nothing needs to be installed, not even .NET.

   | System | Download | Start it |
   |---|---|---|
   | Windows | `RetroCommander-win-x64.zip` | Double-click `RetroCommander.Desktop.exe` |
   | Linux | `RetroCommander-linux-x64.tar.gz` | `./RetroCommander.Desktop`, or install it (below) |
   | macOS 15 or later, Apple silicon | `RetroCommander-osx-arm64.tar.gz` | Open `RetroCommander.app` (see below) |
   | macOS 15 or later, Intel | `RetroCommander-osx-x64.tar.gz` | The same |

2. **Find your disk image** in the left pane and press Enter. RetroCommander finds out what kind of disk it is.
3. **Pick a file and press F5.** It is copied to the folder in the right pane.

> [!IMPORTANT]
> **Work on copies.** A file you copy onto a disk image, edit or delete there changes the image itself.

**No disk image at hand?** Press F2 and make one, or take a real one from the [Norsk Data software archive](https://github.com/RetroCoreLabs/norskdata-software-archive).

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

## How it works

![You, a script or an AI assistant use RetroCommander, where everything you open is a folder. RetroIO finds out what a disk is, reads it and writes it. Below it are disk images, your folders and file servers.](https://raw.githubusercontent.com/RetroCoreLabs/RetroCommander/main/src/docs/images/readme/how-it-works.svg)

RetroCommander knows no disk format itself. [RetroIO](https://github.com/RetroCoreLabs/RetroIO), a set of C# libraries, does that work: it looks at the bytes, says what the
disk is, and reads and writes it. A file manager touches **every** driver, which makes this the place a format bug shows up first.
[Building RetroCommander](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/docs/building.md#what-it-sits-on) has the drawing of the code.

## Status

The newest download is version [0.3.1](https://github.com/RetroCoreLabs/RetroCommander/releases/tag/v0.3.1).

| Machines | Opens | Writes and makes new disks |
|---|---|---|
| Commodore 64 and 128 | D64, D71, D81, CMD hard disks, GEOS files, G64, T64, TAP, CRT, P00, PRG | D64, D71, D81, CMD hard disks |
| Commodore Amiga | ADF, HDF, DMS, Amiga Unix disks and tape, LhA, LZX | ADF, HDF |
| Atari ST | ST, MSA, STX, hard disks | ST, MSA, hard disks |
| IBM PC | FAT12 and FAT16 floppies and hard disks, VHD | The same |
| CP/M: TIKI-100, Kaypro, Osborne, Amstrad, Commodore, IBM PC | Their own disk layouts | The same |
| Dragon and Tandy Color Computer | DSK, JVC, VDK and DMK, with DragonDOS, DECB and OS-9 | The same |
| Norsk Data ND-100 and ND-500 | NDFS, the disks of SINTRAN III | The same |
| Unix | UNIX V7, Berkeley FFS, System V, cpio | Opens only |

- **[Disk and file formats](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/docs/formats.md)** has all thirty, with their file types and exactly what can be done with each.
- **853 automatic tests pass,** on real disk images and without a screen.
- **Servers:** FTP, FTPS, SFTP, TNFS, Econet and COSMOS have all been used from RetroCommander. [What was tried against what](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Desktop/README.md#connecting-to-a-server).
- **Not tried yet:** keeping a server's password in the keychain of a Mac, and COSMOS over a serial cable.

Faults and requests are welcome as [GitHub issues](https://github.com/RetroCoreLabs/RetroCommander/issues).

## Guides

| You want to | Read |
|---|---|
| See it at work, one disk at a time | [The tour](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/docs/tour.md) |
| Know whether it opens your disk | [Disk and file formats](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/docs/formats.md) |
| Know every window, and connect to a server | [The window program](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Desktop/README.md) |
| Use commands, or write a script | [The command-line program](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Cli/README.md) |
| Build it from the source code, or run the tests | [Building RetroCommander](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/docs/building.md) |

The [documentation site](https://retrocorelabs.github.io/RetroCommander/) has the same guides and the description of the code.

## About disk images

A disk image is a byte-for-byte copy of a floppy or a hard disk, and the bytes mean nothing
until you know the filesystem that wrote them. Between roughly 1975 and 1995 almost every
machine had its own, and they do not resemble each other. [More about them](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/docs/formats.md#about-the-disk-formats).

## Related projects

| Project | What it is |
|---|---|
| [RetroIO](https://github.com/RetroCoreLabs/RetroIO) | The libraries that read and write the disks, for your own programs |
| [RetroServer](https://github.com/RetroCoreLabs/RetroServer) | Serves files to old machines over TNFS, Econet and DriveWire |
| [RetroCore](https://github.com/RetroCoreLabs/RetroCore) | Emulators of many old machines, to run what is on the disks |

## Contributing and licence

See [CONTRIBUTING.md](.github/CONTRIBUTING.md) for how to get a build running, what the code is
expected to look like, and what will get a change sent back. A security problem goes through
[SECURITY.md](.github/SECURITY.md) and never a public issue.

Most of the code up to spring 2026 was written by hand. Since then AI tools have helped with code, tests and
documentation, and for the last two years with reading scanned manuals, ROMs and chips. [How it is made](https://retrocorelabs.github.io/about/#how-it-is-made).

MIT. See [LICENSE](LICENSE).
