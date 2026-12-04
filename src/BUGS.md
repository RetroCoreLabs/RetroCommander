# Open defects

Defects that are known and not yet fixed. A test that fails because of one of these stays red
and names it here; it is not skipped and not loosened.

## B5 - A missing home folder stops RetroCommander at start instead of asking where it is

**Where:** `RetroCommander.Desktop/AppFiles.cs` (`Prepare`) and `App.axaml.cs`.

**What happens:** when the home folder was moved (for example to another drive) and that place is
not there now (the drive is unplugged), RetroFrame's folder helper makes nothing, as it should. The
settings folder then stays unset, so the first read of the settings at start throws and the program
stops with an error. The test `MissingHome_MakesNothing` checks that nothing is made or copied.

**What it should do (UI style guide section 17):** say on screen that the home folder is missing
and offer to choose the folder, to use the default folder, or to quit.

**Why not fixed yet:** RetroFrame's message windows need an owner window, and no window can be made
before the settings are read. Every Retro app needs the same question at start, so it was asked
for in RetroFrame (2026-12-04). When it is there, `App.OnFrameworkInitializationCompleted` calls it
before the theme is set up, and quits if the user chooses to.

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
