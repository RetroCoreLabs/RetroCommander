//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Core.Tests -- FileHolders, the helper that names who holds a file in a failure
// message (BUGS.md B12), must name the holder correctly or the message would mislead.

using System;
using System.IO;
using NUnit.Framework;

namespace RetroCommander.Core.Tests
{
    [TestFixture]
    [Platform("Win")]
    public class FileHoldersTests
    {
        private string _file = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _file = Path.Combine(Path.GetTempPath(), "rc_holders_" + Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllBytes(_file, new byte[] { 1, 2, 3 });
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(_file);
        }

        [Test]
        public void WhileThisProcessHoldsAFile_ItIsNamed()
        {
            using (FileStream held = new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.That(FileHolders.Describe(_file), Does.Contain(Environment.ProcessId + " ").And.Contain("(this test process)"));
            }
        }

        [Test]
        public void AFileNobodyHolds_IsReportedAsNone()
        {
            Assert.That(FileHolders.Describe(_file), Is.EqualTo("none"));
        }
    }
}
