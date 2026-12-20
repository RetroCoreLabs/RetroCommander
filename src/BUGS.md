# Open defects

Defects that are known and not yet fixed. A test that fails because of one of these stays red
and names it here; it is not skipped and not loosened.

## B4 - A blank-disk test failed once in a full run; cause not known

**Test:** `tests/RetroCommander.Core.Tests/BlankImageCatalogueTests.cs`,
`EveryLayout_CreatesAFileOfItsSize_ThatOpensAsThatLayout`.

**Seen:** 2026-11-23, once, when all three test projects ran together (the CLI tests had just
been added). The failure message was not kept. It passed when run alone, and in three more full
runs. Each test run uses its own folder, so nothing obvious is shared. Not known what failed. If it
fails again, keep the whole message and add it here.

**Lead, not proved:** in eight more full runs the same day this test passed every time, but run 7
failed a CLI test with `OutOfMemoryException` inside RetroIO `NdfsImageCreator.BuildImage`, which
makes a blank ND disk as one array of its full size (up to 601 MB, `ndfs-scsi-630m`). At that
moment the machine's commit charge was 137.7 GB of a 143.7 GB limit, nearly all other sessions'
processes. This test makes every blank disk, those big ones included, so the same failure fits it,
but its own message was never captured. The CLI test made every disk size for no reason and now
uses the smallest disk of each format; this test has to make every layout, so it stays as it is.
A real fix for the memory use is in RetroIO: `IBlankImageProvider.CreateBlank` returns the whole
disk as one array, where writing it to a stream would not need the 601 MB block at all.

**2026-11-29, the suspected cause is removed and measured:** RetroIO 3332d6c added the stream form,
and `BlankImageCatalogue.Create` now writes through it. The new test
`TheBiggestBlankDisk_IsWrittenWithoutHoldingItInMemory` measures the memory allocated while
`ndfs-scsi-630m` is written: with the old array code it was 630,099,616 bytes for a 630,001,664-byte
disk (the test fails), with the stream form it is under a quarter of the disk (the test passes).
The entry stays open because the original failure message was never captured, so it is not
proved that this was the failure; if the test fails again, keep the message and add it here.

**2026-12-06:** 10 more full runs with every log kept; not seen (another test failed once, B10, since fixed).

**2026-12-07:** 20 more full runs with every log kept, memory and disk space recorded per run
(commit 60-71 GB of 143.7 GB, C: 32-76 GB free); not seen. Two other tests failed once each (B11, fixed since; B12).
Then 60 more full runs the same day: not seen.

## B9 - D100 stopped bringing up any COSMOS link until it was restarted; cause not known

**Seen:** 2026-12-06 about 00:00, about 20 minutes after D100 was restarted on TCP. Every try, over
HDLC line 2 and over Ethernet through the TCP hub, ended `The COSMOS link did not come up within
30 s`, with the new RetroIO package and with the old one alike, and with saved state and without.
D100's console still answered and its ports were listening. Restarting D100 brought it back. Before
it stopped: many test and CLI runs from two sessions, both as system 19999; the other session
reports one of its runs failing with `Expected the reply to request 6 but got ReserveFileEntry 1`
while one of mine ran at the same moment (not checked here). What D100 was doing was not looked at. If it happens again,
capture the traffic on line 2 before restarting it.

**Seen again 2026-12-06 morning, line 2 captured:** D100 had been up since the restart after the first
time. Tries over line 2 failed the same way, with nobody else connected to port 10362. A loopback
capture of one try (tshark on port 10362) shows: the TCP connection opens; we send
`7e 01 3f 4e 1f 0c 18 7e` (address 1, SABM with the poll bit: "start the link") every 3 seconds, ten
times; D100's side of the TCP connection acknowledges each one but sends not a single HDLC byte back;
after 30 s we send `7e 01 53 4e 1f e2 b8 7e` (DISC with the poll bit) and close. So the TCP port in
RetroCore still takes the bytes, but nothing on D100 answers on the line any more. Whether SINTRAN's
HDLC driver stopped or RetroCore's HDLC card stopped passing frames to it is not known. Before it
stopped this time: one test session ran the CosmosD100 tests on the old and the new RetroIO package
(a refused read of RCVER:DATA;2 among them), and retroio tested on D100 live.

