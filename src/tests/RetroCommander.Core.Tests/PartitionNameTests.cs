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
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;
using RetroIO.Storage.Formats;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// What a partition is called is the driver's to say: the name after # in an address goes to the
    /// driver as written, so a table that names its partitions (an Amiga disk's DH0) needs no change here.
    /// </summary>
    [TestFixture]
    public class PartitionNameTests
    {
        private string _image = string.Empty;
        private NamedPartitionProvider _provider = null!;
        private VolumeProviderFactory _factory = null!;

        [SetUp]
        public void SetUp()
        {
            _image = Path.Combine(Path.GetTempPath(), "rc-partition-" + Guid.NewGuid().ToString("N") + ".named");
            File.WriteAllBytes(_image, new byte[1024]);
            _provider = new NamedPartitionProvider();
            DriverFactory drivers = new DriverFactory();
            drivers.Register(_provider);
            _factory = new VolumeProviderFactory(null, drivers);
        }

        [TearDown]
        public void TearDown() => File.Delete(_image);

        [TestCase("DH0")]
        [TestCase("Work")]
        public async Task ANameTheDriverKnows_IsSelected(string name)
        {
            using IDisposable panel = (IDisposable)await _factory.CreatePanelAsync(Address(name));
            Assert.That(_provider.Last!.CurrentPartition, Is.EqualTo(name));
        }

        [Test]
        public void ANameTheDriverDoesNotKnow_IsRefusedByName()
        {
            ArgumentException? error = Assert.ThrowsAsync<ArgumentException>(async () => await _factory.CreatePanelAsync(Address("DH7")));
            Assert.That(error!.Message, Does.Contain("DH7"));
            Assert.That(_provider.Last!.Mounted, Is.False, "the disk is not opened on some other partition");
        }

        [Test]
        public async Task Raw_AndNoName_OpenTheWholeDisk()
        {
            using (IDisposable raw = (IDisposable)await _factory.CreatePanelAsync(Address("raw")))
            {
                Assert.That(_provider.Last!.Raw, Is.True);
            }

            using IDisposable none = (IDisposable)await _factory.CreatePanelAsync(Address(null));
            Assert.That(_provider.Last!.Raw, Is.True);
        }

        // A # in the file's own name is not the start of a partition; the one after it is.
        [TestCase(null, "Disk #1.named")]
        [TestCase("DH0", "Disk #1.named")]
        public async Task AHashInTheFileName_IsNotAPartition(string? partition, string fileName)
        {
            string folder = Directory.CreateDirectory(_image + ".dir").FullName;
            try
            {
                string image = Path.Combine(folder, fileName);
                File.Copy(_image, image);
                string address = "file:///" + image.Replace('\\', '/') + (partition == null ? string.Empty : "#" + partition);
                using IDisposable panel = (IDisposable)await _factory.CreatePanelAsync(address);
                Assert.That(_provider.Last!.CurrentPartition, Is.EqualTo(partition));
                Assert.That(_provider.Last!.Raw, Is.EqualTo(partition == null));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        private string Address(string? partition) =>
            "file:///" + _image.Replace('\\', '/') + (partition == null ? string.Empty : "#" + partition);

        // A made-up format whose partitions have names, as no driver of RetroIO has today.
        private sealed class NamedPartitionProvider : IFileSystemDriverProvider
        {
            public NamedPartitionDriver? Last { get; private set; }

            public string FileSystemType => "NAMED";

            public string Description => "Test disk with named partitions";

            public float DetectConfidence(DetectionHints hints) => 1.0f;

            public IFileSystemDriver CreateDriver() => Last = new NamedPartitionDriver();
        }

        private sealed class NamedPartitionDriver : IFileSystemDriver, IPartitionProvider
        {
            private Stream? _stream;

            public bool Raw { get; private set; }

            public bool Mounted => _stream != null;

            public string? CurrentPartition { get; private set; }

            public string FileSystemType => "NAMED";

            public string ExtensionSeparator => ".";

            public string VolumeLabel => string.Empty;

            public DriverCapabilities Capabilities => default;

            public bool CanRead => true;

            public bool CanWrite => false;

            public bool HasBlockAccess => false;

            public bool SupportsPartitions() => true;

            public IReadOnlyList<PartitionMetadata> ListPartitions() => Array.Empty<PartitionMetadata>();

            public bool SelectPartition(string partitionId)
            {
                if (partitionId != "DH0" && partitionId != "Work")
                {
                    return false;
                }

                CurrentPartition = partitionId;
                return true;
            }

            public void SetRawMode() => Raw = true;

            public void Mount(Stream imageStream, bool readOnly) => _stream = imageStream;

            public DirectoryEntry[] ListDirectory(string path) => Array.Empty<DirectoryEntry>();

            public FileMetadata? GetMetadata(string path) => null;

            public BlockDeviceInfo? GetBlockDeviceInfo() => null;

            public byte[] ReadFile(string path) => throw new NotSupportedException();

            public void WriteFile(string path, byte[] data) => throw new NotSupportedException();

            public void DeleteFile(string path) => throw new NotSupportedException();

            public int ReadBlock(BlockAddress address, Span<byte> buffer) => throw new NotSupportedException();

            public void WriteBlock(BlockAddress address, ReadOnlySpan<byte> data) => throw new NotSupportedException();

            public void Dispose() => _stream?.Dispose();
        }
    }
}
