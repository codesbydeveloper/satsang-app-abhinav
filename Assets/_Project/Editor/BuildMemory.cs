using System;
using System.Runtime.InteropServices;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// Free memory before a player build (Android / iOS). Diagnosis 29 Oct 2026: the "ManagedStripped failed" /
    /// "Fatal error in Unity CIL Linker" builds were not a stripping problem. Editor.log showed
    /// "System.IO.IOException: Insufficient system resources exist to complete the requested service ... Out of memory"
    /// inside UnityLinker, and every hs_err_pid*.log in the project root is the Gradle JVM failing with "There is
    /// insufficient memory for the Java Runtime Environment to continue". The PC (7.8 GB RAM) had 0.9 GB of its
    /// 31.8 GB commit limit left (three MySQL servers, Postman, browsers, the Editor and its import workers).
    /// Deleting Library/Bee only seemed to help because memory happened to be free then.
    /// The build now stops at once with this explanation instead of failing minutes later inside the linker, IL2CPP
    /// (e.g. "IL2CPP error for method ... XObject::Annotation") or Gradle.
    /// </summary>
    public static class BuildMemory
    {
        /// <summary>
        /// UnityLinker + IL2CPP + the NDK compiler + the Gradle JVM (default heap 4 GB) need about this much committable
        /// memory at their peak for this project.
        /// </summary>
        public const double MinFreeCommitGb = 4.0;

        /// <summary>The message that stops the build, or null when there is enough memory (or it cannot be read).</summary>
        public static string Problem(double freeCommitGb, double totalRamGb)
        {
            if (freeCommitGb <= 0 || freeCommitGb >= MinFreeCommitGb) return null;
            return $"Not enough free memory for the build: {freeCommitGb:0.0} GB left, about {MinFreeCommitGb:0} GB needed " +
                   $"(this PC: {totalRamGb:0.0} GB RAM). UnityLinker, IL2CPP and Gradle would fail with 'Out of memory' / " +
                   "'Insufficient system resources' (it looks like a stripping error, but it is memory). Close other programs " +
                   "first (local MySQL servers you do not need, Postman, browser tabs, other Unity windows), or enlarge the Windows " +
                   "page file, then build again. Deleting Library/Bee is not needed.";
        }

        /// <summary>Free committable memory and total RAM in GB (Windows); (0, 0) when unknown (other systems: no check).</summary>
        public static (double freeCommitGb, double totalRamGb) Read()
        {
#if UNITY_EDITOR_WIN
            var status = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
            if (GlobalMemoryStatusEx(ref status))
                return (status.ullAvailPageFile / Gb, status.ullTotalPhys / Gb);
#endif
            return (0, 0);
        }

        const double Gb = 1024.0 * 1024.0 * 1024.0;

#if UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatusEx
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;   // the commit limit
            public ulong ullAvailPageFile;   // committable memory left
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
#endif
    }
}
