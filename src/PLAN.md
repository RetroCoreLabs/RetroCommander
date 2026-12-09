# Plan

**Next:** B12 - when it fails again it names the process holding the file; B4 likewise waits for its message.

## Order (Ronny, 2026-12-05: Mac keychain to the bottom)

1. **B4 and B12** - not seen in the last 60 full runs (2026-12-07). B12 names who holds the file when it fails.
   B4 was not seen in 30 more full runs; it stays open until its message is caught.
2. **B9: D100 stopped bringing up any link** until restarted (BUGS.md B9) - watch for it; capture
   line 2 if it happens again.
3. **COSMOS over a serial cable and on a network adapter, tested in RetroCommander** - Ronny
   (2026-12-06): tested earlier in other tools, not in RetroCommander; later, needs the cable and an
   ND machine on the adapter.
   Serial, how (Ronny, 2026-12-07): two RC422Dev / HDLC gateway boards on USB serial ports with
   their HDLC lines wired to each other. RetroCommander opens one board's port (`--link
   hdlc_mode=serial serial_port=COMx`); the HDLC Gateway tool (HdlcGatewayTest repository) holds
   the other board in its TcpClient role and forwards its frames to HDLC line 2 of this session's own D100 copy (port 20662, see below). Both
   boards at 307200 bit/s (`BAUD`). Not yet run: whether a board passes RetroIO's frames on
   unchanged is still to be seen on the bench.
4. **Mac keychain test** - needs a Mac; low priority.

**D100 (Ronny, 2026-12-09): the real D100 is left alone.** Every live test runs on this repository's
own copy of D100, made as described in `D100-QUEUE.md` in the folder above this repository, on port
block 20600: HDLC line 2 (XMSG) 20662, HDLC line 1 20664, terminal 20610, console 20611, debugger
20600, with the hub line (Ethernet, 5010) commented out. The ports named above for earlier tests
(10362, 10364, 5010) are the real D100's and are history.

2026-12-09: the copy was made, booted like the real D100 and the COSMOS tests over HDLC line 2 passed
against it (`CosmosD100Tests` without the two Ethernet ones: 3 of 3 in 13 minutes; `CliLinkTests`
D100 tests: 2 of 2 in 5 minutes). They are slow because D100 sends its file list one entry at a time,
about four a second (seen in a capture of line 2). The copy was then stopped and deleted; make it again
for the next live test. The two Ethernet tests need a private hub port from the retroserver session.

COSMOS straight on a network card (RetroIO cbc6a7c) was run from RetroCommander the same day: the copy's
card on the ND-Loopback adapter (`device add ETH 0 --net=pcap:ND-Loopback`; `--net=select` stops at a
menu), RetroCommander on the same adapter as system 19999. 7 of 11 runs passed; the other 4 did not
start (BUGS.md B13, with RetroIO).

B9 retest: waits for a RetroIO package with the resend on T1 (RetroIO 266724cf). Ronny, 2026-12-09: no
RetroIO package until another session's uncommitted disc-image and compression work is committed; the
RetroIO session sends the stamp.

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
- **Properties of a file on this computer** are shown and changed through RetroIO's local folder source (read-only, hidden and the three dates; RetroIO de7de47, `HostPropertiesUiTests`).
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