**Handed to RetroCore (Ronny, 2026-12-06):** the fault is inside D100 (SINTRAN or RetroCore's HDLC
card), so the RetroCore session (retrocore-0f) took it and keeps it in RetroCore's own bug list.
**If it happens again, do NOT restart D100:** capture line 2 as above, then tell the RetroCore
session first, so it can read the HDLC card's state through D100's debug port before the restart.

**Seen again 2026-12-09, over the real serial cable, on this repository's own D100 copy** (RetroCore.exe built
2026-12-08 23:17, RetroIO packages 0.1.0-local.20261207184500, which do not have RetroIO's resend on T1).
Path: RetroCommander on COM18 (Pico RC422Dev 0.2.0) -> real HDLC wire at 307200 bit/s -> ESP board on COM10
(HDLCGW 0.3.5) -> HDLC Gateway tool, pane A forwarding over TCP -> the copy's HDLC line 2 (port 20662).
From the tool's frame list: the link came up at 17:51:11.5 and requests and replies went both ways for
about 1.7 s. At 17:51:13.192 we sent I N(S)=3 N(R)=3 (40 bytes); at 17:51:13.222 D100 answered RR N(R)=3,
so it did not take frame 3. Our polls (RR with P) at 16.26, 19.28 and 22.30 got no answer, nor did the
link restarts (SABM) from 17:51:23 on, nor a second run at 17:52:22. The TCP connection stayed up. So the
serial path itself carries the frames; the stall is the one RetroIO's resend on T1 (266724cf) recovers
from, which this build does not have yet.
The copy's debugger (DAP, port 20600) took the connection but answered nothing, not even `initialize`,
so the HDLC card's state could not be read (Ronny chose to read it, then stop the copy). The copy was
then stopped by its PID.

## B12 - After a panel was removed, its disk image file was still held once

**Test:** `tests/RetroCommander.Core.Tests/NdfsPersistenceTests.cs`,
`PanelManager_RemovePanel_DisposesPanel_FlushesAndReleasesHandle`.

**Seen:** 2026-12-07, once in 20 full runs (run 12). The test removes an NDFS panel through
`PanelManager.RemovePanel` and then opens the image file with no sharing allowed. That open failed:

```text
System.IO.IOException : The process cannot access the file '...\Temp\rfs_ndfs_persist_<random>\persist.img' because it is being used by another process.
   at RetroCommander.Core.Tests.NdfsPersistenceTests.PanelManager_RemovePanel_DisposesPanel_FlushesAndReleasesHandle() NdfsPersistenceTests.cs:line 129
```

**What is known:** `RemovePanel` disposes the panel before it returns (PanelManager.cs). Windows
gives this message both when this process still has the file open and when another program has it
open (for example one that scans new files in %TEMP%). Which of the two it was is not known.

**2026-12-07, alone:** the same test run on its own 100 times (one test process each): 0 failures.
So far it has failed only inside a full run of the Core tests, where other tests run before it.

