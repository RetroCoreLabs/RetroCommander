# RetroCommander — the file manager

![RetroCommander with a Commodore 64 disk image in the left pane, ten programs listed with their sizes, and a folder of disk images in the right pane; dark theme.](../docs/images/c64-dark.png)

## What it is

An Avalonia desktop file manager for **vintage disk images and retro filesystems**. Mount a D64, an NDFS system
pack, a DragonDOS VDK, a FAT floppy, a UNIX V7 partition, a TNFS share or an ordinary directory — all in one
namespace — and work with them the way you would work with folders.

## Why you need it

Because the alternative is a different command-line tool per format, and none at all for several of them.

The thing it does that nothing else here does is **copy between formats**. Getting a file from an NDFS pack onto a
FAT floppy image means reading one layout and writing another, and deciding what happens to the file properties the
destination cannot hold. Onto another disk, the target keeps the properties it understands; into a folder on your
PC, they go into a `.xat` JSON side file beside the copy, and come back when the file is copied onto a disk again
(see [File properties and .xat files](../RetroCommander.Cli/README.md#file-properties-and-xat-files)).

It is also where NDFS gets a face. Creating an image, inspecting users and quotas, reading the disc information —
all of that exists as library calls and as `ndfs-analyzer`, but seeing a user's quota in a window is how you notice
it is wrong.

## What you can use it for

- **Browsing and extracting** from any format RetroIO reads.
- **Copying between formats**, with file properties kept in a `.xat` side file when the copy goes into a folder.
- **Creating blank images** — every format marked **New disk** in the
  [Disk and file formats](../docs/formats.md#disk-and-file-formats) table — that are
  formatted, not merely zeroed.
- Inspecting an NDFS pack: disc information, users, quotas.
- Viewing and editing a file in place.
- Opening a **file server** (FTP, FTPS, SFTP, TNFS, Econet, or a network of ND machines over COSMOS) beside a
  local image; see "Connecting to a server" below.
- Reading and changing file properties, including the filesystem-specific ones. For a file on
  this computer: read-only, hidden, and the created, last written and last read dates.

## Prerequisites

| # | Requirement | Why | How to check |
|---|---|---|---|
| P1 | .NET SDK as pinned in `src/global.json`, or the published exe | To build or run | `dotnet --info` |
| P2 | **A desktop session** (Windows, Linux or macOS) | It opens windows | Not usable over a plain SSH session |
| P3 | The RetroIO and RetroFrame packages in the local feed | Only to build it; see [CONTRIBUTING](https://github.com/RetroCoreLabs/RetroCommander/blob/main/.github/CONTRIBUTING.md) | `dir ..\localfeed` |
| P4 | Disk images to open | Anything useful | Your own, or make a blank one with F2 |
| P5 | A copy of anything you will modify | It writes in place | Copy it to a scratch directory first |
| P6 | A server to connect to | Only for the servers | Optional; see "Connecting to a server" |

> **Work on copies.** Editing a file, writing to an image, or repairing one changes the image you opened.

## The windows and dialogs

| Window / dialog | What it does |
|---|---|
| **Main** | A menu, the side panel (open with an edge to drag, narrow strip or hidden), two panes with their own path, Back, Up and Refresh, the F1-F10 key row, and a bottom row with the status, the mounts, the MCP server and the version. Errors are in a red strip at the top until dismissed. A pane showing a UNIX disk (2.11BSD, SunOS) gets a Mode column as `ls -l` shows it (`-rwsr-xr-x`, `crw-rw-rw-`), a device's major and minor number in the Size column, and a link's target after its name (`sys -> /usr/src/sys`); the disk's file system decides these columns |
| **Open** (F9, or Mounts menu "Mount...") | Open a file server, a folder on this computer or a disk image into the active pane; see "Connecting to a server" |
| **New Image** | Create a blank image |
| **Create NDFS Image** | A blank NDFS pack, with initial users |
| **Create PC Image** | A blank FAT floppy or hard disk |
| **Convert Disk Image** | A PC hard disk from raw (`.img`, `.hdd`) to fixed VHD (`.vhd`) or back, always into a new file. File menu "Convert disk image...", or right-click an image: "Convert to .vhd..." / "Convert to .img...". For a VHD the disk shape is read from the partition table or boot sector and can be changed |
| **Partitions** | The partitions of a disk and the free room, as a bar and a list. Add, delete and format partitions, and change name, size, file system and boot settings. File menu "Partitions...", or right-click in the pane; shown for a disk whose partition table can be changed (today an Amiga `.hdf` with a partition table, a CMD hard disk, `.dhd`, and a 1581 floppy, `.d81`). Nothing on the disk changes before Write, which asks first when files would be lost |
| **Disk Info** | Volume information for any mounted volume |
| **NDFS Disk Info** | The NDFS-specific view |
| **NDFS User Info** | Users, quotas and usage on an NDFS pack |
| **NDFS Info** | NDFS details for a file or volume |
| **Properties** | File properties, including filesystem-specific ones; the ones that can change are edited there |
| **File Viewer** | Look inside a file |
| **Edit File** | Change it |
| **Name not allowed** | Copying into a folder on this computer a file whose name the system does not allow (a Commodore name with PETSCII graphics, which reads as `?`; a `*` or `/`; on Windows also a name ending in a space or dot, or a device name such as `CON`). It says why and offers the name with each bad character turned into `_`; type another name, or Cancel to skip that file |
| **Settings** | A tab beside the files, with its sections on the left; the last one, About, shows the version. The theme and the viewer font size apply at once; everything else is written by Save, and leaving with unsaved changes asks first |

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
[File properties and .xat files](../RetroCommander.Cli/README.md#file-properties-and-xat-files).

## Connecting to a server

Press **F9** (or Mounts menu, "Mount...") to get the Open window. It opens what you choose into the active pane.

1. **Pick the kind** in the list: a folder on this computer, FTP, FTPS, SFTP, TNFS, Econet, COSMOS, or a disk
   image file (the last entry). The list, the text under it and every setting below come from RetroIO, so a kind
   RetroIO adds shows up here with no change to RetroCommander.
2. **Fill in its settings**: host, port, user, password, the folder to show as the top, and anything else that
   kind has. Settings that only matter for one choice appear when that choice is made.
3. **Open.** The settings are checked first; then RetroCommander connects. A wrong host or password is shown in
   the window, which stays open so you can correct it.

**Saving a connection.** Type a name under "Save as" before you press Open. The connection then appears under
"Saved:" at the top of the Open window and in the side panel, and choosing it fills in everything again.
"Remove" forgets it. The saved list is `connections.json` in the RetroCommander settings folder
(`%APPDATA%\RetroCommander` on Windows).

**Keeping the password.** Leave "Keep the password" off and you are asked for it at every connect. Turn it on
and the password is kept:

- in the computer's own password store when there is one: the Windows Credential Manager, or the keyring on Linux
  (libsecret); the saved list holds only a key to it;
- otherwise, encrypted in the settings folder with a key kept beside it. The window says so: anyone who can read
  your files there can get the password back. A Mac keychain store is written but has not been run on a Mac yet.

**Settings a kind shares between all its connections.** Some kinds have settings that belong to the kind rather
than to one server. COSMOS is one: the link to the ND network (our system number, HDLC or Ethernet, the line or
hub to use). For such a kind the Open window shows an extra button, named by RetroIO; it opens a settings window,
and Save keeps the values in `shared-settings.json` in the settings folder. RetroIO checks them first and a
refusal is shown with nothing kept. The settings themselves are listed in the command line's README, under
"COSMOS".

**Where COSMOS keeps its state.** The COSMOS link keeps two small files: the link's seed and its message
count. The window uses RetroIO's place for them, `%LOCALAPPDATA%\RetroIO\cosmos\<system number>\`, and has
no setting for another folder. The command line uses the same place unless `--state FOLDER` is given, so the
window and the command line share the count when both use the same system number. Run one of them at a time
on one system number: two programs on the same number get each other's replies.

**Logging in as another user for one folder.** Where a server keeps a login per part of its tree (COSMOS keeps
one per machine), right-click in the pane and choose "Log in as...". When the server refuses a folder because of
the login, you are asked for a user and password, and the pane stays where it was.

**When the connection is lost.** The badge beside the pane's path says whether its server is connected, and the
button beside it connects or disconnects. When an operation fails because the link went, RetroCommander
connects again once with the same settings:

- something that only reads (a listing, opening a file to read) is then done again, and you see only a line in
  the log;
- something that changes the server (a write, a delete, a rename, a new folder) is not done again, because it may
  have arrived before the link went; it is reported as failed;
- if connecting again fails, the pane is marked disconnected and nothing is tried until you press the button.

A login given for one folder is given again after the reconnect. Every connect, refusal and error is in the log
window (Help menu, "Log").

**Servers tested from RetroCommander:** FTP, FTPS and SFTP against a Linux machine; TNFS and Econet against
RetroIO's own servers; Econet against Acorn's Level 3 file server in an emulator; COSMOS against a SINTRAN machine
(D100 in RetroCore) over HDLC, over Ethernet through a TCP hub, and over Ethernet on UDP. COSMOS over a serial
cable is not tested from RetroCommander yet, and straight on a network card only a little.

## The MCP server

While RetroCommander runs it is also an MCP server on `http://127.0.0.1:5722/mcp`, on this computer only. There is
nothing else to start, and several clients can be connected at once. If the port is taken, the program says so and
runs on without the server; it never picks another port. The bottom row shows whether it runs.

Point an MCP client that speaks HTTP at that address; it needs nothing else.

Each tool is one of the window's named commands, the same ones the menu, the buttons and the keys run. Read
`ui_state` first. A command that asks a question opens it on screen, and it must be answered with `ui_dialog_answer`;
no tool skips a question. Not reachable this way: the system's own file pickers, dragging, and sorting by a column.

## What it is built on

```mermaid
flowchart TB
    UI["RetroCommander windows"]
    VFS["RetroVFS + MountRegistry<br/>one namespace"]
    FACT["DriverFactory<br/>confidence-scored detection"]
    DRV["The format drivers<br/>(RetroIO.Storage.Formats)"]
    NDFS["RetroIO.Storage.Ndfs<br/>users, quotas, image creation"]
    PROV["Providers: native, TNFS,<br/>Econet, FTP, FTPS, SFTP, COSMOS"]
    CAPS["FileSystemCapabilities<br/>what the target can hold"]
    XAT["RetroIO FileCopy<br/>.xat side files"]

    UI --> VFS
    VFS --> FACT --> DRV
    VFS --> PROV
    UI --> NDFS
    UI --> CAPS --> XAT

    classDef app   fill:#2196F3,stroke:#1565C0,stroke-width:2px,color:#fff
    classDef core  fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef q     fill:#FFA726,stroke:#F57C00,stroke-width:2px,color:#000
    classDef sock  fill:#3F51B5,stroke:#283593,stroke-width:2px,color:#fff
    classDef ok    fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff

    class UI app
    class VFS,DRV,NDFS core
    class FACT,CAPS q
    class PROV sock
    class XAT ok
```

## Opening an unknown image

A PC hard disk with a partition table (MBR) opens in its first partition by default; the Mount
window lists the partitions and also offers the whole disk. Mount waits for the partition search
when pressed before it has finished.

```mermaid
flowchart TB
    FILE["You pick a file"]
    HINTS["DetectionHints:<br/>name, size, first bytes - read ONCE"]
    SCORE["Every driver scores it"]
    BEST{"A clear winner?"}
    PART{"A partition table?<br/>BSD, MBR, GPT, Sun VTOC"}
    PICK["You choose a partition"]
    MOUNT["Mounted, and listed"]
    ASKU["Unrecognised - offer an explicit<br/>filesystem (urn scheme)"]

    FILE --> HINTS --> SCORE --> BEST
    BEST -->|"yes"| PART
    BEST -->|"no"| ASKU
    PART -->|"yes"| PICK --> MOUNT
    PART -->|"no"| MOUNT

    classDef media fill:#9C27B0,stroke:#7B1FA2,stroke-width:2px,color:#fff
    classDef core  fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef q     fill:#FFA726,stroke:#F57C00,stroke-width:2px,color:#000
    classDef ok    fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff
    classDef bad   fill:#F44336,stroke:#C62828,stroke-width:2px,color:#fff

    class FILE media
    class HINTS,SCORE core
    class BEST,PART q
    class PICK,MOUNT ok
    class ASKU bad
```

Several of these formats are **headerless** — PRG has no signature at all — so detection is scored by confidence
rather than first-match, and "might be" is an honest answer a driver is allowed to give.

## Related

- `RetroIO.Storage.Core` ([README](https://github.com/RetroCoreLabs/RetroIO/blob/main/src/RetroIO.Storage.Core/README.md)) — the VFS, detection and
  capabilities.
- `RetroIO.Storage.Formats` ([README](https://github.com/RetroCoreLabs/RetroIO/blob/main/src/RetroIO.Storage.Formats/README.md)) — every format driver, and the
  table of what is supported.
- `RetroIO.Storage.Ndfs` ([README](https://github.com/RetroCoreLabs/RetroIO/blob/main/src/RetroIO.Storage.Ndfs/README.md)) — NDFS, including image creation.
- `ndfs-analyzer` ([README](https://github.com/RetroCoreLabs/RetroIO/blob/main/src/tools/RetroIO.Tools.NdfsAnalyzer/README.md)) — the command-line NDFS analysis
  and repair this app's NDFS windows sit beside.
- Tests: `src/tests/RetroCommander.Desktop.Tests`.
