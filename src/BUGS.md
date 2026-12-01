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

## B7 - On GitHub the Econet test server once stopped answering in the middle of a save

**Tests:** `tests/RetroCommander.Core.Tests/EconetServerTests.cs`,
`AServer_TellsFoldersFromSmallFiles_AndWorksInAPanel` and `OurOwnStationAndPort_AreUsed_WhenGiven`.

**Seen:** 2026-12-01, GitHub build run 46655061571 (commit for the PLAN change after e16d5c8), with
RetroIO main at 0e95da6. The first test failed with "Save /HELLO2: the server did not answer a data
block sent 10 times"; the second then failed to log in ("did not properly respond"). The run just
before it (e16d5c8) passed with the same RetroIO commit, and 15 runs of these tests alone plus 4 full
core runs on this computer passed. Cause not known: the server logged nothing, because the test
server's loggers were switched off. They now log in detail to the console, which the runner prints
for a failed test; if it fails again, read the server's side and add it here.
