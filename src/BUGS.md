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
