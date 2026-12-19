//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using NUnit.Framework;
using RetroCommander.Core.Services;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// The README's "Supported filesystems" table is made from RetroIO's own descriptions of each
    /// format (<see cref="SupportedFormats.MarkdownTable"/>, also printed by
    /// <c>retrocommander-cli formats --markdown</c>). When a format is added, or a format learns to
    /// write, this test fails until the README is updated with that command's output.
    /// </summary>
    public class FormatsTableTests
    {
        private const string Start = "<!-- generated: retrocommander-cli formats --markdown; FormatsTableTests fails when this differs -->\n";
        private const string End = "<!-- end of generated table -->";

        [Test]
        public void TheReadmeTable_IsTheTableTheFormatListMakes()
        {
            string readme = File.ReadAllText(ReadmePath()).Replace("\r\n", "\n", StringComparison.Ordinal);
            int start = readme.IndexOf(Start, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "the README has the start marker of the generated table");
            start += Start.Length;
            int end = readme.IndexOf(End, start, StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "the README has the end marker of the generated table");

            string inReadme = readme.Substring(start, end - start);
            Assert.That(inReadme, Is.EqualTo(SupportedFormats.MarkdownTable()),
                "the README's table is out of date: put the output of 'retrocommander-cli formats --markdown' between the two markers");
        }

        [Test]
        public void TheTable_HasOneRowPerFormat()
        {
            string table = SupportedFormats.MarkdownTable();
            int lines = 0;
            for (int i = 0; i < table.Length; i++)
            {
                if (table[i] == '\n')
                {
                    lines++;
                }
            }
            Assert.That(lines, Is.EqualTo(SupportedFormats.List().Length + 2), "a header line, a rule line, and one line per format");
        }

        // The repository's README.md: the first folder above the test's own that holds both it and
        // the src folder.
        private static string ReadmePath()
        {
            DirectoryInfo? folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (folder != null)
            {
                string readme = Path.Combine(folder.FullName, "README.md");
                if (File.Exists(readme) && Directory.Exists(Path.Combine(folder.FullName, "src")))
                {
                    return readme;
                }
                folder = folder.Parent;
            }
            Assert.Fail("no README.md with a src folder beside it above " + TestContext.CurrentContext.TestDirectory);
            return string.Empty;
        }
    }
}
