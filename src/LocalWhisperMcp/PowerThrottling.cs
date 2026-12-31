using System.Runtime.InteropServices;

namespace LocalWhisperMcp;

/// <summary>Asks Windows to run the server at full speed.</summary>
/// <remarks>
/// Windows can run a process without a window in efficiency mode, with a slower clock and on the
/// efficiency cores of processors that have them. In a test with that mode forced, a transcription
/// with TinyASR took about six times longer. The request only matters while the server works: an idle server uses no CPU.
/// </remarks>
internal static unsafe partial class PowerThrottling
{
    // PROCESS_INFORMATION_CLASS.ProcessPowerThrottling, and the constants of its state.
    private const int ProcessPowerThrottling = 4;
    private const uint CurrentVersion = 1;
    private const uint ExecutionSpeed = 1;

    /// <summary>Gets a value indicating whether Windows accepted the request.</summary>
    public static bool IsDisabled { get; private set; }

    /// <summary>Opts the process out of power throttling. It does nothing outside Windows.</summary>
    /// <returns><see langword="false"/> if Windows refused, as versions before Windows 10 1709 do; otherwise, <see langword="true"/>.</returns>
    public static bool Disable()
    {
        if (!OperatingSystem.IsWindows())
        {
            return true;
        }

        // Controlling the execution speed with an empty state asks for high performance.
        var state = new State { Version = CurrentVersion, ControlMask = ExecutionSpeed, StateMask = 0 };
        IsDisabled = SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, &state, (uint)sizeof(State)) != 0;
        return IsDisabled;
    }

    [LibraryImport("kernel32")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32")]
    private static partial int SetProcessInformation(nint process, int informationClass, State* information, uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }
}
