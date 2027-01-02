# RetroCommander

**A file manager for vintage disk images.** One window, two panes, and every format RetroIO can
read - D64, NDFS, DragonDOS, FAT, UNIX V7, FFS and the rest - alongside ordinary directories and
remote shares. A D64, a TNFS share and a folder on your disk are all just volumes, so copying
between them is one operation. File properties a folder on your PC cannot hold are kept in a
`.xat` side file beside the copy rather than dropped.

This site is the reference for the code, generated from its XML documentation. The source, issues
and releases are on [GitHub](https://github.com/RetroCoreLabs/RetroCommander).

## The projects

The API reference covers the first two; the command-line tool is described in its
[README](https://github.com/RetroCoreLabs/RetroCommander/blob/main/src/RetroCommander.Cli/README.md).

| Project | What it is |
|---|---|
| `RetroCommander.Core` | The library: volumes and panels, mounting by URN, file operations between filesystems, property mapping, caching and logging. |
| `RetroCommander` (`RetroCommander.Desktop`) | The Avalonia application: the two-pane window, dialogs, sidebar and themes. |
| `retrocommander` (`RetroCommander.Cli`) | The same work from a command line or a script. |

## A short example

Set up the core and open a volume as a panel. Taken from `CoreDemo` in `RetroCommander.Core`:

```csharp
var cacheManager = new FileSystemCacheManager(new CacheConfiguration());
var driverFactory = new DriverFactory();
var factory = new VolumeProviderFactory(null, driverFactory, cacheManager, logger);

// A disk image is opened by URN: the scheme names the filesystem, the rest is the path.
var panel = await factory.CreatePanelAsync("ndfs://" + imagePath.Replace("\\", "/"));
Console.WriteLine($"{panel.DisplayName} ({panel.FileSystemType}), read-only: {panel.IsReadOnly}");
```

## Where to go next

- [Overview](https://github.com/RetroCoreLabs/RetroCommander/blob/main/README.md) - what it does, and the way from the download to
  the first copied file.
- [The tour](../docs/tour.md) - a short recording for each kind of disk and server.
- [Disk and file formats](../docs/formats.md) - what it opens, and what it can write.
- [The window program](../RetroCommander.Desktop/README.md) - the windows and dialogs, connecting to a server, opening a
  disk image from Explorer, and copying between filesystems that do not agree.
- [Building RetroCommander](../docs/building.md) - from the source code to a working program.
- [API reference](api/index.md) - every namespace, type and member.
- [The repository](https://github.com/RetroCoreLabs/RetroCommander) - source, releases and the
  README.
