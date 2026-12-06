# Plan

**Next:** B4 and B6 - catch each with its message in repeated full runs (B6's test now keeps the reason).

## Order (Ronny, 2026-12-05: Mac keychain to the bottom)

1. **B4 and B6** - repeated full test runs with every log kept, to catch each failure with its
   message - needs nobody.
2. **B10: a copy out of a disk image failed once** with its new file held by another process
   (BUGS.md B10) - needs Ronny's decision on the fix.
3. **B9: D100 stopped bringing up any link** until restarted (BUGS.md B9) - watch for it; capture
   line 2 if it happens again.
4. **COSMOS over a serial cable and on a network adapter, tested in RetroCommander** - Ronny
   (2026-12-06): tested earlier in other tools, not in RetroCommander; later, needs the cable and an
   ND machine on the adapter.
5. **Folder properties editor** - waits for RetroIO.
6. **Mac keychain test** - needs a Mac; low priority.

D100 is `F:\RC\RonnyTest\HDLC1\RetroCore.exe` (it reads RetroCore.ini there); start it there when it
is not running.

## Outstanding

- **A safe place for a kept password, Mac (Ronny, 2026-11-30; low priority 2026-12-05):** the Mac
  keychain is written (`MacKeychainStore`, through Security.framework) but has never run on a Mac.
  To do: run the explicit test `TheMacKeychain_KeepsReadsAndRemovesASecret` on a Mac.

The rule (Ronny, 2026-11-29): RetroCommander hard-codes nothing RetroIO knows. Formats, servers,
options and file properties come from RetroIO metadata; when that is not enough, RetroIO gets more.
The RetroIO session builds the RetroIO side and says when each part is pushed.

- Servers proved: FTP, FTPS and SFTP against the Linux test machine as test1 (`FtpServerTests`,
  `SftpServerTests`, explicit); TNFS and Econet against RetroIO's own servers; Econet against Acorn's
  Level 3 file server 1.25 in BeebEm (`EconetLevel3Tests`, explicit, 2026-11-30).
- **COSMOS, what is proved:** the Open window, the shared link settings and the per-machine login,
  against D100 as system 19999 (`CosmosD100Tests`, explicit): over its HDLC line 2 (TCP 10362;
  line 1 on 10364 is for another use, Ronny 2026-11-30), and over Ethernet on TCP through the hub on
  127.0.0.1:5010 that D100's Ethernet card dials (RetroServer runs it; 2026-12-05, list, write, read
  and delete), and over Ethernet on UDP multicast with D100's card switched to `--net=udp` for the
  test (2026-12-05; the ini was put back to the TCP hub afterwards). An empty file reads as no bytes
  (RetroIO 9657cbc). A file kept in several versions lists each version as NAME:TYPE;N and each reads
  (`RCVER:DATA`, made on D100 for the test, 2026-12-05), version 2, never written and 0 pages on disc,
  as no bytes (RetroIO 0fcbbae; D100's SINTRAN error 18 is "No such page"). A refusal from the machine is an error
  line from the CLI, not a crash. The CLI takes the link with `--link KEY=VALUE` and opens a machine as
  `cosmos:///D100` (`CliLinkTests`). HDLC over a serial port and Ethernet straight on a network
  adapter (Npcap) are offered (RetroIO 3c5a045, cbc6a7c); not yet run from RetroCommander.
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
