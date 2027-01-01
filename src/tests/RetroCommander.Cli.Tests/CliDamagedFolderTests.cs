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
using RetroCommander.Core.Tests;

namespace RetroCommander.Cli.Tests
{
    /// <summary>
    /// ls on a folder that a damaged disk does not give whole.
    /// </summary>
    [TestFixture]
    public sealed class CliDamagedFolderTests
    {
        [TestCase("/Bad", "one", "warning: files are missing from this list")]
        [TestCase("/Good", "ok", "")]
        public async Task Ls_SaysWhenFilesAreMissing(string folder, string file, string warning)
        {
            string dir = Directory.CreateTempSubdirectory("rc-cli-damage-").FullName;
            try
            {
                string disk = Path.Combine(dir, "disk.adf");
                DamagedAmigaDisk.Create(disk);
                StringWriter o = new StringWriter();
                StringWriter e = new StringWriter();

                Assert.That(await new CliApp(o, e, null).RunAsync(new[] { "ls", disk + ":" + folder }), Is.Zero, e.ToString());
                Assert.That(o.ToString().Trim(), Is.EqualTo(file), "the list itself has only names");
                Assert.That(e.ToString(), warning.Length == 0 ? Is.Empty : Does.StartWith(warning));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
