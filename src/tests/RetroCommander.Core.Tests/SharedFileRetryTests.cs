//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Core.Tests -- SharedFileRetry: an open or delete of a file that another handle
// holds for a moment waits for it (BUGS.md B12, B15); one held for good still fails with Windows'
// own message.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using RetroCommander.Core.Services;
using NUnit.Framework;

namespace RetroCommander.Core.Tests
{
    [TestFixture]
    [Platform("Win")]
    public class SharedFileRetryTests
    {
        private string _file = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _file = Path.Combine(Path.GetTempPath(), "rc_retry_" + Guid.NewGuid().ToString("N") + ".img");
            File.WriteAllBytes(_file, new byte[] { 1, 2, 3 });
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(_file);
        }

        [Test]
        public void AnOpen_WaitsForAHandleThatLetsGoSoon()
        {
            FileStream held = new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            using Timer release = new Timer(_ => held.Dispose(), null, 300, Timeout.Infinite);

            using FileStream opened = SharedFileRetry.Open(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            Assert.That(opened.Length, Is.EqualTo(3));
        }

        [Test]
        public void ADelete_WaitsForAHandleThatLetsGoSoon()
        {
            FileStream held = new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            using Timer release = new Timer(_ => held.Dispose(), null, 300, Timeout.Infinite);

            SharedFileRetry.Delete(_file);

            Assert.That(File.Exists(_file), Is.False);
        }

        [Test]
        public void AFileHeldForGood_StillFails_WithTheSharingViolation_AfterAboutTwoSeconds()
        {
            using FileStream held = new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Stopwatch watch = Stopwatch.StartNew();

            IOException ex = Assert.Throws<IOException>(() =>
                SharedFileRetry.Open(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))!;

            Assert.That(SharedFileRetry.IsHeldByAnother(ex), Is.True, ex.Message);
            Assert.That(watch.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromSeconds(1.9)));
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
        }

        [Test]
        public void AMissingFile_FailsAtOnce()
        {
            string missing = _file + ".missing";
            Stopwatch watch = Stopwatch.StartNew();

            Assert.Throws<FileNotFoundException>(() =>
                SharedFileRetry.Open(missing, FileMode.Open, FileAccess.Read, FileShare.Read));

            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)));
        }
    }
}
