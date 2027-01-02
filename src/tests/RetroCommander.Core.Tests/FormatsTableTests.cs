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
    /// The table of src/docs/formats.md is made from RetroIO's own descriptions of each
    /// format (<see cref="SupportedFormats.MarkdownTable"/>, also printed by
    /// <c>retrocommander formats --markdown</c>). When a format is added, or a format learns to
    /// write, this test fails until that page is updated with that command's output.
    /// </summary>
    public class FormatsTableTests
    {
        private const string Start = "<!-- generated: retrocommander formats --markdown; FormatsTableTests fails when this differs -->\n";
        private const string End = "<!-- end of generated table -->";

        [Test]
        public void TheFormatsPage_HasTheTableTheFormatListMakes()
        {
            string page = File.ReadAllText(FormatsPagePath()).Replace("\r\n", "\n", StringComparison.Ordinal);
            int start = page.IndexOf(Start, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "src/docs/formats.md has the start marker of the generated table");
            start += Start.Length;
            int end = page.IndexOf(End, start, StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "src/docs/formats.md has the end marker of the generated table");

            string onPage = page.Substring(start, end - start);
            Assert.That(onPage, Is.EqualTo(SupportedFormats.MarkdownTable()),
                "the table in src/docs/formats.md is out of date: put the output of 'retrocommander formats --markdown' between the two markers");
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

        // src/docs/formats.md: looked for in the first folder above the test's own that holds docs/formats.md.
        private static string FormatsPagePath()
        {
            DirectoryInfo? folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (folder != null)
            {
                string page = Path.Combine(folder.FullName, "docs", "formats.md");
                if (File.Exists(page))
                {
                    return page;
                }
                folder = folder.Parent;
            }
            Assert.Fail("no docs/formats.md above " + TestContext.CurrentContext.TestDirectory);
            return string.Empty;
        }
    }
}
