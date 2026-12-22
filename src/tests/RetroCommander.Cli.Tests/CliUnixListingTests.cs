//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;

namespace RetroCommander.Cli.Tests
{
    /// <summary>
    /// ls -l on a real 2.11BSD root disk shows what ls -l shows there: the mode with its type letter, a device's
    /// major and minor number in place of the size, a link's target after its name.
    /// </summary>
    /// <remarks>
    /// The disk is the one RetroIO's tests use, from the test-image collection RETROIO_TEST_IMAGES names; without
    /// it the tests are skipped. The device numbers are the disk's own /dev/MAKEDEV: "mknod null c 1 2; chmod 666
    /// null".
    /// </remarks>
    [TestFixture]
    public class CliUnixListingTests
    {
        [Test]
        public async Task LsL_OnDev_ShowsTheModeAndMajorAndMinor()
        {
            string output = await LsL("/dev");
            Assert.That(output, Does.Match(@"(?m)^crw-rw-rw-\s+1, 2\s+\S+ \S+\s+null$"), output);
        }

        [Test]
        public async Task LsL_OnTheRoot_ShowsALinkAndItsTarget()
        {
            string output = await LsL("/");
            Assert.That(output, Does.Match(@"(?m)^lrwxrwxrwx\s+12\s+\S+ \S+\s+sys -> /usr/src/sys$"), output);
            Assert.That(output, Does.Match(@"(?m)^drwxr-xr-x\s+<dir>\s+\S+ \S+\s+bin/$"), output);
        }

        [Test]
        public async Task LsL_OnBin_ShowsSetUserId()
        {
            string output = await LsL("/bin");
            Assert.That(output, Does.Match(@"(?m)^-rwsr-xr-x\s+\S+\s+\S+ \S+\s+passwd$"), output);
        }

        private static async Task<string> LsL(string folder)
        {
            string? images = Environment.GetEnvironmentVariable("RETROIO_TEST_IMAGES");
            string disk = Path.Combine(images ?? string.Empty, "bsd", "211bsd-rl02-boot.img");
            if (string.IsNullOrEmpty(images) || !File.Exists(disk))
            {
                Assert.Ignore("RETROIO_TEST_IMAGES does not hold bsd/211bsd-rl02-boot.img");
            }

            // A copy in a folder of the test's own, removed afterwards: opening a disk may write to it, and the
            // collection's disk is never changed.
            string folderOnPc = Path.Combine(Path.GetTempPath(), "RetroCommander UnixListing " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folderOnPc);
            try
            {
                string copy = Path.Combine(folderOnPc, "211bsd.img");
                File.Copy(disk, copy);
                using StringWriter o = new StringWriter();
                using StringWriter e = new StringWriter();
                int code = await new CliApp(o, e).RunAsync(new[] { "ls", "-l", copy + ":" + folder });
                Assert.That(code, Is.EqualTo(0), e.ToString());
                return o.ToString().Replace("\r\n", "\n");
            }
            finally
            {
                Directory.Delete(folderOnPc, recursive: true);
            }
        }
    }
}
