# Open defects

Defects that are known and not yet fixed. A test that fails because of one of these stays red
and names it here; it is not skipped and not loosened.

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

**2026-12-23, ENNS0 read in Ronny's Ghidra (`/ENNS0-LNK.PROG`, NDInsight's linked copy, `:PROG` loader;
entry `ENNS0` at `ram:34a1` as NDInsight's notes say).** No crossed-request rule found in it yet.
VERIFIED: `FUN_ram_230a` is ENNS0's trace printer (8-way switch on the type in entry word 3, limit 7,
each arm loads a 10-character text such as "CR from ND"). VERIFIED: `FUN_ram_3e72` and `FUN_ram_40f4`
are the PLANC monitor-call library inside the program, not the link protocol (`ram:1e0a`-`1e14` call
`FUN_ram_3e72` with 0x2C and the file name `ENCOS-DUMP:DATA`; `FUN_ram_40f4` takes a call number 0-0xDF
and a 224-word table at `ram:4014`). VERIFIED: no `SAA 0x6F` or `SAA 0x3F` anywhere in the program, and
`SAA 0x1F` only at `ram:4858`, in the library part. GUESS, NOT VALIDATED: the link protocol (request,
confirm, link numbers) runs on the Ethernet card in ENCOS-SER (NDInsight
`Installation/Communication/Ethernet/x/stripped/encos-ser-all-banks-68k.bin`), and ENNS0's "CR from ND"
is the ND-100 asking the card. The card code in `pioc-ether-68k-code.bin` (NDGen) has no compare with
0x1F or 0x6F.


**2026-12-24, where the rule lives.** NDInsight's notes on the Ethernet card's program ENCOS-SER
(`Installation/Communication/Ethernet/x/stripped/docs/ND_EthernetII_68000_Firmware_COMPLETE.md`, section 15)
describe an 8-way switch on a message type at `0x9924` (limit 7, table `0x1D170`), handler 0 handing out a
connection id, and a connection list; section 19 lists handlers 2-7 as not worked out. Those notes are another
session's reading, NOT VALIDATED here. VERIFIED: ENCOS-SER (`encos-ser-all-banks-68k.bin`, 524288 bytes) is a
different program from the `pioc-ether-68k-code.bin` (22986 bytes, NDGen) open in Ronny's Ghidra; the bigger
one does not contain the smaller one's first 64 bytes. ENCOS-SER is not in that Ghidra project.

## B18 - Making a folder on the Econet test server failed once on GitHub's build machine; cause not known

**Seen:** 2026-12-20, build run 50566566069 (commit 13bf9ab), `EconetServerTests.AServer_TellsFoldersFromSmallFiles_AndWorksInAPanel`.
`panel.CreateDirectoryAsync("D")` failed with a protocol failure, so the program closed the link to
open it again. Closing it made RetroIO's Econet client log out, its wait for the answer timed out
with a `SocketException`, and that error escaped and ended the test. That second part is fixed: a
socket error while closing a dead link is now logged and the reconnect goes on
(`ConnectedFileSourceTests.ALostLink_ThatFailsToClose_WithANetworkError_IsStillOpenedAgain`).

**Not known:** why the first request failed. The log only shows the close; the first error message
was not written to the test output. It passed on the commits before and here on this PC. If it is
seen again, the first error must be caught.

**2026-12-23:** the test now prints the connection's log when it fails (every line the connection
writes, with its error), so the first error is kept next time. Checked by forcing a failure once.

## B21 - D100's HDLC line 1 stopped answering after hung runs; the hang itself is fixed

**The hang, found and fixed 2026-12-23** (RetroIO 03792af6): on the real D100's HDLC line 1 (port
10364) LAPB came up, our XMSG restart announcement was acknowledged at link level but never answered,
and the listing waited for ever. A dump of the stuck program showed the wait: the name-table walk
waiting for its job to start, and jobs start only after the announcement is answered, while the link
had been handed back as ready the moment the announcement was SENT, so the 30 s limit no longer
applied. The link is now ready only when XMSG answers; otherwise the open ends after 30 s with
"LAPB is up to machine N, but it never answered our XMSG restart announcement". Checked against a
fake peer sending D100's own bytes (test seen failing first), and on our D100 copy: two listings, 255
entries each, exit 0. They took 83 s and 227 s against 39-59 s on 2026-12-22; why is not known.

