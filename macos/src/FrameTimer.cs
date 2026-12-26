using System;
using System.Runtime.InteropServices;

// A timer on the main thread that fires on time. macOS lets ordinary run loop timers slip to save power,
// which held a 60 Hz animation at 20 to 30 frames a second.
internal sealed unsafe class FrameTimer
{
    const string Sys = "/usr/lib/libSystem.B.dylib";
    [DllImport(Sys)] static extern IntPtr dispatch_source_create(IntPtr type, nuint handle, nuint mask, IntPtr queue);
    [DllImport(Sys)] static extern void dispatch_source_set_event_handler_f(IntPtr source, delegate* unmanaged<IntPtr, void> call);
    [DllImport(Sys)] static extern void dispatch_source_set_timer(IntPtr source, ulong start, ulong interval, ulong leeway);
    [DllImport(Sys)] static extern ulong dispatch_time(ulong when, long delta);
    [DllImport(Sys)] static extern void dispatch_resume(IntPtr source);

    const ulong Never = ulong.MaxValue;
    readonly IntPtr source;
    double interval;

    public FrameTimer(delegate* unmanaged<IntPtr, void> call)
    {
        IntPtr lib = NativeLibrary.Load(Sys);
        const nuint strict = 1;
        source = dispatch_source_create(NativeLibrary.GetExport(lib, "_dispatch_source_type_timer"), 0, strict, NativeLibrary.GetExport(lib, "_dispatch_main_q"));
        dispatch_source_set_event_handler_f(source, call);
        dispatch_source_set_timer(source, Never, Never, 0);
        dispatch_resume(source);
    }

    // Fires every so many seconds from now on. Keeps its beat when nothing changes.
    public void Every(double seconds)
    {
        if (seconds == interval) return;
        interval = seconds;
        dispatch_source_set_timer(source, dispatch_time(0, (long)(seconds * 1e9)), (ulong)(seconds * 1e9), 0);
    }

    public void Stop()
    {
        interval = 0;
        dispatch_source_set_timer(source, Never, Never, 0);
    }
}
