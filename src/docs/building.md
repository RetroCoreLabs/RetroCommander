# Building RetroCommander

From the source code to a working program, and how the code fits together. Back to the [front page](https://github.com/RetroCoreLabs/RetroCommander#readme).

## Building from source

| # | Requirement | Needed for | How to check |
|---|---|---|---|
| P1 | The .NET SDK named in `src/global.json` | Everything | `dotnet --info` |
| P2 | The RetroIO and RetroFrame packages in a `localfeed` folder beside this repository: see [CONTRIBUTING](https://github.com/RetroCoreLabs/RetroCommander/blob/main/.github/CONTRIBUTING.md) | Restore - they are not on nuget.org yet | `dir ..\localfeed` |
| P3 | PowerShell 7+ | `build.ps1` only; `dotnet build` in `src` works without it | `$PSVersionTable.PSVersion` |

```powershell
# from the repository root
.\src\build.ps1
src\publish\win-x64\RetroCommander.Desktop.exe
```

`build.ps1` builds, runs the tests and publishes each program as a single file: `RetroCommander.Desktop.exe`,
the window program, and `retrocommander.exe`, the command-line program. The GitHub build packs RetroIO
itself, so it needs no local folder.

## The two programs

| Application | What it is | README |
|---|---|---|
| `RetroCommander` | The file manager | [README](../RetroCommander.Desktop/README.md) |
| `retrocommander` | The same work from a command line or a script: list, copy in and out, new disks, conversions, directory art | [README](../RetroCommander.Cli/README.md) |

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

Every driver RetroIO has is reachable from the two panes.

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
`RETROIO_TEST_IMAGES` names. The images do not come with the code; without them the tests are skipped. The pictures of [the
tour](tour.md) are made by `src/eng/make-showcase-pictures.ps1`: it runs the explicit tests `ShowcaseScreenshots` and
`ShowcaseTours` without a screen and turns their frames into GIFs with ffmpeg. The tours open the disk images in the
`showcase` folder inside it. `src/eng/make_front_page_pictures.py` makes the pictures of the front page from the
`FrontPage` tests.

The tests that need a real server (FTP and SFTP on a Linux machine, Econet's Level 3 server in an emulator,
COSMOS against a SINTRAN machine run by RetroCore) are marked explicit: they run only when asked for by name, and
when asked for and the server is not there, they fail rather than skip.

The **drivers** are tested in RetroIO, against real disk images — `src/RetroIO.Storage.Formats/tests`. A format bug
found here belongs there as a test, because a driver fixed only in the file manager is a driver still broken for
the servers.

## Conventions

- `python src/eng/check-docs.py` checks every link and diagram here.
- `pwsh src/eng/check-paths.ps1` finds paths that are only right on one computer.
