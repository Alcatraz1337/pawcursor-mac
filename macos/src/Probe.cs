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
    static int kind, fires; static double inside; static bool repeat;
    static Overlay window; static Bitmap bmp;

    [UnmanagedCallersOnly]
    static void Fire(IntPtr t, IntPtr c)
    {
        double a = clock.Elapsed.TotalSeconds;
        fires++;
        if (kind == 1) window.Present(bmp, 100 + fires * 3, 200, 2);          // move and draw
        if (kind == 2) window.Present(bmp, 100, 200, 2);                      // draw in place
        if (kind == 3) window.MoveOnly(100 + fires * 3, 200, 250, 250);       // move
        double used = clock.Elapsed.TotalSeconds - a;
        inside += used;
        if (!repeat) Mac.CFRunLoopTimerSetNextFireDate(t, Mac.CFAbsoluteTimeGetCurrent() + Math.Max(.001, 1 / 60.0 - used));
    }

    public static void Run()
    {
        ObjC.Send(ObjC.Class("NSApplication"), "sharedApplication");
        IntPtr mode = Mac.String("kCFRunLoopDefaultMode");
        window = new Overlay(-2);
        bmp = new Bitmap(500, 500, PixelFormat.Format32bppPArgb);
        foreach (bool r in new[] { false, true })
            for (kind = 0; kind < 4; kind++)
            {
                repeat = r; fires = 0; inside = 0;
                IntPtr t = Mac.CFRunLoopTimerCreate(IntPtr.Zero, Mac.CFAbsoluteTimeGetCurrent(), r ? 1 / 60.0 : 1, 0, 0, &Fire, IntPtr.Zero);
                Mac.CFRunLoopAddTimer(Mac.CFRunLoopGetMain(), t, Mac.CommonModes);
                double a = clock.Elapsed.TotalSeconds;
                while (clock.Elapsed.TotalSeconds - a < 1.5) CFRunLoopRunInMode(mode, .1, 0);
                CFRunLoopTimerInvalidate(t);
                Console.WriteLine("PROBE repeat={0} kind={1}: {2:0} frames/s, {3:0.00} ms inside", r, kind, fires / 1.5, inside / fires * 1000);
            }
        window.Hide();
    }
}
