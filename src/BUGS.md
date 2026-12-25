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

**2026-12-25, the card's rule is read** (ENCOS-SER, `encos-ser-all-banks-68k.bin`, open in Ronny's Ghidra; the
bytes were disassembled from NDInsight's copy of the file). Replaces the "not known" about the card above.
Receive routine `0x9DFE`, table on the frame type at `0x1D1B6`. All VERIFIED (read in the code):

- **A request comes in while our own to the same machine waits for its confirm** (state 2, `0x9F96`-`0x9FC6`):
  the card compares its own system number (`0x1E1DA`, the word it also puts last in its own request, `0xAF7E`)
  with the one in the request. Own number the same or higher: the request is taken on a free listening
  connection (`0x8704`). Own number lower: it is refused with `0x6F`, reason 2.
- **A confirm of our own request is always looked up by our own link number** (`0xA01C`, `0x87B8`) and opens that
  connection (state 2 to 5, `0x9A56`). So the machine with the higher number ends up with BOTH connections open,
  each with its own pair of link numbers. The card does not drop one of them.
- **A confirm stops being repeated when the first data frame arrives on that connection** (`0x9AEA`: state 4 to 5,
  then `0x9526` takes the confirm off the resend list).
- **A request from a machine we already have a connection with**, new link number, any state but 2 and 7: the
  old connection is closed (reason 0101) and the new request is taken (`0x9FDE`).
- **The same request again on a connection that is already open** is refused with reason 0105 (`0x9F3E`), the
  reason seen in the recording.

RetroCommander is 19999 and D100 is 100, so taking D100's request was right. What RetroIO does wrong is the other
half: it drops D100's confirm of link 0693 and has room for one connection only.
Which of the two open connections D100's XMSG then uses is decided in the ND-100, not on the card; it is measured
below. The 9 December recording is no longer on disk.

**2026-12-25, measured on this repository's own D100 copy: which connection XMSG answers on.** With both
connections open, D100 sends its answers on the one IT confirmed (ours), not on the one it asked for. It keeps
repeating its confirm, and holds the answers back, until the first data frame arrives on that connection. In the
measured run the request sent on D100's own connection was acknowledged and stayed unanswered for 4 s; the first
data frame on ours brought both answers within 21 ms. That is this fault: RetroIO sent everything on D100's
connection. Connections a program leaves open are used too: later runs got their answers on connections left
from an earlier run, so a program has to close its connections when it ends.

**Fixed in RetroIO f3eaa099 (2026-12-25); RetroCommander gets it with the next RetroIO package:** `NdLinkLayer` sends on the confirmed connection and receives on
both, `EthernetLink.Stop` closes the open connections, link ids start from the clock. Against a freshly started
copy, 48 of 48 crossed starts were answered, 24 of them after connections had been left open on purpose. Five full
listings of D100 started straight after a program was killed part-way also worked (255 files each); those starts
did not cross.
Not done: refusing the peer's request when our system number is the lower one (the card does, RetroIO always
takes it), and refusing data for a link id we do not know (the card answers `0x6F` reason 1).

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

## B31 - The same COSMOS listing takes 39 s one time and minutes another; cause not known

**Seen:** listing all 255 files of D100, always complete, exit 0. 39-59 s on 2026-12-22; 83 s and 227 s on our
D100 copy on 2026-12-23; 49 s (real D100) and 48 s (copy) on 2026-12-24; 84 s on the real D100 over line 1 on
2026-12-25, where one more run was still going after 80 s. Where the time goes has not been measured: no
recording of a slow run has been read.

## B32 - D100's Ethernet server program stopped once during a test; cause not known

**Seen:** 2026-12-25, once, on this repository's own D100 copy. The first run of the new RetroIO link code
made crossed starts about every 1.5 s. Six were answered; after the seventh start's first data frame nothing
came back, and no later connection request got a confirm. The console said
`XROUT: Network server ENNS0 stopped, sysid 9800`, and `LIST-RT-DESCRIPTION ENNS0` showed it PASSIVE. A listing over
HDLC line 1 of the same copy got nothing within its 90 s limit shortly after. The copy had been used for earlier
measurements that left connections open.

**Not seen again:** 48 crossed starts on a freshly started copy, 24 of them after connections were left open,
with the PC at 100 % load at the start of three of the six runs.

**Not known:** what stopped ENNS0, and whether our traffic did it. If it happens again, read the console and
`LIST-RT-DESCRIPTION ENNS0` before restarting.
