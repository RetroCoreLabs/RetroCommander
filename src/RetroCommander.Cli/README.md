# retrocommander-cli

`retrocommander-cli` does what the RetroCommander window does, as commands: make blank disks,
list them, copy files in and out, copy between disks, delete, rename, convert disk images, link
file types in Windows. You can type the commands, put them in a script, or have another program
run them.

It is built on `RetroCommander.Core`, the same code the window uses, so the two treat a disk the
same way. Every choice that depends on the disk format comes from the RetroIO drivers: which
formats exist, which blank disks can be made and their options, which conversions a disk offers,
and which file properties travel with a copied file. The tool's own code names no format, and a
test fails if it ever does.

## Running it

Build it from `src`:

```powershell
dotnet build RetroCommander.Cli -c Release
```

The program is `RetroCommander.Cli\bin\Release\net11.0\retrocommander-cli.exe`. With no command it
opens a prompt; `retrocommander-cli --help` lists every command.

## Disks and paths

A disk is named by its image file, and a place on it by a colon and a path:

| You write | It means |
|---|---|
| `game.d64` | the disk, at its top folder |
| `game.d64:README.TXT` | a file on it |
| `hd.img:/SUB/FILE.TXT` | a file in a folder |
| `C:\disks\a.d64:HELLO` | a full Windows path works; the drive letter's colon is not taken as the split |
| `tnfs://host/` | a file server or folder, opened at its top (see below) |

The split is the first colon whose left part is an existing file. Names are matched without
regard to upper and lower case, as in the window.

### Servers and folders

