//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Desktop.Tests -- the screenless Avalonia the tests run on must draw on the test's
// own thread, never on a background render thread.
//
// Why (defect B11, fixed 2026-12-07; Avalonia 12.1.3): before each test Avalonia forgets which thread is the UI
// thread, and the first thread that asks for it afterwards becomes it. With the default background
// render timer, each test leaves a timer thread behind that asks on every tick
// (ServerCompositor.ExecuteRender calls Dispatcher.UIThread.CheckAccess). When one ticked in that
// gap it took over the UI thread, and the next test's setup failed with "The calling thread cannot
// access this object because a different thread owns it" - about once in twelve full runs.
//
// Avalonia keeps the render loop's own "runs in background" flag internal, so this checks the
// options the test app is built with (TestAppBuilder.HeadlessOptions, the object UseHeadless gets).

using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class HeadlessRenderThreadTests
    {
        [Test]
        public void TheTestApp_RendersOnTheTestThread_NotOnABackgroundTimer()
        {
            Assert.That(TestAppBuilder.HeadlessOptions.ShouldRenderOnUIThread, Is.True,
                "a background render thread can take over the UI thread between tests (defect B11, fixed 2026-12-07)");
        }
    }
}
