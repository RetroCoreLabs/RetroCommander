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

## B7 - A Dragon disk file is sometimes still open after its driver is closed

**Test:** `tests/RetroCommander.Core.Tests/BlankImageMountReleasesFileTests.cs`,
`EveryLayout_DisposingTheDriver_ClosesTheFile`.

**Seen:** 2026-12-05, in 3 of 5 full runs of all three test projects, each log kept. Every time
only one Dragon layout: `dragon-vdk-80ss` once, `dragon-dsk-40ds` twice. The message:
`still open after the driver was disposed: Expected: <empty> But was: " dragon-dsk-40ds"`.

**What is known:** RetroIO's `DragonDskDriver.Dispose` closes the stream it was given, and
`BlankImageCatalogue.Create` closes the file it writes (`using`), so inside the test every handle is
closed in a fixed order. The same steps, run alone in a loop (20 rounds, all layouts) and again
while the desktop and CLI tests ran alongside (20 more), never found the file held. It has shown up
only when the whole Core test project runs. Not known what holds the file; a program outside the
test process opening a new file (a virus scanner, the search indexer) fits, but is not proved.

**More, the same day:** the test now reports Windows' message, the processes Windows says hold the
file (the Restart Manager, as Explorer asks), and whether it is free 2 seconds later. In 5 more full
runs it failed twice, on `tiki100-hd` and `dragon-vdk-40ds`, both "free 2 s later"; and once more
by chance on `cbm-d71`, where the Restart Manager already listed nobody a moment after the error.
So it is not only Dragon, and it is not a handle this process forgot: a handle left open on purpose
is reported as "held by: this test ... still held 2 s later". Something holds the newly written file
for a few milliseconds and lets go. Which program that is, is still not known; the next failure that
catches it in time names it.

**2026-12-05, later:** 5 more full runs, 2 failures (`dragon-dsk-40ss` with `dragon-vdk-80ss`, and
`dragon-vdk-40ds`), every one "held by: nobody any more; free 2 s later": the holder lets go before
the Restart Manager can be asked. Windows Defender's real-time scanning is on here
(`Get-MpComputerStatus`: RealTimeProtectionEnabled and OnAccessProtectionEnabled True), and it opens
each newly written file to scan it, which fits; not proved. The test that would prove it - the same
runs in a folder Defender is told to skip - needs an administrator to add that folder.

## B6 - One desktop test failed once in a full run; which one is not known

**Test:** one of the 131 in `tests/RetroCommander.Desktop.Tests`; its name was not kept.

**Seen:** 2026-12-04, once, in a full run of all three test projects after a change that touched
only comments (the home folder path in four comments). The run printed `Failed: 1, Passed: 130`,
but the command that ran it kept only the summary lines, so the test name and message were lost.
The desktop tests then passed alone, and in four more full runs. Not known what failed. Next time,
keep the whole output of every run (write it to a file) so the name and message are there.
