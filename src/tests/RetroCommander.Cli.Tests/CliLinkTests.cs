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
    /// --link and --state: the settings a server kind shares between its connections (the COSMOS link),
    /// given on the command line instead of in the window's settings dialog.
    /// </summary>
    [TestFixture]
    public sealed class CliLinkTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc-cli-link-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_dir, true);
        }

        private static async Task<(int Code, string Out, string Err)> Run(params string[] args)
        {
            StringWriter o = new StringWriter();
            StringWriter e = new StringWriter();
            int code = await new CliApp(o, e, null).RunAsync(args);
            return (code, o.ToString(), e.ToString());
        }

        // With no link given, RetroIO's own reason is printed, with how to give it and the settings it takes.
        [Test]
        public async Task NoLink_IsRefused_WithTheSettingsItTakes()
        {
            (int code, _, string err) = await Run("ls", "cosmos://", "--state", _dir);
            Assert.That(code, Is.EqualTo(1), err);
            Assert.That(err, Does.Contain("--link KEY=VALUE"));
            Assert.That(err, Does.Contain("system"));
        }

        // A setting the kind does not take is a wrong command line, named, with the ones it does take.
        [Test]
        public async Task UnknownSetting_IsAWrongCommandLine()
        {
            (int code, _, string err) = await Run("ls", "cosmos://", "--link", "nosuch=1", "--state", _dir);
            Assert.That(code, Is.EqualTo(2), err);
            Assert.That(err, Does.Contain("nosuch"));
            Assert.That(err, Does.Contain("system"));

            (code, _, err) = await Run("ls", "cosmos://", "--link", "system", "--state", _dir);
            Assert.That(code, Is.EqualTo(2), err);
            Assert.That(err, Does.Contain("KEY=VALUE"));
        }

        // A kind with no shared settings refuses --link and --state rather than ignore them.
        [Test]
        public async Task LinkOnAKindWithoutOne_IsRefused()
        {
            string address = "local:///" + _dir.Replace('\\', '/');
            (int code, _, string err) = await Run("ls", address, "--link", "a=b");
            Assert.That(code, Is.EqualTo(2), err);
            Assert.That(err, Does.Contain("--link"));

            (code, _, err) = await Run("ls", address, "--state", _dir);
            Assert.That(code, Is.EqualTo(2), err);
            Assert.That(err, Does.Contain("--state"));
        }

        // Against D100 (RetroCore, HDLC line 2 on TCP 10362), as system 19999: the machines are listed.
        [Test]
        [Explicit("needs D100 running in RetroCore, HDLC line 2 on TCP 10362")]
        [Category("RealNetwork")]
        public async Task D100_IsListed_WithTheLinkOnTheCommandLine()
        {
            (int code, string listed, string err) = await Run(
                "ls", "cosmos://",
                "--link", "system=19999", "--link", "link=hdlc",
                "--link", "hdlc_host=127.0.0.1", "--link", "hdlc_port=10362",
                "--state", _dir);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(listed, Does.Contain("D100"));

            // COSMOS has no folder setting: the address's path is moved into, as on a disk.
            (code, listed, err) = await Run(
                "ls", "cosmos:///D100",
                "--link", "system=19999", "--link", "link=hdlc",
                "--link", "hdlc_host=127.0.0.1", "--link", "hdlc_port=10362",
                "--state", _dir);
            Assert.That(code, Is.EqualTo(0), err);
            Assert.That(listed, Is.Not.Empty);
            Assert.That(listed, Does.Not.Contain("D100/"), "the files of D100, not the machines");
        }

        // What the server answers with a refusal is an error line and exit code 1, not a crash (seen 2026-12-05:
        // D100 refusing to read the never-written RCVER:DATA;2 came out as an unhandled exception). RetroIO
        // 0fcbbae reads that version as no bytes now, so the refusal here is a machine D100's name table does
        // not hold. Without the fix in CliApp it is an unhandled exception too (checked 2026-12-06). copy-in
        // is no good for this: it reports each file's error itself, before the place that was fixed.
        [Test]
        [Explicit("needs D100 running in RetroCore, HDLC line 2 on TCP 10362")]
        [Category("RealNetwork")]
        public async Task D100_AMachineItDoesNotKnow_IsAnErrorNotACrash()
        {
            (int code, string shown, string err) = await Run(
                "ls", "cosmos:///D999",
                "--link", "system=19999", "--link", "link=hdlc",
                "--link", "hdlc_host=127.0.0.1", "--link", "hdlc_port=10362",
                "--state", _dir);
            Assert.That(code, Is.EqualTo(1), shown + err);
            Assert.That(err, Does.StartWith("error: "));
            Assert.That(err, Does.Contain("D999"));
        }

        // A kind with no folder setting takes the address's path as the path inside, not as a setting it
        // would refuse; a kind with one (a folder on this computer) keeps it as its setting.
        [Test]
        public void AFolderInTheAddress_IsThePathInside_WhenTheKindHasNoFolderSetting()
        {
            DiskTarget cosmos = DiskTarget.Parse("cosmos:///D100/SUB");
            Assert.That(cosmos.Disk, Is.EqualTo("cosmos://"));
            Assert.That(cosmos.Path, Is.EqualTo("/D100/SUB"));

            string address = "local:///" + _dir.Replace('\\', '/');
            DiskTarget local = DiskTarget.Parse(address);
            Assert.That(local.Disk, Is.EqualTo(address));
            Assert.That(local.Path, Is.EqualTo("/"));
        }
    }
}
