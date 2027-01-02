//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace RetroCommander.Desktop.Services;

/// <summary>
/// Closes the program in order when the system tells it to stop: the normal stop signal (SIGTERM: the kill command,
/// logging out) and Ctrl+C in the terminal it was started from (SIGINT).
/// </summary>
/// <remarks>
/// Without this the process would end at once, before open disk images and server connections are closed.
/// </remarks>
internal sealed class StopSignals : IDisposable
{
    private static readonly TimeSpan s_again = TimeSpan.FromMilliseconds(200);

    private readonly Dispatcher _windowThread;
    private readonly Func<bool> _tryClose;
    private readonly PosixSignalRegistration[] _registrations;
    private bool _stopping;

    /// <summary>
    /// Starts to listen for the signals.
    /// </summary>
    /// <param name="windowThread">
    /// The window's own dispatcher: the signals come on another thread.
    /// </param>
    /// <param name="tryClose">
    /// Closes the program; called on the window's thread. False when it cannot close yet, because a disk is being written:
    /// it is then called again until it can.
    /// </param>
    public StopSignals(Dispatcher windowThread, Func<bool> tryClose)
    {
        _windowThread = windowThread;
        _tryClose = tryClose;
        _registrations = new[]
        {
            PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal),
            PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal),
        };
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        for (int i = 0; i < _registrations.Length; i++)
            _registrations[i].Dispose();
    }

    // Comes on a thread of its own. Cancel: the process is not ended by the system, it ends when the window has closed.
    private void OnSignal(PosixSignalContext context)
    {
        context.Cancel = true;
        _windowThread.Post(Stop);
    }

    private void Stop()
    {
        if (_stopping)
            return;
        _stopping = true;
        if (!_tryClose())
            DispatcherTimer.Run(() => !_tryClose(), s_again);
    }
}
