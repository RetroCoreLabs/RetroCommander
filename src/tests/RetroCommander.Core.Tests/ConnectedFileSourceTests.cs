//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using NUnit.Framework;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;
using RetroIO.Storage.Core.FileSources;

namespace RetroCommander.Core.Tests;

/// <summary>
/// The reconnect rule of <see cref="ConnectedFileSource"/>: a lost link is opened again once; a
/// read is repeated, a change is not; a failed reopen leaves it disconnected until asked.
/// </summary>
[TestFixture]
public class ConnectedFileSourceTests
{
    private static FileSourceException Lost() => new(FileSourceError.Protocol, "/", "connection reset");

    private static Mock<IFileSource> Source()
    {
        Mock<IFileSource> m = new();
        m.Setup(s => s.Describe()).Returns(new FileSourceDescription { Name = "stand-in", Kind = "test" });
        return m;
    }

    // Closing a connection whose server no longer answers can fail with a network error (an Econet
    // client logs out on close and its wait for the answer times out, as seen on GitHub's build
    // machine). The connection is gone either way, so the new one is still opened.
    [Test]
    public async Task ALostLink_ThatFailsToClose_WithANetworkError_IsStillOpenedAgain()
    {
        Mock<IFileSource> first = Source();
        first.Setup(s => s.ListAsync("/", It.IsAny<CancellationToken>())).ThrowsAsync(Lost());
        first.Setup(s => s.Dispose()).Throws(new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.TimedOut));
        Mock<IFileSource> second = Source();
        second.Setup(s => s.ListAsync("/", It.IsAny<CancellationToken>())).ReturnsAsync(new List<FileMetadata> { new() { Name = "A", Path = "/A" } });
        Queue<IFileSource> opens = new(new[] { first.Object, second.Object });

        using ConnectedFileSource c = await ConnectedFileSource.OpenAsync(_ => Task.FromResult(opens.Dequeue()), "test://host", null);

        IReadOnlyList<FileMetadata> list = await c.ListAsync("/");

