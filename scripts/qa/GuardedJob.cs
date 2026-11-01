using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace AuraEngine.QaSafety
{
    // Continues draining after the cap to avoid blocking a child on a full pipe.
    // The caller must poll Overflow and stop the owned job; truncation is not success.
    public sealed class BoundedTextCapture
    {
        private readonly TextReader reader;
        private readonly int limit;
        private readonly StringBuilder text;
        private int overflow;
        public bool Overflow => Volatile.Read(ref overflow) != 0;
        public Task Completion { get; private set; }
        public BoundedTextCapture(TextReader reader, int limit)
        {
            this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
            if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit));
            this.limit = limit;
            text = new StringBuilder(Math.Min(limit, 4096));
            Completion = Drain();
        }
        private async Task Drain()
        {
            var buffer = new char[4096];
            int count;
            while ((count = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            {
                var keep = Math.Min(count, limit - text.Length);
                if (keep > 0) text.Append(buffer, 0, keep);
                if (keep < count) Volatile.Write(ref overflow, 1);
            }
        }
        public string GetCompletedText()
        {
            if (!Completion.IsCompleted) throw new InvalidOperationException("Output is not drained.");
            Completion.GetAwaiter().GetResult();
            return text.ToString();
        }
    }
    // A private job is assigned to a trusted, blocked bootstrap before that
    // bootstrap is allowed to create the requested workload.
    public sealed class GuardedJob : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits
        {
            public BasicLimits BasicLimitInformation;
            public IoCounters IoInfo;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct BasicAccounting
        {
            public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime;
            public uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses;
        }
        private sealed class JobHandle : SafeHandleZeroOrMinusOneIsInvalid
        {
            private JobHandle() : base(true) { }
            protected override bool ReleaseHandle() => CloseHandle(handle);
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern JobHandle CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(JobHandle job, int infoClass, ref ExtendedLimits info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(JobHandle job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsProcessInJob(IntPtr process, JobHandle job, out bool result);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(JobHandle job, uint code);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool QueryInformationJobObject(JobHandle job, int infoClass, out BasicAccounting info, uint size, IntPtr returnedSize);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
        private readonly JobHandle handle;
        public GuardedJob()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) throw new PlatformNotSupportedException("Owned job supervision requires Windows.");
            handle = CreateJobObject(IntPtr.Zero, null);
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateJobObject failed.");
            var limits = new ExtendedLimits();
            limits.BasicLimitInformation.LimitFlags = 0x00002000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE; no breakaway flags.
            if (!SetInformationJobObject(handle, 9, ref limits, (uint)Marshal.SizeOf(typeof(ExtendedLimits))))
            {
                var error = new Win32Exception(Marshal.GetLastWin32Error(), "Unable to set job close limit.");
                handle.Dispose();
                throw error;
            }
        }
        public void AssignAndVerify(IntPtr process)
        {
            if (!AssignProcessToJobObject(handle, process)) throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to assign blocked bootstrap to job.");
            bool inJob;
            if (!IsProcessInJob(process, handle, out inJob)) throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to verify bootstrap job membership.");
            if (!inJob) throw new InvalidOperationException("Bootstrap job membership could not be verified.");
        }
        public void Terminate()
        {
            if (!TerminateJobObject(handle, 1)) throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to terminate owned job.");
        }
        public uint ActiveProcesses()
        {
            BasicAccounting info;
            if (!QueryInformationJobObject(handle, 1, out info, (uint)Marshal.SizeOf(typeof(BasicAccounting)), IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to query owned job.");
            return info.ActiveProcesses;
        }
        public void Dispose() { handle.Dispose(); }
    }
}
