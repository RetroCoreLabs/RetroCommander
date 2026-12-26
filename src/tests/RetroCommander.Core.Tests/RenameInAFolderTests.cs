//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// A renamed file stays in its folder, on every kind of disk a blank can be made of.
    /// </summary>
    [TestFixture]
    public class RenameInAFolderTests
    {
        // The big hard disks hold the same file systems as the small ones and only take time.
        private const long LargestTried = 40_000_000;

        private static IEnumerable<TestCaseData> Layouts()
        {
            BlankImageChoice[] choices = BlankImageCatalogue.List();
            for (int i = 0; i < choices.Length; i++)
            {
                if (choices[i].Layout.SizeBytes <= LargestTried)
                {
                    yield return new TestCaseData(choices[i]).SetArgDisplayNames(choices[i].Layout.Id);
                }
            }
        }

        [TestCaseSource(nameof(Layouts))]
        public async Task ARenamedFile_StaysInItsFolder(BlankImageChoice choice)
        {
            MemoryStream stream = new MemoryStream();
            choice.Provider.CreateBlank(choice.Layout.Id, new Dictionary<string, string>(), stream);
            stream.Position = 0;
            using IFileSystemDriver driver = choice.Provider.Mount(stream, readOnly: false, choice.Layout.Id);
            string folder = FirstPlaceForFiles(driver);
            try
            {
                string sub = folder.TrimEnd('/') + "/SUB";
                driver.CreateDirectory(sub);
                folder = sub;
            }
            catch (Exception ex) when (ex is NotSupportedException or IOException or ArgumentException or InvalidOperationException)
            {
                // Not every disk has folders; there the top of the disk is the file's folder.
                TestContext.Out.WriteLine("no folder: " + ex.Message);
            }

            DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel("test", driver, "file:///blank");
            await panel.NavigateAsync(folder);
            await panel.CreateFileAsync("OLD.TXT", new MemoryStream(new byte[] { 1, 2, 3 }));
            try
            {
                await panel.RenameAsync(Only(panel), "NEW.TXT");
            }
            catch (NotSupportedException ex)
            {
                Assert.Ignore(driver.FileSystemType + ": " + ex.Message);
            }

            await panel.NavigateAsync(folder);
            Assert.That(Only(panel).Name, Does.StartWith("NEW").IgnoreCase);
        }

        // What the driver reports is what is offered, so it must also be what works.
        [TestCaseSource(nameof(Layouts))]
        public async Task AFolder_IsMadeAndDeleted_WhereTheDiskSaysSo(BlankImageChoice choice)
        {
            MemoryStream stream = new MemoryStream();
            choice.Provider.CreateBlank(choice.Layout.Id, new Dictionary<string, string>(), stream);
            stream.Position = 0;
            using IFileSystemDriver driver = choice.Provider.Mount(stream, readOnly: false, choice.Layout.Id);
            DriverAdapterFileSystemPanel panel = new DriverAdapterFileSystemPanel("test", driver, "file:///blank");
            await panel.NavigateAsync(FirstPlaceForFiles(driver));
            int before = panel.Entries.Count;
            if (PanelAbilities.WhyNot(panel, DriverCapabilities.CreateDirectory, "make a folder") != null)
            {
                Assert.ThrowsAsync(Is.InstanceOf<Exception>(), async () => await panel.CreateDirectoryAsync("SUB"));
                return;
            }

            IFileSystemEntry folder = await panel.CreateDirectoryAsync("SUB");
            Assert.That(PanelAbilities.WhyNot(panel, DriverCapabilities.DeleteDirectory, "delete a folder"), Is.Null);
            await panel.DeleteAsync(folder);
            await panel.RefreshAsync();
            Assert.That(panel.Entries, Has.Count.EqualTo(before), "the folder is gone");
        }

        // The top of the disk, or its first partition when the disk has a partition table.
        private static string FirstPlaceForFiles(IFileSystemDriver driver)
        {
            DirectoryEntry[] top = driver.ListDirectory("/");
            return top.Length == 0 ? "/" : "/" + top[0].Name;
        }

        private static IFileSystemEntry Only(IFileSystemPanel panel)
        {
            Assert.That(panel.Entries, Has.Count.EqualTo(1), "one file in the folder");
            return panel.Entries[0];
        }
    }
}
