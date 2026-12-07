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
(commit 60-71 GB of 143.7 GB, C: 32-76 GB free); not seen. Two other tests failed once each (B11, B12).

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

## B11 - A desktop test failed once while the screenless Avalonia was starting

**Test:** `tests/RetroCommander.Desktop.Tests/SettingsFileAssociationsTests.cs`,
`Tick_KeepsTheSameBoxes_SoKeyboardFocusIsNotLost`; it never got to its own code.

**Seen:** 2026-12-06, once in 5 full runs (run 3), on RetroFrame 0.1.0-local.20261206124833. The
message:

```text
System.InvalidOperationException : The calling thread cannot access this object because a different thread owns it.
   at Avalonia.Threading.Dispatcher.<VerifyAccess>g__ThrowVerifyAccess|17_0()
   at Avalonia.Rendering.DefaultRenderLoop.Add(IRenderLoopTask i)
   at Avalonia.Rendering.Composition.Server.ServerCompositor..ctor(...)
   at Avalonia.Rendering.Composition.Compositor..ctor(IPlatformGraphics gpu, Boolean useUiThreadForSynchronousCommits)
   at Avalonia.Headless.AvaloniaHeadlessPlatform.Initialize(AvaloniaHeadlessPlatformOptions opts)
   at Avalonia.Headless.AvaloniaHeadlessPlatformExtensions.<>c__DisplayClass0_0.<UseHeadless>b__0()
```

**What is known:** Avalonia's headless platform was being set up (`TestAppBuilder`, through
`[AvaloniaTest]`) on a thread that does not own Avalonia's UI dispatcher. Some plain `[Test]`
methods in the same project touch window code (`MainWindow.FormatParityNotes`, `AppFrame.OpenWidth`,
`SidebarItemViewModel`), but whether any of them reached the dispatcher first is not known, and the
order of the tests is the same every run while this failed once. Not known what failed.

**Seen again 2026-12-07, run 18 of 20:** the same message and the same stack, in
`TickAll_LinksEveryKnownType_TickNone_RemovesThemAll`, the same test class
(`SettingsFileAssociationsTests`) as the first time. The full stack shows where: Avalonia's
`HeadlessUnitTestSession.EnsureIsolatedApplication` was building a new headless app for the test
(`AppBuilder.SetupUnsafe` -> `AvaloniaHeadlessPlatform.Initialize` -> new `Compositor`), and adding
to the render loop found it owned by another thread. So it fails inside Avalonia's per-test app
setup, before the test's own code. Twice in 25 runs, both in this one class; why this class is not
known.

**Cause found by reading Avalonia 12.1.3's code (not yet proven by a run), 2026-12-07:**
 - Before each test Avalonia forgets which thread is the UI thread (`Dispatcher.ResetGlobalState`
   sets `s_uiThread` to null; `HeadlessUnitTestSession.EnsureIsolatedApplication`).
 - After that, the FIRST thread that reads `Dispatcher.UIThread` gets a new dispatcher made on
   itself, and that dispatcher becomes the UI thread (`Dispatcher.ThreadStorage.cs`:
   `s_uiThread ?? CurrentDispatcher`, and the constructor's `s_uiThread ??= this`).
 - Each test's headless platform makes its own background render timer
   (`SleepLoopRenderTimer`, the default because `ShouldRenderOnUIThread` is off). Nothing found
   stops the old one when the test ends; its compositor stays in its render loop.
 - Every tick of that old timer calls `Dispatcher.UIThread.CheckAccess()` first
   (`ServerCompositor.ExecuteRender`).
So if an old timer thread ticks between the reset and the next test's setup, the timer thread
becomes the UI thread, and the setup's `DefaultRenderLoop.Add` then fails `VerifyAccess` with
exactly this message. A race in Avalonia's per-test setup; it needs only a window that rendered
in an earlier test, which fits it being rare.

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
