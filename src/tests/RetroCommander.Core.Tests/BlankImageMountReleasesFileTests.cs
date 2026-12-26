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
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Tests
{
    /// <summary>
    /// Closing a disk opened through a driver's Mount must close the disk file, or the file stays
    /// locked after it is unmounted (seen first as a locked image after a retrocommander-cli run).
    /// </summary>
    [TestFixture]
    public sealed class BlankImageMountReleasesFileTests
    {
        [Test]
        public void EveryLayout_DisposingTheDriver_ClosesTheFile()
        {
            string dir = Path.Combine(Path.GetTempPath(), "rc-release-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            System.Text.StringBuilder locked = new System.Text.StringBuilder();
            try
            {
                BlankImageChoice[] all = BlankImageCatalogue.List();
                for (int i = 0; i < all.Length; i++)
                {
                    string path = Path.Combine(dir, i + all[i].Layout.Extension);
                    BlankImageCatalogue.Create(all[i], new System.Collections.Generic.Dictionary<string, string>(), path);
                    FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
                    IFileSystemDriver driver = all[i].Provider.Mount(stream, false, all[i].Layout.Id);
                    driver.Dispose();
                    // A program outside this process (most likely the virus scanner, BUGS.md B7) may hold a
                    // newly written file for a few milliseconds, so the file gets up to 2 seconds to be free
                    // (Ronny, 2026-12-05). A handle this code leaves open is still held after that and fails.
                    string? held = HeldAfter(path, 2000);
                    if (held != null)
                    {
                        locked.Append(' ').Append(all[i].Layout.Id)
                            .Append(" (").Append(held).Append("; held by: ").Append(Holders(path)).Append(')');
                        stream.Dispose();
                    }

                    // All blank disks together are several GB, too much to keep at once.
                    File.Delete(path);
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
            Assert.That(locked.ToString(), Is.Empty, "still open after the driver was disposed:");
        }

        // Tries to open the file with nobody else allowed in, every 50 ms for up to the given time; null once it
        // opens, otherwise Windows' message from the last try.
        private static string? HeldAfter(string path, int milliseconds)
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    using FileStream again = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    return null;
                }
                catch (IOException ex)
                {
                    if (clock.ElapsedMilliseconds >= milliseconds)
                    {
                        return ex.Message.Trim();
                    }
                }

                System.Threading.Thread.Sleep(50);
            }
        }

        // The processes Windows says hold the file, by name and id (the Restart Manager, which is what
        // Explorer asks when a file is in use); "this test" when it is this process. Windows only.
        private static string Holders(string path)
        {
            if (!OperatingSystem.IsWindows())
            {
                return "not known (Windows only)";
            }

            int result = RmStartSession(out uint session, 0, Guid.NewGuid().ToString());
            if (result != 0)
            {
                return "not known (RmStartSession " + result + ")";
            }

            try
            {
                result = RmRegisterResources(session, 1, new[] { path }, 0, null, 0, null);
                if (result != 0)
                {
                    return "not known (RmRegisterResources " + result + ")";
                }

                uint needed = 0;
                uint count = 0;
                RM_PROCESS_INFO[]? info = null;
                result = RmGetList(session, out needed, ref count, null, out _);
                if (result == 234)
                {
                    info = new RM_PROCESS_INFO[needed];
                    count = needed;
                    result = RmGetList(session, out needed, ref count, info, out _);
                }

                if (result != 0)
                {
                    return "not known (RmGetList " + result + ")";
                }

                if (count == 0 || info == null)
                {
                    return "nobody any more";
                }

                System.Text.StringBuilder names = new System.Text.StringBuilder();
                int self = Environment.ProcessId;
                for (int i = 0; i < count; i++)
                {
                    int pid = info[i].Process.dwProcessId;
                    names.Append(i > 0 ? ", " : string.Empty)
                        .Append(pid == self ? "this test" : info[i].strAppName)
                        .Append(" (").Append(pid).Append(')');
                }

                return names.ToString();
            }
            finally
            {
                RmEndSession(session);
            }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RM_UNIQUE_PROCESS
        {
            public int dwProcessId;
            public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private struct RM_PROCESS_INFO
        {
            public RM_UNIQUE_PROCESS Process;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strAppName;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 64)]
            public string strServiceShortName;
            public int ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
            public bool bRestartable;
        }

        [System.Runtime.InteropServices.DllImport("rstrtmgr.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

        [System.Runtime.InteropServices.DllImport("rstrtmgr.dll")]
        private static extern int RmEndSession(uint pSessionHandle);

        [System.Runtime.InteropServices.DllImport("rstrtmgr.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFilenames, uint nApplications, RM_UNIQUE_PROCESS[]? rgApplications, uint nServices, string[]? rgsServiceNames);

        [System.Runtime.InteropServices.DllImport("rstrtmgr.dll")]
        private static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo, [System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] RM_PROCESS_INFO[]? rgAffectedApps, out uint lpdwRebootReasons);
    }
}
