using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

// `PawCursor --self-test <folder>`: the shared motion checks, pictures of everything that is drawn, then
// about 20 seconds of the real app led by simulated input. Settings are neither read nor written.
sealed class SelfTest
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    static Bitmap Canvas(int w, int h, out Graphics g)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        g = Graphics.FromImage(b);
        g.Clear(Color.FromArgb(240, 238, 232));
        return b;
    }

    static int Painted(Bitmap b)
    {
        int n = 0;
        for (int y = 0; y < b.Height; y += 3)
            for (int x = 0; x < b.Width; x += 3)
                if (b.GetPixel(x, y).A > 120) n++;
        return n;
    }

    public static void Offline(string folder)
    {
        Directory.CreateDirectory(folder);
        MotionChecks.Verify();
        Locale.VerifyAll(12, 12);
        Console.WriteLine("shared motion and language checks passed");

        Graphics g;
        const int cell = 260;
        // One row per action, and all coats sitting.
        string[] shots = { "sit", "wash", "knead", "pawBoth", "meow", "purr360", "spinFall", "roll", "sleep", "pounce", "loading", "wake" };
        using (var sheet = Canvas(cell * 6, cell * 4, out g))
        using (var model = new Cat(3))
        using (var frame = new Bitmap(cell, cell, PixelFormat.Format32bppPArgb))
        {
            for (int i = 0; i < 24; i++)
            {
                bool action = i >= 12;
                var cat = new Kitten();
                for (int k = 0; k < 40; k++)
                    cat.Step(new FrameInput { time = 1 + k / 30.0, dt = 1 / 30.0, reset = k == 0, x = 400, y = 400, width = 800, height = 800, unit = 1.16, demo = k == 4 ? action ? shots[i - 12] : "sit" : "" });
                unsafe { new Span<byte>((void*)frame.Pixels, cell * cell * 4).Clear(); }
                using (var fg = Graphics.FromImage(frame))
                    model.DrawDirect(frame.Pixels, cell, fg, cell * .5f, cell * .72f, 1.9f, action ? 6 : i, cat.pose, 2.3);
                Require(Painted(frame) > 500, "Empty kitten " + i);
                g.DrawImage(frame, i % 6 * cell, i / 6 * cell, cell, cell);
            }
            g.Dispose();
            sheet.SavePng(Path.Combine(folder, "kittens.png"));
        }

        using (var sheet = Canvas(7 * 100, 100, out g))
        {
            for (int id = 0; id < CursorToys.Count; id++)
            {
                if (id > CursorToys.Default && id < CursorToys.Custom)
                    using (var toy = CursorToys.RenderCursorBitmap(id, 48, out int hx, out int hy))
                        Require(Painted(toy) > 16 && hx >= 0 && hx < 48 && hy >= 0 && hy < 48, "Bad toy " + id);
                CursorToys.DrawToyIcon(g, new RectangleF(id * 100 + 10, 10, 80, 80), id, false, null);
            }
            g.Dispose();
            sheet.SavePng(Path.Combine(folder, "toys.png"));
        }

        using (var studio = new StudioWindow())
            for (int id = 0; id < Locale.Count; id++)
                using (var shot = studio.Snapshot(new StudioWindow.State { Coat = id * 2, Size = 1, VolumeIndex = 2, Lang = id, CursorToy = 1, Yarn = true, HideFromCapture = true, LaserTrail = true, ToyReaction = true, Dpi = 1.5f }, id % 4, id % 2 == 1))
                {
                    Require(shot.GetPixel(shot.Width / 2, shot.Height / 2).A > 200, "Empty Studio " + id);
                    shot.SavePng(Path.Combine(folder, "studio" + id + ".png"));
                }
        Console.WriteLine("kittens, toys and Studio drawn");
    }

    readonly string folder;
    readonly Stopwatch clock = new Stopwatch();
    // Seconds of every chase frame: time since the last one, stepping and drawing, showing.
    readonly List<double[]> costs = new List<double[]>();
    readonly SortedSet<string> states = new SortedSet<string>();
    int step;
    double restGap = -1;
    bool hidden;
    TimeSpan cpu;

    public SelfTest(string folder) { this.folder = folder; }

    static void Mouse(int type, double x, double y, int button = 0)
    {
        IntPtr e = Mac.CGEventCreateMouseEvent(IntPtr.Zero, type, new CGPoint(x, y), button);
        Mac.CGEventPost(0, e);
        Mac.CFRelease(e);
    }

    void Capture(string name)
    {
        using (var p = Process.Start("/usr/sbin/screencapture", new[] { "-x", Path.Combine(folder, name) })) p.WaitForExit(8000);
    }

    // Runs once at the given moment.
    bool At(int index, double time)
    {
        if (step != index || clock.Elapsed.TotalSeconds < time) return false;
        step++;
        return true;
    }

    public void Observe(DesktopCat app, string state, CGPoint pointer, CGPoint kitten, double[] cost)
    {
        if (!clock.IsRunning)
        {
            clock.Start();
            cpu = Process.GetCurrentProcess().TotalProcessorTime;
        }
        double t = clock.Elapsed.TotalSeconds;
        states.Add(state);
        if (t > 1 && t < 4) costs.Add(cost);

        if (t < 1) Mouse(5, 200, 300);
        else if (t < 3) Mouse(5, 200 + (t - 1) * 60, 300);
        else if (t < 4) Mouse(5, 320 + (t - 3) * 480, 300 + (t - 3) * 200);
        else if (At(0, 7.5))
        {
            restGap = Math.Sqrt(Math.Pow(pointer.X - kitten.X, 2) + Math.Pow(pointer.Y - kitten.Y, 2));
            Capture("desktop.png");
        }
        else if (At(1, 8.5)) { Mouse(1, 800, 500); }
        else if (At(2, 8.6)) { Mouse(2, 800, 500); }
        else if (At(3, 9.5))
        {
            double used = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds / t;
            Console.WriteLine("chase: {0:0} frames/s; CPU {1:0}% of a core", costs.Count / 3.0, used * 100);
            string[] parts = { "between frames", "step and draw", "show" };
            for (int i = 0; i < parts.Length; i++)
            {
                var ms = costs.Select(c => c[i] * 1000).OrderBy(v => v).ToArray();
                Console.WriteLine("  {0}: median {1:0.00} ms, 95% {2:0.00} ms", parts[i], ms[ms.Length / 2], ms[ms.Length * 95 / 100]);
            }
            app.TestToy(CursorToys.Laser);
        }
        else if (t > 9.6 && t < 11) Mouse(5, 700 + 90 * Math.Sin(t * 9), 450);
        else if (At(4, 11)) { hidden = !CursorToys.PointerVisible(); Capture("laser.png"); app.TestToy(CursorToys.Fish); }
        else if (At(5, 12)) { Capture("fish.png"); app.TestToy(CursorToys.Default); }
        else if (At(6, 13)) { Require(CursorToys.PointerVisible(), "The pointer did not come back"); app.TestStudio(); }
        else if (At(7, 14)) { var c = app.StudioFrame; Mouse(5, c.X + 640, c.Y + 180); }
        else if (At(8, 14.5)) { var c = app.StudioFrame; Mouse(1, c.X + 640, c.Y + 180); }
        else if (At(9, 14.6)) { var c = app.StudioFrame; Mouse(2, c.X + 640, c.Y + 180); }
        else if (At(10, 15.5)) Capture("studio.png");
        else if (t > 15.6 && t < 17.6) Mouse(5, 500 + 250 * Math.Sin(t * 25), 250); // wide shakes, 4 a second
        else if (At(11, 18.5)) Capture("dizzy.png");
        else if (At(12, 19))
        {
            Console.WriteLine("actions: " + string.Join(" ", states));
            Console.WriteLine("kitten came to rest {0:0} points from the pointer; memory {1} MB", restGap, Process.GetCurrentProcess().WorkingSet64 >> 20);
            Console.WriteLine("pointer hidden behind a toy: {0}; Studio open: {1}; coat after the click: {2}", hidden, app.StudioOpen, app.TestCoat);
            Require(states.Contains("walk") && states.Contains("run"), "The kitten did not chase the pointer");
            Require(restGap >= 0 && restGap < 150, "The kitten did not reach the pointer");
            Require(costs.Count > 90, "The chase stutters");
            Require(states.Contains("spinFall"), "Fast shaking did not make the kitten dizzy");
            Require(app.StudioOpen, "Studio did not open");
            Console.WriteLine("SELF-TEST PASSED");
            app.TestQuit();
        }
    }
}

sealed partial class DesktopCat
{
    public bool StudioOpen { get { return studio.Visible; } }
    public CGRect StudioFrame { get { return studio.Frame; } }
    public int TestCoat { get { return coat; } }
    public void TestStudio() { ToggleStudio(); }
    public void TestToy(int id) { cursorToy = id; ApplyCursorToy(); }
    public void TestQuit() { ObjC.Send(nsApp, "terminate:", IntPtr.Zero); }
}
