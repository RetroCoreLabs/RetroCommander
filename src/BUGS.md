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

## B6 - One desktop test failed once in a full run

**Test:** one of the 131 in `tests/RetroCommander.Desktop.Tests`; its name was not kept.

**2026-12-05, caught with its name:** in the 5th of five full runs (logs kept),
`AppFilesTests.HomeMovedOnTheStoragePage_SettingsFollow` failed: RetroFrame's
`StorageSettings.MoveAsync` returned null, which it does only when moving the data folder throws a
file error part-way. The page shows the reason, but the test did not read it, so the reason is not
known. Not known either whether the 2026-12-04 failure was this test. The test now puts the page's
text in its failure message (checked by making the move fail on purpose: the message names the
cause). If it fails again, add that message here. The move itself is RetroFrame code.

**2026-12-06, its neighbour:** in the 4th of five more full runs,
`AppFilesTests.MoveCommand_MovesTheHome_AndShowsStorage` (the same move through the named command)
failed after 30 s: the data folder never became the new one, again with no reason kept. Both tests
fail in the same place, the move, so they are kept here together. That test now puts the window's
text in its message too (checked the same way).

**Seen:** 2026-12-04, once, in a full run of all three test projects after a change that touched
only comments (the home folder path in four comments). The run printed `Failed: 1, Passed: 130`,
but the command that ran it kept only the summary lines, so the test name and message were lost.
The desktop tests then passed alone, and in four more full runs. Not known what failed. Next time,
keep the whole output of every run (write it to a file) so the name and message are there.

**2026-12-06:** 10 more full runs with every log kept; not seen (another test failed once, B10, since fixed).

**2026-12-06, caught (run 11 of 20 more full runs; the other 19 passed everything):**
`HomeMovedOnTheStoragePage_SettingsFollow`, line 135. The page said: "The data folder could not be
moved: Access to the path '...\BigDrive\RetroCommander.copying' is denied. Nothing changed; the old
folder is still in use." The move is RetroFrame's `AppFolders.MoveHome`: it copies the data folder
into `NEW.copying`, checks the size, then renames `NEW.copying` to `NEW` at once
(`Directory.Move`). The rename was refused. Same pattern as B10 (fixed): something outside the
process most likely still had a file open in the folder just written (the virus scanner or the
search indexer; not proved). The code is in RetroFrame, so the fix is RetroFrame's.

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
