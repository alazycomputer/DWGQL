// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Runtime.InteropServices;

namespace QuickLook.Plugin.DWGQL
{
    // Sample private bytes separately for the renderer and the optional snapshot.
    // Only an explicit large-file load can use the additional headroom.
    internal readonly struct RenderBudget
    {
        private const long MiB=1024*1024;
        private const long Normal=2800*MiB;
        private const long Maximum=6144*MiB;
        private const long Reserve=2048*MiB;
        private readonly long limit;
        private RenderBudget(long bytes){limit=bytes;}

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length,Load;
            public long TotalPhysical,AvailablePhysical,TotalPageFile,AvailablePageFile,
                TotalVirtual,AvailableVirtual,Extended;
        }
        [DllImport("kernel32.dll")]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        private static long Available()
        {
            var status=new MemoryStatus{Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
            return GlobalMemoryStatusEx(ref status)
                ? Math.Min(status.AvailablePhysical,status.AvailablePageFile) : 0;
        }

        internal static RenderBudget For(Drawing file)
        {
            if(!Environment.Is64BitProcess || file.Length<=Drawing.AutomaticLimit)
                return new RenderBudget(Normal);
            return new RenderBudget(Math.Max(Normal,Math.Min(Maximum,Available()-Reserve)));
        }

        internal bool Exceeded(long bytes) =>
            bytes>limit || (bytes>Normal && Available()<Reserve);
    }
}
