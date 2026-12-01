# Plan

**Next:** the Mac keychain test on a Mac; COSMOS serial and network-adapter links on a machine.

## Outstanding

- **A safe place for a kept password, Mac (Ronny, 2026-11-30):** the Mac keychain is written
  (`MacKeychainStore`, through Security.framework) but has never run on a Mac. To do: run the explicit
  test `TheMacKeychain_KeepsReadsAndRemovesASecret` on a Mac (Ronny: build now, test later).

The rule (Ronny, 2026-11-29): RetroCommander hard-codes nothing RetroIO knows. Formats, servers,
options and file properties come from RetroIO metadata; when that is not enough, RetroIO gets more.
The RetroIO session builds the RetroIO side and says when each part is pushed.

- Servers proved: FTP, FTPS and SFTP against the Linux test machine as test1 (`FtpServerTests`,
  `SftpServerTests`, explicit); TNFS and Econet against RetroIO's own servers; Econet against Acorn's
  Level 3 file server 1.25 in BeebEm (`EconetLevel3Tests`, explicit, 2026-11-30).
- **COSMOS, what is left:** works in the Open window, through the shared link settings and the
  per-machine login, and is proved against D100 over its HDLC line 2 (TCP 10362), as system 19999
  (`CosmosD100Tests`, explicit; about 4 minutes). D100's HDLC line 1 (TCP 10364) is set up for another use (Ronny,
  2026-11-30); line 2 is the one to use. HDLC over a serial port
  and Ethernet straight on a network adapter (Npcap) are offered in the Open window (RetroIO 3c5a045,
  cbc6a7c) but have never run against a machine: they need a serial cable to D100 and an ND machine
  on a network adapter; its Ethernet over UDP
  and TCP has never run against a machine. A file kept in several versions (NAME:TYPE;N) has not
  been read on a machine. The CLI has no way yet to give the shared link settings.
- **File transfer with ND machines lives here, not in RetroTerm (Ronny, 2026-12-01, relayed by the
  RetroTerm session):** RetroTerm will reach ND machines only by telnet to an XMSG-to-telnet bridge.
  Design study: `docs/XMSG-TERMINAL-AND-FILE-TRANSFER-DESIGN.md` in the RetroTerm repository,
  sections 4 and 5. Already here: a COSMOS server opens in a panel through `*FA-SERVER`
  (RetroIO's CosmosFileSource), proved on D100. Not here, despite the message saying so: Kermit and
  IBM (IND$FILE) transfer; XMODEM/ZMODEM later, maybe. What more is wanted, and when, is Ronny's call.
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
