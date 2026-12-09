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

using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class HeadlessRenderThreadTests
    {
        // The app hands work to a window's or control's own Dispatcher, captured on the UI thread, and
        // never asks the global Dispatcher.UIThread. Asked from a background thread at the wrong moment
        // (between two headless tests, after Avalonia has forgotten its UI thread) that call makes the
        // background thread the UI thread, and the next test's setup fails (defect B11; it came back
        // once after the render-thread fix, 2026-12-07, with connection events and the mount dialog
        // still asking it from background threads).
        [Test]
        public void TheApp_NeverAsksTheGlobalUiThreadDispatcher()
        {
            DirectoryInfo? d = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            string? dir = null;
            while (d != null && dir == null)
            {
                string candidate = Path.Combine(d.FullName, "RetroCommander.Desktop");
                if (File.Exists(Path.Combine(candidate, "MainWindow.axaml.cs")))
                    dir = candidate;
                d = d.Parent;
            }

            Assert.That(dir, Is.Not.Null, "the RetroCommander.Desktop source folder was not found from the test binary");

            string[] files = Directory.GetFiles(dir!, "*.cs", SearchOption.AllDirectories);
            StringBuilder found = new StringBuilder();
            for (int i = 0; i < files.Length; i++)
            {
                if (files[i].Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                    || files[i].Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                    continue;

                string[] lines = File.ReadAllLines(files[i]);
                for (int n = 0; n < lines.Length; n++)
                {
                    string code = lines[n].TrimStart();
                    if (code.StartsWith("//", StringComparison.Ordinal))
                        continue;
                    if (code.Contains("Dispatcher.UIThread", StringComparison.Ordinal))
                        found.Append(Path.GetFileName(files[i])).Append(':').Append(n + 1).Append("  ");
                }
            }

            Assert.That(found.ToString(), Is.Empty, "code that asks the global Dispatcher.UIThread");
        }

        [Test]
        public void TheTestApp_RendersOnTheTestThread_NotOnABackgroundTimer()
        {
            Assert.That(TestAppBuilder.HeadlessOptions.ShouldRenderOnUIThread, Is.True,
                "a background render thread can take over the UI thread between tests (defect B11, fixed 2026-12-07)");
        }
    }
}