An address opens one of the kinds RetroIO offers (the same list as the window's Open): a folder
on this computer, FTP, FTPS, SFTP, TNFS, Econet or COSMOS. The part before `://` is RetroIO's id for the
kind; the rest fills its settings:

| You write | Setting |
|---|---|
| `sftp://ronny@server/...` | user |
| `ftp://ronny:secret@server/...` | user and password |
| `tnfs://server:16384/...` | host and port |
| `.../home/disks` | the folder shown as the top |
| `...?host_key_check=accept-new` | any other setting the kind has, as `id=value`, several joined by `&` |
| `local:///E:/Disks` | a folder on this computer |
| `cosmos:///D100` | a kind with no folder setting (COSMOS): the path is moved into after opening, as on a disk |

The command line never reads what the window keeps: no saved connection, no kept password and no
link settings from the settings dialog. Everything a command needs is on its command line.

#### COSMOS: a network of ND machines

COSMOS reaches SINTRAN machines over XMSG. The top level of `cosmos://` lists the machines the
nearest one knows (its name table), and a machine opens like a folder: `cosmos:///D100`. A file is
`NAME:TYPE`, and a file kept in several versions is listed once per version as `NAME:TYPE;N`.
You are logged in as SYSTEM with no password on each machine.

A listing is slow: D100's top folder (255 files) takes 40-60 s. COSMOS hands out one entry per
request, each followed by a short acknowledgement both ways; SINTRAN's own `LIST-FILES` on another
machine works the same way and is no faster (measured 2026-12-22).

The link is not part of the address. It is given with `--link KEY=VALUE`, once per setting; a
setting left out takes RetroIO's default, and a wrong or missing one is refused with the list of
settings COSMOS takes. The settings, by the way the link runs:

| Setting | Values | Default | Used when |
|---|---|---|---|
| `system` | our own system number; the machines must know it | none, always give it | always |
| `link` | `hdlc` or `ethernet` | `hdlc` | always |
| `hdlc_mode` | `tcp_client` (dial the line), `tcp_server` (wait for the line), `serial` | `tcp_client` | `link=hdlc` |
| `hdlc_host`, `hdlc_port` | the computer and TCP port of the machine's HDLC line | `127.0.0.1`, `10364` | `tcp_client` (`tcp_server` uses the port only) |
| `serial_port`, `serial_speed` | a serial port of this computer, cabled to the line | the first port | `serial` |
| `ethernet_mode` | `tcp_connect` (dial a hub), `tcp_listen` (wait for one peer), `udp` (multicast), `adapter` (a network card, through Npcap) | `tcp_connect` | `link=ethernet` |
| `ethernet_host`, `ethernet_port` | the hub to dial, or the port to wait on | `127.0.0.1`, `5010` | `tcp_connect`, `tcp_listen` |
| `udp_group`, `udp_port` | the multicast network | `239.3.9.4`, `3094` | `udp` |
| `ethernet_adapter` | the network card | the first card | `adapter` |
| `peer_system` | the system number of the nearest machine | none | `link=ethernet` |

The link keeps a small state file (a message count per machine). `--state FOLDER` puts it in a
folder of your choosing; without it, RetroIO's default place is used,
`%LOCALAPPDATA%\RetroIO\cosmos\<system number>\`, which is also where the window keeps it. Two programs using the same
system number at the same time get each other's replies, so run one at a time.

```text
# HDLC over TCP, to the line a RetroCore machine listens on
retrocommander-cli ls cosmos:///D100 --link system=19999 --link link=hdlc --link hdlc_host=127.0.0.1 --link hdlc_port=10362

# Ethernet through a TCP hub (RetroServer runs one on port 5010), D100 being system 100
retrocommander-cli ls cosmos:///D100 --link system=19999 --link link=ethernet --link ethernet_mode=tcp_connect --link peer_system=100

# Ethernet over UDP multicast, on the default group and port
retrocommander-cli ls cosmos:///D100 --link system=19999 --link link=ethernet --link ethernet_mode=udp --link peer_system=100

# copy a file off the machine
retrocommander-cli copy-out cosmos:///D100/RONNY:TXT . --link system=19999 --link link=hdlc --link hdlc_port=10362
```

Those three ways of linking have been run against a real machine (D100). The serial port and the
network card have been used in other tools but not yet from RetroCommander.

Every setting is checked against RetroIO's description before anything is sent, and the message
names the setting. A command that only reads opens the source read-only. A password written in
the address can be seen by other programs on this computer while the command runs.

A disk driver may put a file somewhere you did not name or change its name. An ND (NDFS) disk
puts files under the SYSTEM user and writes `README.TXT` as `README:TXT`. `copy-in` always says
where the file landed.

## Options every command takes

| Option | What it does |
|---|---|
| `--ro` | Opens the disk read-only. A command that changes the disk then fails. |
| `--as LAYOUT` | Opens the disk as a given machine's layout instead of detecting it: an id that `layouts DISK` lists for this disk, or one from `new --list`. Needed for a disk whose bytes are the same on several machines: an empty Kaypro 4 disk and an empty TIKI-100 400 KB disk are byte for byte the same. |
| `--partition N` | One partition of a partitioned hard disk, by the name its table gives it: a number from 0 on a PC disk, a letter on a BSD or Sun disk. |
| `--link KEY=VALUE` | A setting that a server kind shares between all its connections, such as the COSMOS link to a network of ND machines. Give one each time; a setting not given takes RetroIO's default. A wrong or missing one is refused with the list of settings the kind takes. The window's kept settings are never read or changed. |
| `--state FOLDER` | The folder for the small state file such a kind keeps (COSMOS keeps a message count per machine). Without it, RetroIO's default place (`%LOCALAPPDATA%\RetroIO\cosmos\<system number>\` for COSMOS), the window's too. |
| `--charset FILE` | A character ROM to draw names with, on disks whose driver can draw them (see dirart). |
| `--help`, `-h` | The command list. |

A command that only reads (`ls`, `info`, `copy-out`, `props`, `view`, `conversions`) opens the disk
read-only even without `--ro`, so it never holds a write lock another program might need.

## Commands

### version

Which build this is, in one line: the version, the commit it was built from and its branch,
"(uncommitted changes)" when the tree was not clean, and the build date and time. `--version`
does the same. Help, About in the window shows the same values.

```text
retrocommander-cli 0.1.0, commit d74769394dc8 on main, built 24.Nov.2026 01:38:20
```

### formats

```text
formats [--markdown]
```

Every disk format the drivers know: the machines, the file extensions, and whether each can be
written and made blank. `--markdown` prints the same as a Markdown table; the repository's README
holds that table, and a test fails when the two differ.

### new

```text
new --list [--machine MACHINE]
new FILE --disk DISK [--machine MACHINE] [--set NAME=VALUE]... [--unformatted]
```

`new --list` prints every blank disk the drivers describe, by machine, with each disk's options:

```text
PS> retrocommander-cli new --list --machine TIKI-100

TIKI-100
  tiki100-90k  90 KB floppy - 40 tracks, 1 side, single density  (92,160 bytes, .dsk)
  tiki100-200k  200 KB floppy - 40 tracks, 1 side, 10 x 512  (204,800 bytes, .dsk)
  tiki100-400k  400 KB floppy - 40 tracks, 2 sides, 10 x 512  (409,600 bytes, .dsk)
  tiki100-800k  800 KB floppy - 80 tracks, 2 sides, 10 x 512  (819,200 bytes, .dsk)
  tiki100-hd  8 MB hard disk  (8,388,608 bytes, .dsk)
```

`--disk` takes an id from that list, or with `--machine` a name, which may be cut short as long
as only one disk of that machine starts with it. A FILE without an extension gets the disk's own.

`--set NAME=VALUE` sets an option; each option is checked by the driver's own rule, and the
driver's message is printed when a value is refused. `--unformatted` writes zeros of the disk's
real size with no file system on it, for a machine or an emulator to format. An existing file is
never overwritten.

```text
PS> retrocommander-cli new game.d64 --disk cbm-d64 --set diskName=GAMES --set diskId=G1
created game.d64: Commodore 1541, D64 - 35 tracks, 170 KB

PS> retrocommander-cli new tiki.dsk --machine TIKI-100 --disk "400 KB"
created tiki.dsk: TIKI-100, 400 KB floppy - 40 tracks, 2 sides, 10 x 512
```

### ls

```text
ls DISK[:PATH] [-l]
```

Lists a folder. With `-l`: size, date and name. Folders end in `/`. The size is the one the disk's
directory records; a Commodore directory counts 254-byte blocks, so a 19-byte file is listed as
254. `copy-out` gives the real bytes.

On a UNIX disk (2.11BSD, SunOS) `-l` shows what `ls -l` shows there: the mode first, with the type
letter (`-` file, `d` folder, `c` character device, `b` block device, `l` symbolic link, `s` socket,
`p` named pipe) and the set-user-id, set-group-id and sticky bits (`s`, `S`, `t`, `T`); a device's
major and minor number in place of the size; a link's target after its name:

```text
crw-rw-rw-  1, 2     1996-02-29 22:56  null
-rwsr-xr-x  19,798   1996-01-28 07:22  passwd
lrwxrwxrwx  12       1996-02-13 04:16  sys -> /usr/src/sys
```

Which columns show comes from the disk's file system (RetroIO), not from a list in RetroCommander.

### info

```text
info DISK
```

What the disk is: format, label, size, geometry, what the driver can do, the driver's own details,
and the free space when the driver can count it. It is the same list the window's Disk Info shows. `info` opens the disk read-only, so
"Access" says read-only and "Write" says No for that opening.

### copy-in and copy-out

```text
copy-in FILE... DISK[:PATH] [--convert ID [--set NAME=VALUE]...]
copy-out DISK:FILE [FOLDER] [--convert ID [--set NAME=VALUE]...]
```

`copy-in` copies host files onto a disk; `copy-out` copies one file, or one folder with everything in
it, off a disk into a host folder (the current folder when none is given). Copying a folder, a file
that cannot be copied is reported and the rest goes on; the command then ends with an error. They use the window's copy code: the file's properties
go with it as described under [File properties and .xat files](#file-properties-and-xat-files).
`--convert` is described under [Copy conversions](#copy-conversions).

A GEOS file on a Commodore disk is copied out whole, as one `.CVT` file (the form of the GEOS program
CONVERT), and gets `.CVT` after its name. A `.CVT` file copied onto a Commodore disk becomes a GEOS
file again, without `.CVT` in its name; from disk to disk it stays one. `props` shows it as **GEOS file**.

A file name Windows does not allow (an ND name `README:TXT`) gets the window's safe form on the
host (`README.TXT`).

A Commodore disk can have two files with the same name. The program does not guess which one is meant:
it stops with an error that lists the path of each, such as `/NOTE{1}  /NOTE{2}`. Give that path in place
of the name:

```text
retrocommander-cli copy-out games.d64:/NOTE{2} out
```

This works in every command that takes a file. The number is the file's place in the disk's
directory. Put the path in quotes if your shell gives `{` and `}` a meaning of their own. The copy is
called `NOTE`, without the number.

### conversions

```text
conversions DISK
```

The conversions the disk's driver offers for copy-in and copy-out, with their options. A disk
that offers none says so, and its files are copied as they are.

### copy and move

```text
copy DISK:FILE DISK[:PATH]
move DISK:FILE DISK[:PATH]
```

Between two disks, or between two folders of one disk. `move` copies, then deletes the original.
Copying or moving a file into the folder it is already in is refused: the copy would land on the
file itself, and a move would then delete the only copy.

### mkdir, rm, rename

```text
mkdir DISK:PATH
rm DISK:FILE...
rename DISK:FILE NEWNAME
```

`rm` takes several files, all on one disk. It deletes a folder too, when the folder is empty. A disk whose format has no folders refuses `mkdir` with
the driver's message. Names must follow the disk's own rules; the driver refuses one that does not.

### partition

```text
partition list DISK
partition add DISK [--size MB] [--set NAME=VALUE]... [--unformatted]
partition set DISK NAME [--size MB] [--set NAME=VALUE]...
partition format DISK NAME [--set NAME=VALUE]...
partition remove DISK NAME
```

For a disk whose partitions RetroCommander can change; today that is an Amiga hard disk (`.hdf`)
with a Rigid Disk Block, an Atari ST hard disk (`.img`), a CMD hard disk (`.dhd`) and a Commodore
1581 floppy (`.d81`). `partition list` shows the partitions, the free room and the
settings that `--set` takes. `partition add` uses the first free piece that is large enough, or
fills the largest one without `--size`, and formats the new partition unless `--unformatted` is
given. A size is in MB, or in KB when that is typed behind it (`--size 120KB`); it is rounded down
to what the table can hold.

On a CMD hard disk the later partitions move down, with their files, when one is deleted or made
smaller. Do not stop the command while it says it is moving: the partition being moved can be damaged.

On an Atari ST disk NAME is the letter: C for the first partition on the disk, D for the next one.
When a partition is added before others or removed, the later ones get another letter and keep their
files; the command names them.

Another name or boot priority keeps the files. Another size or file system empties the partition,
and so do `format` and `remove`; the command then names what would be lost and stops, unless
`--yes` is given.

```text
retrocommander-cli new work.hdf --disk amiga-hd-rdb-custom --set sizeMegabytes=200
retrocommander-cli partition set work.hdf DH0 --size 50 --yes
retrocommander-cli partition add work.hdf --set deviceName=WORK --set diskName=Work
```

### layouts

The machines a disk may be from, as RetroIO's drivers see it, surest first: the id to give
`--as`, how sure (sure, likely, possible), the machine and layout name, and the reason. The last
line says whether the disk opens by itself or needs `--as`. A disk whose format has no such
choice says so.

```text
retrocommander-cli layouts shared.img
kaypro2               possible  Kaypro: Kaypro II ...
osborne1              possible  Osborne: Osborne 1 ...
More than one fits, or none is sure: give --as ID to choose.
```

After the list come the formats whose layout can be typed in, each setting with its id, its
allowed values and its default. Give them with `--layout KEY=VALUE`, once per setting; a setting
left out takes its default. When several formats take a typed-in layout, `--as FORMAT` names
one. The driver checks the disk with the values, and a refusal is its message:

```text
retrocommander-cli ls odd.img --layout sectors_per_track=10 --layout tracks=40 --layout directory_entries=64
```

The window asks the same question when such a disk is opened, and remembers the answer per image.

### props and setprop

```text
props DISK:FILE
setprop DISK:FILE KEY=VALUE [KEY=VALUE...]
```

`props` first prints what every file has: name, location, size and date. Then it lists every
property the disk keeps for the file in three columns: the name, the key, and the value. A `*` before the name means the property can be changed. On a disk image, all of this
comes from RetroIO's description of each property, so the program knows no format of its own:
- a flag reads `yes` or `no`;
- a choice reads by its label;
- a password reads `(set)` or `(none)`, and is never printed.

`setprop` changes properties in place, without rewriting the file. KEY is the key column of
`props`. A value is in the same form RetroIO uses everywhere: `true` or `false` for a flag, one of
the listed values for a choice, `yyyy-MM-ddTHH:mm:ss` for a date. Each value is checked against
the property's description first. If any change is refused, nothing is changed, and the message
names the property. Afterwards the program reads the disk back and prints what it now holds.

```text
retrocommander-cli setprop game.d64:HELLO cbm.locked=true
Locked (cbm.locked) = yes
```

`setprop` works on disk images only. A folder on this computer is not described by RetroIO yet.

### view

```text
view DISK:FILE [--text | --hex]
```

Shows a file. Plain text (printable characters, tabs and line ends) is shown as text; anything
else as hex with offsets, so a binary file never sends control codes to the terminal. `--text` and
`--hex` force one or the other. The bytes are shown as stored; to see a format's text as host text,
use `copy-out --convert`.

### dirart

```text
dirart list DISK
dirart add DISK POSITION NAME
dirart name DISK INDEX NAME
dirart header DISK NAME ID
```

Directory art: directory names, separator lines and the disk name and id as the raw bytes the disk
stores. A Commodore listing can draw a picture this way, with graphic characters in the names of
separator entries that hold no data.

Only disks whose driver offers raw directory names take it (today the Commodore disks); any other
disk is refused with that said. The driver gives the name length, the pad byte, the character set
and what a separator is, and `dirart list` prints them first.

- `list` prints the disk name and id, then every entry: its place, type, blocks, the name as hex,
  and the name as ASCII with anything outside 20h to 7Eh shown as a dot.
- `add` puts a separator line at POSITION (0 is the top); the entries from there move down one.
- `name` writes the name bytes of the entry at INDEX, file or separator.
- `header` writes the disk name and the disk id.

NAME and ID are hex bytes, with or without spaces (`"B0 C0 A0"`, `B0C0A0`), or `text:WORDS`,
turned into bytes by the disk's own rule for file names (on a Commodore disk `text:hello` and
`text:HELLO` are both 48 45 4C 4C 4F, as a C64 stores the name when it is typed). A shorter name is padded with the pad byte; a longer one is refused.

```powershell
retrocommander-cli new art.d64 --disk cbm-d64
retrocommander-cli dirart add art.d64 0 "B0 C0 C0 C0 C0 AE"
retrocommander-cli dirart add art.d64 1 "text:  MY GAMES"
retrocommander-cli dirart header art.d64 text:GAMES text:G1
retrocommander-cli dirart list art.d64
```

#### Drawing names as the machine does

With a character ROM file named, `ls` (on the top folder) and `dirart list` draw every name, and the
disk name and id, pixel for pixel from that ROM, in Unicode braille dots: one 8 by 8 character is 4
columns and 2 lines, so a 16-byte name is 64 columns wide.

```powershell
retrocommander-cli ls art.d64 --charset roms\characters.901225-01.bin
$env:RETROCOMMANDER_CHARSET = 'roms\characters.901225-01.bin'
retrocommander-cli dirart list art.d64 --lower
```

- `--charset FILE` names the ROM; without it the environment variable `RETROCOMMANDER_CHARSET` is used.
  Without either, names are shown as hex and ASCII as before.
- `--lower` draws in the ROM's second character set (on a Commodore disk: lower and upper case).
- RetroCommander ships no ROM. The driver says which ROM it expects and how big it is; a file of
  another size is refused with that description.
- Reversed characters are drawn from the ROM's own glyphs, never by flipping bits: in the C64 ROM the
  reversed `@` is not an exact flip of the plain one.
- Your terminal font needs the braille characters (U+2800 to U+28FF). Windows Terminal and WSL
  showed them on 2026-11-23.

The window has the same view: right-click a Commodore disk's panel and choose **Directory listing...**.
It draws the names at twice size with sharp pixels and remembers the ROM you choose there.

### convert

```text
convert IMAGE TARGET [--chs CYLINDERS,HEADS,SECTORS]
```

The window's Convert disk image. A fixed VHD becomes a raw image (the same disk bytes without the
512-byte VHD footer); a raw image becomes a fixed VHD (the bytes plus the footer). The direction
comes from what the file holds, not its name. For a raw image the disk's shape is read from its
partition table or boot sector; when it has neither, give `--chs`. A new file is always written.

### assoc

```text
assoc list [--exe PATH]
assoc add EXT... [--exe PATH]
assoc remove EXT... [--exe PATH]
```

Windows only. Links disk image file types to the RetroCommander window program, as Settings in the
window does, for this Windows user (no administrator rights needed). The program is
`RetroCommander.exe` beside this tool, or the one `--exe` names. Only types the drivers know can be
linked. Windows 10 and 11 may still ask which program to use the first time a file is opened; that
choice belongs to Windows.

## File properties and .xat files

Many disks keep more about a file than its name, size and dates: an ND file has an owner and
access bits, a Commodore file has a file type. A Windows folder cannot hold those, so:

- copying a file **off** a disk into a host folder writes `NAME.EXT.xat` beside it (`GAME.PRG` gets `GAME.PRG.xat`), holding the file's
  properties;
- copying a file **onto** a disk reads `NAME.EXT.xat` beside it, if there is one (or, from an older copy, `NAME.xat` without the extension; when both are there `NAME.EXT.xat` is used), and the target disk
  gets those properties back;
- a `.xat` file is not copied onto a disk as a file of its own; it is used for the file beside it.

Whether a `.xat` is written, and what is in it, is decided only by the disk's driver: a driver that
declares its files carry properties gets them kept, and only the ones it names. A driver that
declares nothing gets no `.xat`. The window does exactly the same.

A copy between two disks of the same kind keeps every property; between different kinds, only
what the target understands.

What each filesystem puts in a `.xat`, and what was seen coming back when a file and its `.xat`
(with one value changed by hand) were copied onto a disk of the same kind. `props DISK:FILE` lists
the same properties, with a `*` on the ones that can be changed.

| Filesystem | Kept in the `.xat` | Seen coming back onto a disk |
|---|---|---|
| ND (NDFS) | 25 properties: name, type, owner, access (as the raw word `ndfs.access_bits` and as text `ndfs.access_string`), file kind, versions, reservation, open counts, created, last read and last written dates, pages, length | access; created and last written dates |
| CP/M | user area, read-only, system, archived, password mode, password | read-only. The user area comes from the folder the file is copied into (`USER3`), not from the `.xat` |
| Commodore (D64, D71, D81, CMD hard disk DHD) | file type, locked, record length of a REL file, GEOS file or not | file type, locked, record length |
| Amiga (ADF) | comment, date changed, the protection flags (read, write, execute, delete, archive, pure, script, hold and the bits for group and others), user and group number | comment, date changed, script, delete, user number |
| PC (FAT) | read-only, hidden, system, archive | hidden |
| DragonDOS | write-protected | write-protected |
| Color Computer (DECB) | file type, ASCII | ASCII |
| OS-9 | attributes, owner, access | owner |
| UNIX V7, Berkeley FFS | type, mode (as `ls -l` writes it, `-rwsr-xr-x`), links, owner, group; for a device its major and minor number (`1, 2`), for a symbolic link its target | — these disks are read-only here |

T64, PRG/P00, CRT and TAP files keep no properties, so they get no `.xat`.

**One catch on ND:** the `.xat` holds the access both as the raw word and as text. When both are
there, the raw word is used. To change the access by hand, change `ndfs.access_string` and delete
the `ndfs.access_bits` line.

A Commodore file copied off a disk gets, for example:

```json
{
  "cbm.file_type": "PRG",
  "cbm.locked": false
}
```

## Copy conversions

A disk driver may offer conversions for copying text: a SINTRAN text file has the ND parity bit
in bit 7, a CP/M text file ends at a Ctrl-Z (1Ah) and is padded with more of them, a Commodore
text file is PETSCII. `conversions DISK` lists what a disk offers, and `--convert ID` uses one:

```text
PS> retrocommander-cli conversions sys.img
sintran-text  SINTRAN text  (copy-in and copy-out, the usual one for text)
    Copy out clears bit 7, the ND parity bit. Copy in writes seven-bit text, with bit 7 clear or with ND even parity, and refuses a byte above 7Fh.
      --set parity=...  Bit 7 on copy in [one of: clear | even parity, default clear]
      --set hostLineEnds=...  Line ends on the host [one of: CR LF | LF, default CR LF]
```

The conversions, their names, options and rules all come from the driver. A byte with no meaning
in the target (a colour code in PETSCII text, a byte above 7Fh for SINTRAN) stops the copy with the
driver's message naming the byte and where it is; nothing is guessed. Without `--convert` the bytes
are copied as they are.

## Examples by format

The ids below are the ones `new --list` printed on 2026-11-23. Run `new --list` for what your build
has.

**Commodore 1541 (D64)**

```powershell
retrocommander-cli new game.d64 --disk cbm-d64 --set diskName=GAMES --set diskId=G1
retrocommander-cli copy-in prog.prg game.d64
retrocommander-cli conversions game.d64
retrocommander-cli copy-in notes.txt game.d64 --convert petscii-text
retrocommander-cli ls game.d64 -l
```

**TIKI-100 (CP/M)**

An empty TIKI-100 400 KB disk is byte for byte an empty Kaypro 4 disk, so name the layout with
`--as` until the disk holds files:

```powershell
retrocommander-cli new tiki.dsk --machine TIKI-100 --disk "400 KB"
retrocommander-cli copy-in readme.txt tiki.dsk --as tiki100-400k --convert cpm-text
retrocommander-cli copy-out tiki.dsk:README.TXT out --as tiki100-400k --convert cpm-text
```

**Norsk Data (NDFS)**

```powershell
retrocommander-cli new sys.img --disk ndfs-floppy-360k
retrocommander-cli copy-in readme.txt sys.img --convert sintran-text --set "parity=even parity"
retrocommander-cli ls sys.img:/SYSTEM -l
```

The file lands as `/SYSTEM/README:TXT`. Its date is shown 30 years back (2026 as 1996): the ND date
word holds years 1950 to 2013 only, and a later date is moved back in steps of 30 years until it
fits.

**PC (FAT)**

```powershell
retrocommander-cli new boot.img --disk pc-1440k
retrocommander-cli mkdir boot.img:/BIN
retrocommander-cli copy-in tool.com boot.img:/BIN
```

**A raw hard disk to a VHD and back**

```powershell
retrocommander-cli convert disk.img disk.vhd
retrocommander-cli convert old.img old.vhd --chs 615,4,17
retrocommander-cli convert disk.vhd disk-again.img
```

## Scripts and the prompt

`script FILE` runs commands from a file, one per line, written as at the prompt. Blank lines and
lines starting with `#` are skipped. Double quotes keep a word with spaces together. The first
command that fails stops the script; its exit code is the script's, and the line is named:

```text
# make a disk and put two files on it
new "My Games.d64" --disk cbm-d64 --set diskName=GAMES
copy-in prog.prg "My Games.d64"
copy-in notes.txt "My Games.d64" --convert petscii-text
ls "My Games.d64" -l
```

With no command the tool opens a prompt, `rc> `. A command that fails is reported and the prompt
goes on. `exit`, `quit` or the end of the input ends it.

## Exit codes and messages

| Code | Meaning |
|---|---|
| 0 | Done. |
| 1 | The command could not be done: a missing file, a full disk, a name the disk refuses. |
| 2 | The command line was wrong: an unknown command or option, a missing argument, an option value the driver refuses. |

Errors go to the error output, one line starting with `error: `. Messages from a driver are passed
on as the driver wrote them. Some real ones:

```text
error: Disk ID: must be exactly 2 characters
error: no file 'NOPE' on the disk
error: no such disk image: nothere.d64
error: this disk has no conversion 'cpm-text'; see: conversions DISK
error: Bit 7 on copy in: not one of the choices
error: this command changes the disk, and --ro was given
```

## For a program or an AI agent

- Check the exit code, not the text: 0, 1 or 2 as above.
- A successful copy prints one line: `copied SOURCE -> WHERE (N bytes)`. WHERE is where the file
  really landed, which may differ from what was asked (an ND disk adds a user folder and changes the
  name). Read it from that line before using the file again.
- Ask the tool for format facts rather than assuming them: `new --list` for disks and options,
  `conversions DISK` for conversions, `formats` for what can be written.
- Use `--as LAYOUT` for a disk made with `new` until it holds files.
- Put a series of steps in a `script` file: it stops at the first failure and names the line.
- Nothing asks a question; no command waits for input except the prompt.

## Not done yet

- **Known defects** are in `src/BUGS.md`.
