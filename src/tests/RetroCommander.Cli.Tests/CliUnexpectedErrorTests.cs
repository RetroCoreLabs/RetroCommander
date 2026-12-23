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
    /// An error the command line does not expect ends it with an "error:" line and exit code 1, not an
    /// unhandled exception (BUGS.md B17).
    /// </summary>
    [TestFixture]
    public class CliUnexpectedErrorTests
    {
        /// <summary>
        /// A blank PC/AT hard disk opened whole, at its partition table: seen 2026-12-20 ending the program
        /// with an unhandled divide by zero from RetroIO. Whatever RetroIO throws for it, the command line
        /// prints it as an error.
        /// </summary>
        /// <returns>
        /// The test.
        /// </returns>
        [Test]
        public async Task AWholeBlankAtHardDisk_EndsWithAnErrorLine_NotACrash()
        {
            string folder = Path.Combine(Path.GetTempPath(), "RetroCommander UnexpectedError " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string disk = Path.Combine(folder, "at.img");
                using (StringWriter o = new StringWriter())
                using (StringWriter e = new StringWriter())
                {
                    int made = await new CliApp(o, e).RunAsync(new[] { "new", disk, "--disk", "pc-hd-at-20m" });
                    Assert.That(made, Is.EqualTo(0), e.ToString());
                }

                using StringWriter output = new StringWriter();
                using StringWriter error = new StringWriter();
                int code = await new CliApp(output, error).RunAsync(new[] { "ls", disk });

                Assert.That(code, Is.EqualTo(1), error.ToString());
                Assert.That(error.ToString(), Does.StartWith("error: "));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
