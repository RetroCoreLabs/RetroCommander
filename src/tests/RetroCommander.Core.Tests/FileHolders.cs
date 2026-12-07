//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// RetroCommander.Core.Tests -- which processes have a file open, asked from Windows' Restart Manager
// (RmStartSession / RmRegisterResources / RmGetList, rstrtmgr.dll). Used only to make a failure
// message say who held a file (BUGS.md B12); it never changes what a test checks.

using System;
using System.Runtime.InteropServices;
using System.Text;

namespace RetroCommander.Core.Tests
{
    internal static class FileHolders
    {
        private const int CchRmMaxAppName = 255;
        private const int CchRmMaxSvcName = 63;
        private const int ErrorMoreData = 234;

        /// <summary>
        /// Names the processes that have <paramref name="path"/> open, as "pid name" separated by commas.
        /// </summary>
        /// <param name="path">
        /// The file to ask about.
        /// </param>
        /// <returns>
        /// The list, "none" when Windows reports nobody, or why it could not be asked.
        /// </returns>
        public static string Describe(string path)
        {
            if (!OperatingSystem.IsWindows())
                return "not asked (not Windows)";

            int result = RmStartSession(out uint session, 0, Guid.NewGuid().ToString("N"));
            if (result != 0)
                return "not asked (RmStartSession error " + result + ")";

            try
            {
                result = RmRegisterResources(session, 1, new[] { path }, 0, null, 0, null);
                if (result != 0)
                    return "not asked (RmRegisterResources error " + result + ")";

                uint needed = 0;
                uint count = 0;
                result = RmGetList(session, out needed, ref count, null, out _);
                if (result == 0)
                    return "none";
                if (result != ErrorMoreData)
                    return "not asked (RmGetList error " + result + ")";

                // The list can grow between the call that asks how big it is and the call that reads
                // it (another program opened the file meanwhile; seen 2026-12-07). The second call then
                // answers ERROR_MORE_DATA with the new size, so ask again with that size, a few times.
                RmProcessInfo[] infos = new RmProcessInfo[needed];
                int tries = 0;
                while (true)
                {
                    count = (uint)infos.Length;
                    result = RmGetList(session, out needed, ref count, infos, out _);
                    if (result == 0)
                        break;
                    tries++;
                    if (result != ErrorMoreData || tries >= 5)
                        return "not asked (RmGetList error " + result + " after " + tries + " tries)";
                    infos = new RmProcessInfo[needed + 2];
                }

                StringBuilder text = new StringBuilder();
                for (int i = 0; i < count; i++)
                {
                    if (i > 0)
                        text.Append(", ");
                    text.Append(infos[i].Process.ProcessId).Append(' ').Append(infos[i].AppName);
                    if (infos[i].Process.ProcessId == Environment.ProcessId)
                        text.Append(" (this test process)");
                }

                return count == 0 ? "none" : text.ToString();
            }
            finally
            {
                RmEndSession(session);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RmUniqueProcess
        {
            public int ProcessId;
            public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct RmProcessInfo
        {
            public RmUniqueProcess Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchRmMaxAppName + 1)]
            public string AppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchRmMaxSvcName + 1)]
            public string ServiceShortName;
            public int ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;
            [MarshalAs(UnmanagedType.Bool)]
            public bool Restartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmEndSession(uint pSessionHandle);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFilenames,
            uint nApplications, RmUniqueProcess[]? rgApplications, uint nServices, string[]? rgsServiceNames);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo,
            [In, Out] RmProcessInfo[]? rgAffectedApps, out uint lpdwRebootReasons);
    }
}