**Not answered disconnects are SINTRAN's way:** D100 never answers our HDLC disconnect (10 of 10 on the
copy). RetroIO's own notes say a SINTRAN XMSG link drops a disconnect while running and never answers
it (NDInsight SINTRAN/XMSG/DOC/HDLC-LINK-BRINGUP-STATES-2026-11-10.md, read from SINTRAN's code); the
client gives up after three tries, about 7 s.

**Still open:** after the hung runs on line 1 were killed (2026-12-23 about 13:00), line 1 stopped
answering even our link start (SABM sent ten times, 3 s apart, no answer; capture kept in this
session only). D100 was not restarted, as B9 says. Whether XMSG runs on line 1 at all is not
known. The minutes-long resend of 2026-12-20 on line 2 has not been seen again.

**2026-12-24, Ronny's pointer: the startup may lack `START-LINK,1360,,,-1,,`.** VERIFIED on our copy's disk
(`BIGDISK0-K-100.IMG`, read with ndtool 0.0.9; the real D100's disk was not opened): `(SYSTEM)XSTART:MODE` and
`(SYSTEM)STARTX0:MODE` start only `START-LINK,1362,,,-1,,`, and no `:MODE` file of user SYSTEM has
`START-LINK,1360`. VERIFIED in the real D100's `RetroCore.ini`: HDLC card 1 (link 1360) listens on 10364, card 2
(link 1362) on 10362. So nothing starts link 1360, the one on 10364. Not explained: LAPB on 10364 did come up
on 2026-12-23 before the hung runs. Which mode file the real D100 ran at its last start is not known.

**2026-12-24, tried on our D100 copy: that line is what was missing.** Before it, `LIST-LINK` showed link 1362 only
and a listing over line 1 failed as on the real D100 ("LAPB never came up"). `START-LINK,1360,,,-1,,` in
XMSG-COMMAND answered `Ok`, the console said `XROUT: Link started, LUN 1360B`, and the same listing then gave 255
entries in 66 s, exit 0. The start does not survive a restart unless it is in the startup file. Left to do: the
line on the real D100 (Ronny's machine), then one listing on 10364.

## B27 - TNFS over TCP: what is still open after the framing fix

The TCP fix itself is in RetroIO (commit 8bbbbb8e, 2026-12-20): messages go bare, as tnfsd and FujiNet
send them, and both ends find where a message ends from its own bytes. Checked the same day: `ls` and
`copy-out` work against tnfs.fujinet.online over TCP and UDP (same bytes both ways), and against a
RetroServer with only TNFS on, bound to 127.0.0.1. Folder listings use OPENDIRX + READDIRX since RetroIO
82e086dd (2026-12-21). Still open:

- **Requests the bytes cannot measure.** tnfsd also accepts a MOUNT with only the path and an OPENDIRX with
  only the path; over TCP such a request now waits for the missing strings. Our client never sends either.
  EAGAIN with or without its back-off bytes, STAT's optional name strings and LSEEK's position on a 1.0
  server follow tnfsd. A command with no known layout closes the connection. All listed in RetroIO
  `TnfsTcpFraming.cs`; no other server than tnfsd and our own was tried.

**2026-12-24, what other TNFS servers do (their source read, nothing run).** Over TCP, tnfsd
(spectrumero/tnfsd `src/datagram.c` `tnfs_handle_tcpmsg`), tnfs-java (bithatch), paumaed (FozzTexx) and fujishare
(SpartaDOS-X `TnfsServer.cs`) all take one read from the socket as one whole request. So they act on a short
request at once, but misread a request split over two reads or two requests in one read, which ours handles.
MOUNT with the path only: tnfsd, tnfs-java and fujishare accept it. OPENDIRX with one string only: tnfsd and
fujishare take it as the path; tnfs-java takes it as the pattern, with an empty path. pytnfsd (RomanMindlin)
accepts TCP connections but has no TCP handling (a TODO), and the Perl tnfsd.pl is UDP only. Ours is the only one
read that waits.