        Assert.That(list.Count, Is.EqualTo(1), "the listing came from the new connection");
        Assert.That(c.State, Is.EqualTo(ConnectionState.Connected));
    }

    [Test]
    public async Task ALostLink_IsOpenedAgainOnce_AndAReadIsRepeated()
    {
        Mock<IFileSource> first = Source();
        first.Setup(s => s.ListAsync("/", It.IsAny<CancellationToken>())).ThrowsAsync(Lost());
        Mock<IFileSource> second = Source();
        second.Setup(s => s.ListAsync("/", It.IsAny<CancellationToken>())).ReturnsAsync(new List<FileMetadata> { new() { Name = "A", Path = "/A" } });
        Queue<IFileSource> opens = new(new[] { first.Object, second.Object });
        List<ConnectionState> seen = new();

        using ConnectedFileSource c = await ConnectedFileSource.OpenAsync(_ => Task.FromResult(opens.Dequeue()), "test://host", null);
        c.StateChanged += (_, state, _) => seen.Add(state);

        IReadOnlyList<FileMetadata> list = await c.ListAsync("/");

        Assert.That(list.Count, Is.EqualTo(1), "the listing came from the new connection");
        Assert.That(c.State, Is.EqualTo(ConnectionState.Connected));
        first.Verify(s => s.Dispose(), Times.Once, "the lost connection was closed");
        Assert.That(seen, Is.Empty, "a reconnect that works does not change the state");
    }

    [Test]
    public async Task AChangeCutOff_IsNotRepeated_ButTheNextOperationWorks()
    {
        Mock<IFileSource> first = Source();
        first.Setup(s => s.DeleteAsync("/A", It.IsAny<CancellationToken>())).ThrowsAsync(Lost());
        Mock<IFileSource> second = Source();
        second.Setup(s => s.ListAsync("/", It.IsAny<CancellationToken>())).ReturnsAsync(new List<FileMetadata>());
        Queue<IFileSource> opens = new(new[] { first.Object, second.Object });

        using ConnectedFileSource c = await ConnectedFileSource.OpenAsync(_ => Task.FromResult(opens.Dequeue()), "test://host", null);

        FileSourceException? e = Assert.ThrowsAsync<FileSourceException>(() => c.DeleteAsync("/A"));
        Assert.That(e!.Message, Does.Contain("not repeated"));
        second.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never, "the delete was not done again");

        await c.ListAsync("/");
        Assert.That(c.State, Is.EqualTo(ConnectionState.Connected));
    }

    [Test]
    public async Task AFailedReopen_LeavesItDisconnected_AndRefused_UntilReconnect()
    {
        Mock<IFileSource> first = Source();
        first.Setup(s => s.ListAsync("/", It.IsAny<CancellationToken>())).ThrowsAsync(Lost());
        Mock<IFileSource> later = Source();
        later.Setup(s => s.ListAsync("/", It.IsAny<CancellationToken>())).ReturnsAsync(new List<FileMetadata>());
        int opened = 0;
        Task<IFileSource> Open(CancellationToken _)
        {
            opened++;
            if (opened == 1)
                return Task.FromResult(first.Object);
            if (opened == 2)
                throw new FileSourceException(FileSourceError.Protocol, "/", "no route to host");
            return Task.FromResult(later.Object);
        }

        List<string?> reasons = new();
        using ConnectedFileSource c = await ConnectedFileSource.OpenAsync(Open, "test://host", null);
        c.StateChanged += (_, _, reason) => reasons.Add(reason);

        Assert.ThrowsAsync<FileSourceException>(() => c.ListAsync("/"));
        Assert.That(c.State, Is.EqualTo(ConnectionState.Disconnected));
        Assert.That(reasons, Is.EqualTo(new string?[] { "no route to host" }));

        FileSourceException? refused = Assert.ThrowsAsync<FileSourceException>(() => c.ListAsync("/"));
        Assert.That(refused!.Message, Does.Contain("Reconnect"));
        Assert.That(opened, Is.EqualTo(2), "nothing is tried while disconnected");

        await c.ReconnectAsync();
        Assert.That(c.State, Is.EqualTo(ConnectionState.Connected));
        await c.ListAsync("/");
    }

    [Test]
    public async Task Disconnect_Closes_AndReconnect_OpensAgain_WithTheSameLogins()
    {
        Mock<IFileSource> first = Source();
        Mock<IUserLogin> firstLogin = first.As<IUserLogin>();
        Mock<IFileSource> second = Source();
        Mock<IUserLogin> secondLogin = second.As<IUserLogin>();
        Queue<IFileSource> opens = new(new[] { first.Object, second.Object });

        using ConnectedFileSource c = await ConnectedFileSource.OpenAsync(_ => Task.FromResult(opens.Dequeue()), "test://host", null);
        await c.LogInAsync("/M", "GUEST", "pw");

        c.Disconnect();
        Assert.That(c.State, Is.EqualTo(ConnectionState.Closed));
        first.Verify(s => s.Dispose(), Times.Once);
        Assert.ThrowsAsync<FileSourceException>(() => c.ListAsync("/"));

        await c.ReconnectAsync();
        Assert.That(c.State, Is.EqualTo(ConnectionState.Connected));
        secondLogin.Verify(l => l.LogInAsync("/M", "GUEST", "pw", It.IsAny<CancellationToken>()), Times.Once, "the login was given again");
    }

    [Test]
    public async Task AWriteIsPassedOn_WithItsBytes()
    {
        Mock<IFileSource> first = Source();
        using ConnectedFileSource c = await ConnectedFileSource.OpenAsync(_ => Task.FromResult(first.Object), "test://host", null);
        using MemoryStream content = new(new byte[] { 1, 2, 3 });

        await c.WriteAsync("/X", content);

        first.Verify(s => s.WriteAsync("/X", content, null, It.IsAny<CancellationToken>()), Times.Once);
    }
}
