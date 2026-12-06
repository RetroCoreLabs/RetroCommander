//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// CopyOptions.StripTextParity reaches RetroIO's FileCopy through SmartFileOperations: copied out
// of a real NDFS image into a host folder, an even-parity text file loses bit 7 and its .xat holds
// the parity key; a mixed file is copied unchanged with RetroIO's note; and a copy back onto the
// disk puts the parity back from the key, with no option.

using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Operations;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Ndfs.Creation;
using RetroIO.Storage.Ndfs.Drivers;

namespace RetroCommander.Core.Tests
{
    [TestFixture]
    [Category("NDFS")]
    public class TextParityCopyTests
    {
        private string _dir = string.Empty;
        private FileStream? _image;
        private DriverAdapterFileSystemPanel? _disk;
        private NativeFileSystemPanel? _host;

        [SetUp]
        public async Task SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc_parity_" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
            string path = Path.Combine(_dir, "parity.img");
            NdfsImageCreator.CreateImageFromTemplate(path, NdfsImageTemplate.Floppy12MB, directoryName: "PARITY", bootLoaderType: NdfsBootLoaderType.Floppy);
            _image = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
            NdfsDriver driver = new NdfsDriver();
            driver.Mount(_image, readOnly: false);
            _disk = new DriverAdapterFileSystemPanel("ndfs", driver, "ndfs:///parity.img");
            await _disk.RefreshAsync();
            await _disk.CreateDirectoryAsync("text");
            await _disk.NavigateAsync("/TEXT");

            string hostDir = Path.Combine(_dir, "host");
            Directory.CreateDirectory(hostDir);
            _host = new NativeFileSystemPanel("host", hostDir);
        }

        [TearDown]
        public void TearDown()
        {
            _disk?.Dispose();
            _image?.Dispose();
            try
            {
                if (Directory.Exists(_dir))
                    Directory.Delete(_dir, recursive: true);
            }
            catch (IOException)
            {
                // A file still held open by the system; the temp folder is left for the OS.
            }
        }

        [Test]
        public async Task StripOn_EvenParityText_IsStrippedAndTheKeyIsInTheSideFile()
        {
            byte[] plain = "HELLO, SINTRAN\r\n"u8.ToArray();
            IFileSystemEntry source = await PutOnDiskAsync("hello.symb", WithEvenParity(plain));

            Assert.That(SmartFileOperations.CanStripTextParity(source, _host!), Is.True, "out of NDFS into a host folder the option applies");

            CopyResult result = await new SmartFileOperations().CopyAsync(source, _host!,
                new CopyOptions { Overwrite = true, PreserveNdfsMetadataOnExport = false, StripTextParity = true });

            Assert.That(result.Success, Is.True, result.ErrorMessage);
            Assert.That(result.ParityNote, Is.Null.Or.Empty);
            Assert.That(File.ReadAllBytes(Path.Combine(_host!.CurrentPath, "HELLO.SYMB")), Is.EqualTo(plain));
            string xat = File.ReadAllText(Path.Combine(_host.CurrentPath, "HELLO.SYMB.xat"));
            Assert.That(xat, Does.Contain("ndfs.parity"), "the side file holds the key even with the metadata export off");
        }

        [Test]
        public async Task StripOff_EvenParityText_IsCopiedByteForByte()
        {
            byte[] stored = WithEvenParity("HELLO\r\n"u8.ToArray());
            IFileSystemEntry source = await PutOnDiskAsync("same.symb", stored);

            CopyResult result = await new SmartFileOperations().CopyAsync(source, _host!, new CopyOptions { Overwrite = true });

            Assert.That(result.Success, Is.True, result.ErrorMessage);
            Assert.That(File.ReadAllBytes(Path.Combine(_host!.CurrentPath, "SAME.SYMB")), Is.EqualTo(stored));
        }

        [Test]
        public async Task StripOn_MixedFile_IsCopiedUnchanged_AndTheNoteReachesTheBatch()
        {
            // 'A' (0x41) has even parity with bit 7 clear; 'C' (0x43) has odd parity with bit 7 clear.
            byte[] mixed = { 0x41, 0x43, 0x0D, 0x0A };
            IFileSystemEntry source = await PutOnDiskAsync("mixed.data", mixed);

            BatchOperationResult batch = await new SmartFileOperations().CopyManyAsync(new[] { source }, _host!,
                new CopyOptions { Overwrite = true, StripTextParity = true });

            Assert.That(batch.AllSucceeded, Is.True, string.Join("; ", batch.ErrorMessages));
            Assert.That(File.ReadAllBytes(Path.Combine(_host!.CurrentPath, "MIXED.DATA")), Is.EqualTo(mixed));
            Assert.That(batch.ParityNotes.Count, Is.EqualTo(1));
            Assert.That(batch.ParityNotes[0], Does.Contain("even parity"));
        }

        [Test]
        public async Task CopyBack_FromTheSideFileKey_PutsTheParityBack()
        {
            byte[] plain = "ROUND TRIP\r\n"u8.ToArray();
            byte[] stored = WithEvenParity(plain);
            IFileSystemEntry source = await PutOnDiskAsync("trip.symb", stored);
            SmartFileOperations ops = new SmartFileOperations();
            CopyResult outward = await ops.CopyAsync(source, _host!, new CopyOptions { Overwrite = true, StripTextParity = true });
            Assert.That(outward.Success, Is.True, outward.ErrorMessage);

            await _disk!.NavigateAsync("/");
            await _disk.CreateDirectoryAsync("back");
            await _disk.NavigateAsync("/BACK");
            await _host!.RefreshAsync();
            IFileSystemEntry hostCopy = Find(_host, "TRIP.SYMB");
            Assert.That(SmartFileOperations.CanStripTextParity(hostCopy, _disk), Is.False, "into the disk the option does not apply");

            CopyResult back = await ops.CopyAsync(hostCopy, _disk, new CopyOptions { Overwrite = true });

            Assert.That(back.Success, Is.True, back.ErrorMessage);
            await _disk.RefreshAsync();
            using Stream read = await Find(_disk, "TRIP:SYMB").OpenReadAsync();
            using MemoryStream all = new MemoryStream();
            await read.CopyToAsync(all);
            Assert.That(all.ToArray(), Is.EqualTo(stored));
        }

