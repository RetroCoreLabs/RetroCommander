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


## B6 - FTP and FTPS: a folder in a listing cannot be opened (RetroIO)

**Test:** `tests/RetroCommander.Core.Tests/FtpServerTests.cs` (explicit; needs the Linux test
machine and test1's password), both cases, `ftp` and `ftps`.

**Seen:** 2026-11-30, against vsftpd 3.0.5. Logging in, making a folder and listing work. Opening the
new folder from the listing leaves the panel at "/", and the test fails there.

**Cause, read in the code:** RetroIO's `FtpFileSource.ToMetadata` fills in the name, size, folder
flag and time of each entry, but not its path. The panel opens an entry by its path, which is
empty. RetroIO's SFTP source fills the path in, and SFTP works. Reported to the RetroIO session
the same day. Until RetroIO fixes it, FTP and FTPS stay unproved.
