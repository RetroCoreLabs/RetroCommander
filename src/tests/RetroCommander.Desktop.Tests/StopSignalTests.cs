//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Desktop.Services;
using RetroCommander.Desktop.Services.Mcp;

namespace RetroCommander.Desktop.Tests
{
    /// <summary>
    /// The system's stop signal closes the program in order. The tests send the real signal to their own process, so
    /// something always listens that keeps the test run alive.
    /// </summary>
    [TestFixture]
    [Platform(Exclude = "Win", Reason = "Windows has no way to send one process the stop signal")]
    [NonParallelizable] // the signal reaches the whole process
    public class StopSignalTests
    {
        private const int SigTerm = 15;

        [DllImport("libc", EntryPoint = "kill")]
        private static extern int Kill(int process, int signal);

        [AvaloniaTest]
        public async Task TheStopSignal_ClosesTheProgram_OnceItCan()
        {
            List<bool> onWindowThread = new List<bool>();
            using StopSignals signals = new StopSignals(Dispatcher.UIThread, () =>
            {
                onWindowThread.Add(Dispatcher.UIThread.CheckAccess());
                return onWindowThread.Count == 3; // busy writing a disk for the first two
            });

            Send();
            Send(); // an impatient second one does not start a second closing

            // Waits without blocking the window's thread: a timer asks again, and it runs on that thread.
            DateTime end = DateTime.UtcNow.AddSeconds(10);
            while (onWindowThread.Count < 3 && DateTime.UtcNow < end)
                await Task.Delay(20);
            await Task.Delay(600);
            Assert.That(onWindowThread, Is.EqualTo(new[] { true, true, true }), "asked until it could, and not after");
        }

        // The web host under the control server would take the signal, stop itself, and leave the window running.
        [AvaloniaTest]
        public async Task TheControlServer_LeavesTheSignalToTheProgram()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            host.Window.Show();
            int seen = 0;
            using PosixSignalRegistration program = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c =>
            {
                c.Cancel = true;
                Interlocked.Increment(ref seen);
            });
            await using CommanderMcpServer server = await CommanderMcpServer.StartAsync(host.Window, McpServerTests.FreePort());

            Send();
            Assert.That(MainWindowTestHost.PollUntil(() => Volatile.Read(ref seen) == 1), Is.True);

            // The host's own handler runs beside the one above; give it the time to be wrong.
            DateTime end = DateTime.UtcNow.AddMilliseconds(500);
            MainWindowTestHost.PollUntil(() => server.IsStopping || DateTime.UtcNow > end);
            Assert.That(server.IsStopping, Is.False);
        }

        [AvaloniaTest]
        public void UnsavedSettings_DoNotHoldUpAStopFromTheSystem()
        {
            using MainWindowTestHost host = new MainWindowTestHost(startupImage: false);
            bool closed = false;
            host.Window.Closed += (_, _) => closed = true;
            host.Window.Show();
            Assert.That(host.Window.RunCommand("ui.settings.open"), Is.True);
            SettingsPage page = host.Window.Settings!;
            page.MountModeCombo.SelectedIndex = page.MountModeCombo.SelectedIndex == 2 ? 0 : 2;
            Assert.That(page.HasChanges, Is.True);

            host.Window.LeaveWithoutAsking();
            host.Window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.That(closed, Is.True);
        }

        private static void Send() => Assert.That(Kill(Environment.ProcessId, SigTerm), Is.Zero);
    }
}