        // A host copy whose side file asks for parity back, but which now holds a byte with bit 7
        // set, is refused before anything is written: the disk gets no half-done file.
        [Test]
        public async Task CopyBack_OfAFileWithABit7Byte_IsRefused_BeforeAnythingIsWritten()
        {
            IFileSystemEntry source = await PutOnDiskAsync("bad.symb", WithEvenParity("FINE\r\n"u8.ToArray()));
            SmartFileOperations ops = new SmartFileOperations();
            CopyResult outward = await ops.CopyAsync(source, _host!, new CopyOptions { Overwrite = true, StripTextParity = true });
            Assert.That(outward.Success, Is.True, outward.ErrorMessage);
            File.WriteAllBytes(Path.Combine(_host!.CurrentPath, "BAD.SYMB"), new byte[] { 0x46, 0xC9, 0x0D, 0x0A });

            await _disk!.NavigateAsync("/");
            await _disk.CreateDirectoryAsync("back");
            await _disk.NavigateAsync("/BACK");
            await _host.RefreshAsync();

            CopyResult back = await ops.CopyAsync(Find(_host, "BAD.SYMB"), _disk, new CopyOptions { Overwrite = true });

            Assert.That(back.Success, Is.False, "a bit-7 byte cannot take parity back");
            await _disk.RefreshAsync();
            for (int i = 0; i < _disk.Entries.Count; i++)
                Assert.That(_disk.Entries[i].Name, Does.Not.StartWith("BAD"), "nothing reached the disk");
        }

        // The copy is never opened again after it is written (BUGS.md B10): a program outside the
        // process may hold a just-written file, and once it did, the copy failed. Here the host
        // folder holds every file it writes with nobody else allowed in, as such a program would.
        // Taking the parity off, and setting the times, must then still work, side file included.
        [Test]
        public async Task StripOn_TheCopyIsNeverOpenedAgain_EvenWhileSomethingHoldsIt()
        {
            byte[] plain = "HELD, SINTRAN\r\n"u8.ToArray();
            IFileSystemEntry source = await PutOnDiskAsync("held.symb", WithEvenParity(plain));
            using HoldingPanel holding = new HoldingPanel(_host!.CurrentPath);

            CopyResult outward = await new SmartFileOperations().CopyAsync(source, holding, new CopyOptions { Overwrite = true, StripTextParity = true });

            Assert.That(outward.Success, Is.True, outward.ErrorMessage);
            holding.Release();
            Assert.That(File.ReadAllBytes(Path.Combine(_host.CurrentPath, "HELD.SYMB")), Is.EqualTo(plain), "written once, parity off");
            string side = File.ReadAllText(Path.Combine(_host.CurrentPath, "HELD.SYMB.xat"));
            Assert.That(side, Does.Contain("true"), "the side file says the parity was taken off: " + side);
        }

        // A host folder that, straight after writing a file, opens it with FileShare.None and keeps it.
        private sealed class HoldingPanel : NativeFileSystemPanel, IDisposable
        {
            private readonly System.Collections.Generic.List<FileStream> _held = new System.Collections.Generic.List<FileStream>();

            public HoldingPanel(string folder)
                : base("host", folder)
            {
            }

            public override async Task<IFileSystemEntry> CreateFileAsync(string name, Stream content, IPropertyBag? properties = null, System.Threading.CancellationToken cancellationToken = default)
            {
                IFileSystemEntry entry = await base.CreateFileAsync(name, content, properties, cancellationToken);
                _held.Add(new FileStream(entry.FullPath, FileMode.Open, FileAccess.Read, FileShare.None));
                return entry;
            }

            public void Release()
            {
                for (int i = 0; i < _held.Count; i++)
                    _held[i].Dispose();
                _held.Clear();
            }

            public void Dispose()
            {
                Release();
            }
        }

        private async Task<IFileSystemEntry> PutOnDiskAsync(string name, byte[] content)
        {
            using (MemoryStream src = new MemoryStream(content))
            {
                await _disk!.CreateFileAsync(name, src);
            }

            await _disk!.RefreshAsync();
            return Find(_disk, name.ToUpperInvariant().Replace('.', ':'));
        }

        private static IFileSystemEntry Find(IFileSystemPanel panel, string name)
        {
            for (int i = 0; i < panel.Entries.Count; i++)
            {
                if (string.Equals(panel.Entries[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return panel.Entries[i];
            }

            Assert.Fail(name + " is not listed in " + panel.CurrentPath);
            return null!;
        }

        // Each byte with bit 7 set when its low seven bits have an odd number of ones, so every
        // byte has even parity, as SINTRAN stores text.
        private static byte[] WithEvenParity(byte[] plain)
        {
            byte[] stored = new byte[plain.Length];
            for (int i = 0; i < plain.Length; i++)
            {
                int ones = System.Numerics.BitOperations.PopCount((uint)(plain[i] & 0x7F));
                stored[i] = (byte)((plain[i] & 0x7F) | ((ones & 1) << 7));
            }

            return stored;
        }
    }
}
