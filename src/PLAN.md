# Plan

**Next:** wait for RetroIO's proposed shape for "something with files in it" (disk images and file
servers alike), then rebuild the mount window on it.

## Outstanding

The rule (Ronny, 2026-11-29): RetroCommander hard-codes nothing RetroIO knows. Formats, servers,
options and file properties come from RetroIO metadata; when that is not enough, RetroIO gets more.
The RetroIO session builds the RetroIO side and says when each part is pushed.

- **Mount window built from RetroIO.** Today it has a fixed list of 11 entries, an NDFS-only
  information panel, partition handling for one kind of disk, and the address built by hand. Its
  FTP, FTPS, SFTP and TNFS entries never connected: any `scheme://` address is opened as a disk image
  file on this computer (`VolumeProviderFactory.CreatePanelAsync`). Rebuild it on RetroIO's one shape
  for disk images and servers, with the format, server and option lists from RetroIO.
- **File servers:** FTP, FTPS, SFTP (the server key and "trust the first time" as options),
  TNFS, Econet, and the COSMOS file server over XMSG, each from RetroIO's list of server kinds.
  Not Azure (Ronny, 2026-11-29). COSMOS is tried on a real machine before it counts as done.
- **Choosing the machine of a disk** when detection finds several layouts or none (CP/M first):
  RetroIO lists the layouts that fit and the options for typing one in; RetroCommander shows the
  list and remembers the choice per image.
- **Properties view and editor built from RetroIO's property descriptions:** label, kind, allowed
  values, whether it can be changed; changes go through RetroIO's one general call. Replaces the
  NDFS-only access box. CP/M passwords come in this way, not by name.
- **.xat side files** stay the rule for every copy in or out of a format whose files carry
  properties of their own.
- B4 in `BUGS.md`: the suspected cause (a whole blank disk made in memory) is removed and measured;
  open until the original failure is understood.

## Not planned

- Dynamic and differencing VHD, VHDX, and other emulators' own disk formats.
- The naming rules in `.editorconfig` are warnings and suggestions that `dotnet format` does not
  rewrite. Renames are a separate decision.
- About 50 made-up drive-letter strings in tests stay. `eng/check-paths.ps1` guards the real ones.
- `VolumeProviderFactory` takes a cache manager and keeps it, but no code path asks it for a file yet.
  Hooking the cache into remote mounts is new work, not a leftover.
