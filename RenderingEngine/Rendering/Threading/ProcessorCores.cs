using System.Globalization;
using System.Numerics;
using Tooling;

namespace RenderingEngine.Rendering.Threading;

/// <summary>
/// the cores that run more than one thread at a time, and keeping a thread on one of them. Two busy threads on one
/// core slow each other down, and the system does not always keep them apart. Linux and Windows only.
/// AI Assisted
/// </summary>
internal static unsafe partial class ProcessorCores
{
    private const int MaskBits = 64;
    private const int RelationProcessorCore = 0;

    /// <summary>
    /// for each core with two or more logical processors the process may use, a mask of those.
    /// Empty when there is no such core, or when that cannot be found out.
    /// </summary>
    public static ulong[] WithSiblings()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
        {
            return [];
        }

        try
        {
            using Process process = Process.GetCurrentProcess();
            ulong allowed = (nuint)process.ProcessorAffinity;

            return WithSiblings(OperatingSystem.IsLinux() ? LinuxCores(allowed) : WindowsCores(), allowed);
        }
        catch (Exception ex)
        {
            // the threads are then left to the system, which is only slower
            AsyncLogger.Default.AddLog(LogSeverity.Warning, "Could not read the processor cores", ex);
            return [];
        }
    }

    /// <param name="cores">the logical processors of each core. A core can be listed more than once.</param>
    /// <param name="allowed">the logical processors the process may use</param>
    internal static ulong[] WithSiblings(IEnumerable<ulong> cores, ulong allowed) =>
        [.. cores.Select(core => core & allowed).Where(static core => BitOperations.PopCount(core) > 1).Distinct().Order()];

    /// <summary>keeps the calling thread on <paramref name="processors"/>. False when the system refuses or cannot.</summary>
    public static bool TryPinCurrentThread(ulong processors)
    {
        try
        {
            if (OperatingSystem.IsLinux())
            {
                // 0 is the calling thread
                return SchedSetAffinity(0, sizeof(ulong), &processors) == 0;
            }

            return OperatingSystem.IsWindows() && SetThreadAffinityMask(GetCurrentThread(), (nuint)processors) != 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // a worker thread calls this outside its own error handling, so it must not throw
            AsyncLogger.Default.AddLog(LogSeverity.Warning, "Could not keep a thread on its core", ex);
            return false;
        }
    }

    private static IEnumerable<ulong> LinuxCores(ulong allowed)
    {
        for (int cpu = 0; cpu < MaskBits; cpu++)
        {
            if ((allowed & (1UL << cpu)) != 0)
            {
                // a hexadecimal mask, in comma separated groups with the highest first
                string mask = File.ReadAllText($"/sys/devices/system/cpu/cpu{cpu}/topology/thread_siblings").Trim().Replace(",", "");

                yield return ulong.Parse(mask.AsSpan(Math.Max(0, mask.Length - (MaskBits / 4))), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
        }
    }

    private static ulong[] WindowsCores()
    {
        uint length = 0;
        _ = GetLogicalProcessorInformation(null, &length);

        var entries = new ProcessorInformation[length / (uint)sizeof(ProcessorInformation)];

        fixed (ProcessorInformation* entriesPtr = entries)
        {
            if (!GetLogicalProcessorInformation(entriesPtr, &length))
            {
                return [];
            }
        }

        return [.. entries.Where(static e => e.Relationship == RelationProcessorCore).Select(static e => (ulong)e.ProcessorMask)];
    }

#pragma warning disable CS0649  // written by the system
    // SYSTEM_LOGICAL_PROCESSOR_INFORMATION. The union at the end is not read.
    private struct ProcessorInformation
    {
        public nuint ProcessorMask;
        public int Relationship;
        private ulong _union0;
        private ulong _union1;
    }
#pragma warning restore CS0649

    [LibraryImport("libc", EntryPoint = "sched_setaffinity")]
    private static partial int SchedSetAffinity(int pid, nint size, ulong* maskPtr);

    [LibraryImport("kernel32")]
    private static partial nint GetCurrentThread();

    [LibraryImport("kernel32")]
    private static partial nuint SetThreadAffinityMask(nint thread, nuint mask);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLogicalProcessorInformation(ProcessorInformation* bufferPtr, uint* returnedLengthPtr);
}
