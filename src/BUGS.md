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

## B6 - One desktop test failed once in a full run

**Test:** one of the 131 in `tests/RetroCommander.Desktop.Tests`; its name was not kept.

**2026-12-05, caught with its name:** in the 5th of five full runs (logs kept),
`AppFilesTests.HomeMovedOnTheStoragePage_SettingsFollow` failed: RetroFrame's
`StorageSettings.MoveAsync` returned null, which it does only when moving the data folder throws a
file error part-way. The page shows the reason, but the test did not read it, so the reason is not
known. Not known either whether the 2026-12-04 failure was this test. The test now puts the page's
text in its failure message (checked by making the move fail on purpose: the message names the
cause). If it fails again, add that message here. The move itself is RetroFrame code.

**Seen:** 2026-12-04, once, in a full run of all three test projects after a change that touched
only comments (the home folder path in four comments). The run printed `Failed: 1, Passed: 130`,
but the command that ran it kept only the summary lines, so the test name and message were lost.
The desktop tests then passed alone, and in four more full runs. Not known what failed. Next time,
keep the whole output of every run (write it to a file) so the name and message are there.

## B8 - An empty file on a COSMOS machine cannot be read (in RetroIO)

**Seen:** 2026-12-05, against D100 over HDLC, with
`retrocommander-cli view cosmos:///D100/RONNY-R:TXT --hex` (D100's own `@COPY-FILE` from that file
answers `SOURCE EMPTY`). RetroIO answers: `The peer rejected the session: the server sent more
content than the 0 bytes its open reply declared.` A file with text in it reads. What D100 sends
after the open reply has not been looked at. The fault is in RetroIO's COSMOS file source; no
RetroCommander test covers it yet.

Close to it, also seen the same day: a version made with `@CREATE-FILE RCVER:DATA;3,0` and never
written (`RCVER:DATA;2`) is refused with SINTRAN error 18, which RetroIO has not looked up. Whether
that error means "empty" is not known.
