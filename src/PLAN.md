# Plan

**Next:** the machine choice for a disk image (RetroIO step 3, choosing a layout), then COSMOS.

## Outstanding

The rule (Ronny, 2026-11-29): RetroCommander hard-codes nothing RetroIO knows. Formats, servers,
options and file properties come from RetroIO metadata; when that is not enough, RetroIO gets more.
The RetroIO session builds the RetroIO side and says when each part is pushed.

- **File servers still to prove:** FTP, FTPS and SFTP open through RetroIO's kinds in the Open
  window and the CLI, but neither RetroIO nor RetroCommander has tried them against a real server
  (none on this computer). TNFS is tested against RetroIO's own server. Econet is read-only in
  RetroIO for now.
- **COSMOS file server over XMSG:** comes as a RetroIO kind (RetroIO step 4) and then appears in
  the Open window by itself; tried on a real D100 before it counts as done. Not Azure (Ronny,
  2026-11-29).
- **Servers in the sidebar and saved connections:** an opened server is not added to the sidebar's
  Mounts or remembered; the sidebar reopens by address through the old image path, which does not
  know servers.
- B5 in `BUGS.md`: a replaced panel is never closed, so images stay locked and servers connected.
- **Choosing the machine of a disk** when detection finds several layouts or none (CP/M first):
  RetroIO lists the layouts that fit and the options for typing one in; RetroCommander shows the
  list and remembers the choice per image.
- **Properties of a folder on this computer** are still listed as the panel gives them, with no
  editor, until RetroIO makes the local folder a file source.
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