**Seen again 2026-12-07, run 9 of 20 (a later set of full runs):** the same message, on a build
without the holder report. The test now names the process(es) holding the file when it fails
(`FileHolders`, through Windows' Restart Manager; checked by `FileHoldersTests`).

**2026-12-07, later:** 40 more full runs with the holder report in the build (20 before and 20
after the report's retry fix): not seen. In one of them, while a test held a brand-new file in
%TEMP%, another process opened that file at the same moment (the report's own test saw the holder
list grow between two calls). That fits another program opening new files in %TEMP%, but it is not
shown to be what held persist.img.

**2026-12-07, evening:** 60 more full runs (20 on the second B11 fix, 40 on RetroFrame 89c3ab8):
not seen. B4 not seen in them either.

## B13 - COSMOS over a network card sometimes does not start after the session before it

**Test:** `tests/RetroCommander.Core.Tests/CosmosD100Tests.cs`,
`D100_OverEthernetOnANetworkAdapter_ListsWritesReadsDeletes` (explicit; needs Npcap, the ND-Loopback
adapter and this repository's own D100 copy with `device add ETH 0 --net=pcap:ND-Loopback`).

**Seen:** 2026-12-09, 4 of 11 runs against the copy (RetroIO packages 0.1.0-local.20261207184500):
`The COSMOS link did not come up within 30 s`, always at the start, never part-way. The other 7 runs
listed, wrote, read back and deleted a file (4 to 6 minutes each).

**What a capture of one failure shows (ND-Loopback, 15:13 to 15:24):** the run before it passed, but
D100 sent two last data frames (link sequence 3d and 3e) after the test process had ended; nobody
acknowledged them and D100 kept sending them. When the next run started the link, D100's first two data
frames on the new connection were those same two old frames, still at the old message count. Then
RetroCommander sent its reachability request (FFFF) and its first request at a fresh count. D100
acknowledged them at link level and never answered.

**Not known:** why D100 does not answer. Reading, not validated: the old session's unacknowledged
messages carried over to the new connection, and D100 does not take the fresh count after them. The
XMSG node and its Ethernet link belong to the retroserver session, so it was handed there with the capture (through the RetroIO session)
(2026-12-09).

**retroserver's decoding (2026-12-09; matches the frame groups seen here):** the fault is at the link
level, before XMSG. Our connection request and D100's own cross: D100 confirms ours as link 0693 and
asks for its own as link 0694 in the same millisecond. We confirm 0694 and send everything there; D100
acknowledges it but XMSG never answers, and it repeats its confirm for 0693, which we never answer,
then refuses with reason 0105. RetroIO's link layer takes a confirm only while reopening, and sends to
whichever link id arrived last. What a real ND machine does when two connection requests cross is not
known, so no fix is coded; it is in RetroIO's BUGS.md as needing the real specification (a capture of
two real machines starting at once, or the ENCOS link code). Not seen over HDLC line 2, which has run only 5 tests on the copy so far.

## B15 - A disk image stayed open after its window closed, in the showcase tours

**Seen:** 2026-12-20, once. In `ShowcaseTours.PcDos`, after the right pane failed to open the XT
hard disk (which the window could not open then: Mount was pressed before its partition search), the window was closed; the PC-DOS floppy image that had been open in the left
pane could still not be deleted 10 seconds later (`The process cannot access the file
'pc-dos-330.img' because it is being used by another process`). The next tours, which used the same
folder, then failed in their set-up.

**Not known:** whether this process or another program (a virus scanner reading new files in
%TEMP%) held the file - the holder was not recorded (`FileHolders` was not used there), and it has
not been seen again: each tour now has its own folder, and the XT disk is no longer opened.
Related to B12 only in the message.

## B16 - Econet sends from UDP port 50000 unless told otherwise, and Windows may refuse that port

**Seen:** 2026-12-20, GitHub build of commit 4ee7b32: `EconetServerTests.AServer_TellsFoldersFromSmallFiles_AndWorksInAPanel`
failed with `Cannot reach the Econet server 127.0.0.1: An attempt was made to access a socket in a way forbidden by its
access permissions`. The next two builds passed.

**What is known:** when no "local port" is set, RetroIO's Econet client binds UDP 50000
(`EconetClientConstants.DefaultClientPort`). Windows refuses a bind inside the port ranges it reserves (listed by
`netsh interface ipv4 show excludedportrange protocol=udp`; Hyper-V and WinNAT add ranges that change at each start)
with exactly that message: measured on this PC for 49200 and 50100, which are in such ranges. The test also failed
when 50000 was simply held by another program. Which ranges the GitHub machine had reserved is not known.

**Test:** fixed - the test now sends from a port it has just found free (`local_port`).

**Still open, in RetroIO:** a user whose Windows reserves 50000 gets the same refusal when connecting, and must set
the connection's local port by hand. Whether the default should become "any free port" is RetroIO's decision: a
Level 3 server knows stations by address and port, so a changing port may matter there.

## B17 - The command line stops with a divide by zero on a blank PC/AT hard disk opened whole

**Seen:** 2026-12-20. A blank 20 MB PC/AT hard disk (`retrocommander-cli new at.img --disk
pc-hd-at-20m`) opened without a partition (`retrocommander-cli ls at.img`) ends the program with
`Unhandled exception. System.DivideByZeroException` in RetroIO's
`PcFloppyDriver.DetectFatFilesystem`, called from `VolumeProviderFactory.CreatePanelAsync`. A real
MS-DOS 6.22 disk opened whole gives a plain `error: Invalid bytes per sector: 20487` instead.

**Two parts:** RetroIO reads a zero from the master boot record as a FAT field and divides by it
(RetroIO's to fix; not yet told); and the command line does not catch the exception and print it as
an error. The window does not meet it: it opens the first partition (`#0`) of a disk that has a
partition table.

## B18 - Making a folder on the Econet test server failed once on GitHub's build machine; cause not known

**Seen:** 2026-12-20, build run 50566566069 (commit 13bf9ab), `EconetServerTests.AServer_TellsFoldersFromSmallFiles_AndWorksInAPanel`.
`panel.CreateDirectoryAsync("D")` failed with a protocol failure, so the program closed the link to
open it again. Closing it made RetroIO's Econet client log out, its wait for the answer timed out
with a `SocketException`, and that error escaped and ended the test. That second part is fixed: a
socket error while closing a dead link is now logged and the reconnect goes on
(`ConnectedFileSourceTests.ALostLink_ThatFailsToClose_WithANetworkError_IsStillOpenedAgain`).

**Not known:** why the first request failed. The log only shows the close; the first error message
was not written to the test output. It passed on the commits before and here on this PC. If it is
seen again, the first error must be caught; the test should print the connection's log when it fails.

## B19 - RetroIO's TNFS client cannot talk to public TNFS servers over TCP, which it uses by default

**Seen:** 2026-12-20, `retrocommander-cli ls tnfs://tnfs.fujinet.online/` (also `apps.irata.online`,
`fujinet.pl`): `The TNFS server refused the mount: No response from server (EIO)`. With
`?transport=udp` the same server works (11 folders listed; it is tnfsd 1.3), and the showcase TNFS
tour uses UDP. With no transport named the client uses TCP (RetroIO `TnfsFileSourceKind.cs`,
`Default = "tcp"`).

**Over TCP, measured with captures:** the client sends `0a 00` (a 2-byte length) as its own
segment, then the 10-byte mount request `0000 00 00 0201 2f00 00 00`. The public server answers
`00 00 28 6b ff` and the client resets the connection: it reads `00 00` as a length of 0 and gives
up. The reference server (spectranet `tnfsd/datagram.c`, `tnfs_handle_tcpmsg`) reads each TCP read
as one message with the header at offset 0, and the protocol text names no length. RetroIO's own
TNFS server (RetroServer, and the one inside our tests) expects the length too
(`Server/Transport/TcpTransport.cs`), so RetroIO's client and server agree with each other and
not with other TNFS servers. Client: `RetroIO.Protocols.Tnfs/src/Client/TnfsClient.cs`, around
lines 1124-1146.

**Found on the way, also RetroIO's (measured against RetroServer and the public server):**
- the 2-byte length is read with one `Read` call on both sides; a short read would lose the
  message (not seen happen);
- `ReadDir` asks with READDIRX on a handle from plain OPENDIR, gets "bad handle" (06) from both
  servers, and falls back to READDIR: three round trips per folder entry with the STAT, and a real
  "bad handle" is taken as "READDIRX not supported".

**Not known, possibly ours:** one `ls` walked the folder twice (every entry asked for two times
over). Which caller does it - the command line, RetroCommander's panel or RetroIO - has not been
looked at.

**What the protocol says (read 2026-12-20):** no length over TCP, and no option for one.
- `tnfs-protocol.md` (spectranet, and the same text in FujiNetWIFI/tnfsd): "TNFS over UDP ... is
  the 'mandatory' one ... TCP is optional"; "Each datagram has a header. The header is formatted the
  same way for all datagrams" - no separate TCP header. The only TCP difference named is that READ
  may return up to 64K. No flag, version or port gives a framed mode.
- tnfsd (both repositories, `datagram.c`): one `read`/`recv` is taken as one whole message, decoded
  from byte 0; replies go out as the same bytes as over UDP.
- FujiNet's client (`lib/TNFSlib/tnfslib.cpp`): sends and reads the same bytes as over UDP, no length.
- Not read: other TNFS programs (Python, Rust, the Spectranet ROM client), and the projects' issue
  history. Since tnfsd and FujiNet both take one read as one message, a message split over two
  TCP segments would be decoded wrongly there; read from the code, not tested.

**Why RetroIO differs:** not known. The length rule came in with the first import of the TNFS
code (RetroIO commit 444809fc, 2026-09-03, from the RetroFS tree) and no comment or document in
RetroIO cites a source for it.

RetroIO's to fix (not edited here); Ronny passes it to a RetroIO session.

## B20 - `retrocommander-cli ls` lists a server folder twice

**Read in the code, 2026-12-20:** opening a server already lists its top folder
(`FileSourceConnections` calls `panel.RefreshAsync` after making the panel). `CliApp.LsAsync` then
calls `NavigateAsync` for a folder below the top (which lists it) and `RefreshAsync` again (which
lists it again). So `ls` on the top folder lists it twice, and `ls` on a folder below lists the top
once and the folder twice. Seen on the wire against TNFS: every entry asked for two times over. On
D100 over COSMOS a listing takes about a minute, so this doubles the wait. Ours.

## B21 - D100 sometimes does not answer our HDLC disconnect, and the command line hangs on exit

**Seen 2026-12-20** (capture on loopback, port 10362): after a complete listing of D100 the client
sent the HDLC disconnect `7e 01 53 4e 1f e2 b8 7e` at 61.5 s and repeated it every 3 s with no
answer; the command line did not exit until killed (two runs of 280 s and 90 s). Another run
exited normally after 69 s. Not known: why D100 sometimes does not answer, and whether the client
should give up on the disconnect after some tries instead of waiting.

## B22 - Listing D100's top folder over COSMOS takes 60-70 seconds

**Measured 2026-12-20:** 255 entries in 69 s, about 0.1 s per round trip, one entry at a time
(capture: one request and one reply per entry, 5,280 frames). Not known whether COSMOS can fetch
several entries per request; until then the window shows nothing for a minute when D100 is opened.

## B23 - FTPS: a server with its own certificate can only be opened with "Accept any certificate"

**Seen 2026-12-20** on ubuntudev: without it, `The remote certificate was rejected`. The only
setting found in RetroIO is `allow_invalid_certificate`, which accepts every certificate. SFTP can
be told one host key to trust; FTPS has no way found to trust one certificate (its fingerprint).
Missing feature in RetroIO, not verified beyond the setting names in its DLL.

## B24 - SFTP's refusal names the address form, not the window's field

**Seen 2026-12-20:** with an unknown host key the window says "add hostKey=SHA256:... to the URI,
or add the line ... to ...\.retroio\sftp-known-hosts, or use hostKeyCheck=accept-new". In the
window the place to put it is the "Host key" field (setting `host_key`) or the "Host key check"
choice; the message does not say so. The text comes from RetroIO.

## B25 - The window's COSMOS link settings have no state folder; where the window keeps it is not known

The command line takes `--state FOLDER` for COSMOS; the window's shared COSMOS settings refused a
`state` value ("No connection setting 'state'"). Where the window keeps its COSMOS state has not
been looked up.

## B26 - TNFS: two things from the agent's run against RetroServer, not checked

- `ls -l` showed file times one hour earlier than the Windows file time (20:31 against 21:31);
  GUESS, NOT VALIDATED: UTC shown as local time.
- RetroServer answers a READ past the end of a file with "success, 0 bytes"; not compared with the
  protocol text or tnfsd, which may answer end of file (EOF).
