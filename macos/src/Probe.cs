using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Temporary: which part of showing a frame delays the next timer.
static unsafe class Probe
{
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")] static extern int CFRunLoopRunInMode(IntPtr mode, double s, byte once);
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")] static extern void CFRunLoopTimerInvalidate(IntPtr t);
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static int kind, fires;
    static Overlay window; static Bitmap bmp;

    const string Sys = "/usr/lib/libSystem.B.dylib";
    [DllImport(Sys)] static extern IntPtr dispatch_source_create(IntPtr type, nuint handle, nuint mask, IntPtr queue);
    [DllImport(Sys)] static extern void dispatch_source_set_event_handler_f(IntPtr s, delegate* unmanaged<IntPtr, void> f);
    [DllImport(Sys)] static extern void dispatch_source_set_timer(IntPtr s, ulong start, ulong interval, ulong leeway);
    [DllImport(Sys)] static extern void dispatch_resume(IntPtr s);
    [DllImport(Sys)] static extern void dispatch_source_cancel(IntPtr s);
    static double target; static int mode;

    static void Work()
    {
        fires++;
        if (kind == 1) window.Present(bmp, 100 + fires * 3, 200, 2);
    }
    [UnmanagedCallersOnly] static void Dispatched(IntPtr c) { Work(); }
    [UnmanagedCallersOnly]
    static void Fire(IntPtr t, IntPtr c)
    {
        Work();
        double now = Mac.CFAbsoluteTimeGetCurrent();
        target = mode == 0 ? now + 1 / 60.0 : Math.Max(now + .001, target + 1 / 60.0); // from now, or on a fixed grid
        Mac.CFRunLoopTimerSetNextFireDate(t, target);
    }

    public static void Run()
    {
        ObjC.Send(ObjC.Class("NSApplication"), "sharedApplication");
        IntPtr loop = Mac.String("kCFRunLoopDefaultMode");
        window = new Overlay(-2);
        bmp = new Bitmap(500, 500, PixelFormat.Format32bppPArgb);
        IntPtr lib = NativeLibrary.Load(Sys);
        foreach (bool critical in new[] { false, true })
        {
            if (critical)
            {
                IntPtr why = ObjC.Text("probe");
                ObjC.Send(ObjC.Send(ObjC.Send(ObjC.Class("NSProcessInfo"), "processInfo"), "beginActivityWithOptions:reason:", (IntPtr)0xFF00EFFFFFL, why), "retain");
            }
            for (mode = 0; mode < 3; mode++)
                for (kind = 0; kind < 2; kind++)
                {
                    fires = 0;
                    IntPtr t;
                    target = Mac.CFAbsoluteTimeGetCurrent();
                    if (mode < 2)
                    {
                        t = Mac.CFRunLoopTimerCreate(IntPtr.Zero, target, 1, 0, 0, &Fire, IntPtr.Zero);
                        Mac.CFRunLoopAddTimer(Mac.CFRunLoopGetMain(), t, Mac.CommonModes);
                    }
                    else
                    {
                        t = dispatch_source_create(NativeLibrary.GetExport(lib, "_dispatch_source_type_timer"), 0, 1, NativeLibrary.GetExport(lib, "_dispatch_main_q")); // strict
                        dispatch_source_set_event_handler_f(t, &Dispatched);
                        dispatch_source_set_timer(t, 0, 16666667, 0);
                        dispatch_resume(t);
                    }
                    double a = clock.Elapsed.TotalSeconds;
                    while (clock.Elapsed.TotalSeconds - a < 1.5) CFRunLoopRunInMode(loop, .1, 0);
                    if (mode < 2) CFRunLoopTimerInvalidate(t); else dispatch_source_cancel(t);
                    Console.WriteLine("PROBE critical={0} timer={1} drawing={2}: {3:0} frames/s", critical, new[] { "from-now", "grid", "strict" }[mode], kind == 1, fires / 1.5);
                }
        }
        window.Hide();
    }
}
