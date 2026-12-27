using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

// The macOS half of the desktop kitten: input, the frame timer, settings and the menu bar item.
// Renderer.cs, shared with Windows, steps and draws the kitten.
sealed unsafe partial class DesktopCat
{
    class Input
    {
        public Point pointer;
        public int press, scroll, volume, toy;
        public bool grab, busy, reset, toyReaction;
        public string demo;
        public double time, dt;
    }
    class Pose
    {
        public Point origin;
        public string state;
        public int hit;
        public bool voice;
        public PointF? ball;
    }

    const double Frame = 1 / 60.0;
    static readonly int[] levels = { 0, 15, 35, 65, 100 };
    static DesktopCat app;

    const bool test = false; // the scripted Windows test
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Effects effects;
    readonly StudioWindow studio = new StudioWindow();
    readonly string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PawCursor", "settings.txt");
    Overlay overlay;
    LaserOverlay laser;
    FrameTimer timer;
    IntPtr nsApp, statusItem;

    Bitmap bitmap;
    Graphics bmpGraphics;
    IntPtr dibPixels;
    int side, selected = 1, coat, lang, cursorToy, wheel, clicks, count;
    // Pixels of the display under the pointer; `dpi` of them make a point.
    Rectangle area;
    float scale, dpi = 1;
    uint monitor;
    bool paused, ready, firstRun, dragging, held, yarn = true, hideFromCapture = true, laserTrail = true, toyReaction = true;
    string customCursorPath = "", demo = "";
    double last, raise, lastVolumePoll, lastTick;
    float volumeLevel = -1;
    CGPoint anchor;

    DesktopCat()
    {
        app = this;
        effects = new Effects(false);
        studio.CoatPicked += id => { coat = id; Changed(); };
        studio.CursorPicked += id => { cursorToy = id; ApplyCursorToy(); Changed(); };
        studio.CustomCursorRequested += PickCustomCursor;
        studio.LaserTrailToggled += () => { laserTrail = !laserTrail; Changed(); };
        studio.ToyReactionToggled += () => { toyReaction = !toyReaction; Changed(); };
        studio.ActionPicked += act => { if (!paused) demo = act; };
        studio.SizePicked += id => { selected = id; ready = false; Changed(); };
        studio.VolumePicked += idx =>
        {
            effects.SetVolume(levels[idx]);
            Changed();
            if (!paused && idx != 0) demo = "meow";
        };
        studio.YarnToggled += () => { yarn = !yarn; Changed(); };
        studio.CaptureHideToggled += () => { hideFromCapture = !hideFromCapture; overlay.SetCaptureHide(hideFromCapture); Changed(); };
        studio.LangPicked += id => { lang = id; Changed(); };
        studio.PauseToggled += TogglePause;
        studio.QuitRequested += () => ObjC.Send(nsApp, "terminate:", IntPtr.Zero);
    }

    // Exceptions must not cross back into AppKit.
    public static void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            CursorToys.Restore();
            Environment.Exit(1);
        }
    }

    void Changed()
    {
        SaveOptions();
        studio.SyncState(BuildStudioState(dpi));
    }

    void TogglePause()
    {
        paused = !paused;
        ready = false;
        if (paused)
        {
            demo = "";
            overlay.Hide();
            effects.Stop();
            wheel = clicks = 0;
            timer.Stop();
        }
        else timer.Every(Frame);
        ApplyCursorToy();
        studio.SyncState(BuildStudioState(dpi));
    }

    StudioWindow.State BuildStudioState(float monitorDpi)
    {
        return new StudioWindow.State
        {
            Coat = coat,
            Size = selected,
            VolumeIndex = Math.Max(0, Array.IndexOf(levels, effects.Volume)),
            Lang = lang,
            CursorToy = cursorToy,
            Yarn = yarn,
            HideFromCapture = hideFromCapture,
            LaserTrail = laserTrail,
            ToyReaction = toyReaction,
            CustomCursorPath = customCursorPath,
            Paused = paused,
            Dpi = monitorDpi
        };
    }

    void ApplyCursorToy()
    {
        if (paused || cursorToy == CursorToys.Default) CursorToys.Restore();
        else if (!CursorToys.Apply(cursorToy, customCursorPath, test))
        {
            cursorToy = CursorToys.Default;
            CursorToys.Restore();
        }
        if (laser != null && (paused || cursorToy != CursorToys.Laser)) laser.HideOverlay();
    }

    void PickCustomCursor()
    {
        IntPtr panel = ObjC.Send(ObjC.Class("NSOpenPanel"), "openPanel");
        IntPtr title = ObjC.Text(Locale.Get(lang).CursorDialogTitle);
        ObjC.Send(panel, "setMessage:", title);
        Mac.CFRelease(title);
        if (ObjC.Send(panel, "runModal") != (IntPtr)1) return;
        string path = ObjC.Managed(ObjC.Send(ObjC.Send(panel, "URL"), "path"));
        using (var probe = CursorToys.LoadCustomBitmap(path, 32))
            if (probe == null) { ObjC.Send(nsApp, "requestUserAttention:", (IntPtr)10); return; }
        customCursorPath = path;
        cursorToy = CursorToys.Custom;
        ApplyCursorToy();
        Changed();
    }

    void ToggleStudio()
    {
        if (studio.Visible) { studio.HidePanel(); return; }
        CGPoint p = Mac.Pointer();
        var display = Mac.DisplayAt(p, Mac.Displays());
        studio.OpenNear(p, WorkArea(p, display.Bounds), BuildStudioState(display.Scale));
    }

    // The display without the menu bar and Dock.
    static CGRect WorkArea(CGPoint p, CGRect fallback)
    {
        IntPtr screens = ObjC.Send(ObjC.Class("NSScreen"), "screens");
        long n = (long)ObjC.Send(screens, "count");
        for (long i = 0; i < n; i++)
        {
            IntPtr screen = ObjC.Send(screens, "objectAtIndex:", (IntPtr)i);
            if (Overlay.Flip(ObjC.Rect(screen, "frame")).Contains(p.X, p.Y)) return Overlay.Flip(ObjC.Rect(screen, "visibleFrame"));
        }
        return fallback;
    }

    // Same format as on Windows.
    void SaveOptions()
    {
        if (selfTest != null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            string line = string.Join(",", coat, selected, effects.Volume, yarn ? 1 : 0, lang, hideFromCapture ? 1 : 0, cursorToy, laserTrail ? 1 : 0, toyReaction ? 1 : 0);
            File.WriteAllText(config, string.IsNullOrEmpty(customCursorPath) ? line : line + "\n" + customCursorPath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void LoadOptions()
    {
        if (selfTest != null) hideFromCapture = false; // so that it can take pictures
        int volume = 35;
        lang = Locale.Detect();
        // macOS names both script and region. Simplified Chinese in Hong Kong is zh-Hans-HK, which Detect takes for Traditional.
        if (CultureInfo.CurrentUICulture.Name.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase)) lang = 0;
        firstRun = selfTest == null && !File.Exists(config);
        if (selfTest == null && !firstRun)
        {
            try
            {
                string[] lines = File.ReadAllLines(config);
                int[] v = Array.ConvertAll(lines[0].Split(','), int.Parse);
                if (v.Length >= 9 && v[0] >= 0 && v[0] < Locale.Get(0).Coats.Length && v[1] >= 0 && v[1] < 3 && Array.IndexOf(levels, v[2]) >= 0 &&
                    v[4] >= 0 && v[4] < Locale.Count && v[6] >= 0 && v[6] < CursorToys.Count)
                {
                    coat = v[0]; selected = v[1]; volume = v[2]; yarn = v[3] != 0; lang = v[4];
                    hideFromCapture = v[5] != 0; cursorToy = v[6]; laserTrail = v[7] != 0; toyReaction = v[8] != 0;
                }
                if (lines.Length > 1 && File.Exists(lines[1])) customCursorPath = lines[1];
                else if (cursorToy == CursorToys.Custom) cursorToy = CursorToys.Default;
            }
            catch (Exception) { /* Invalid or unavailable settings use defaults. */ }
        }
        effects.SetVolume(volume);
    }

    void CreateSurface()
    {
        scale = new[] { .7f, 1.16f, 1.54f }[selected];
        int n = Math.Min(960, (int)Math.Ceiling(216 * scale * dpi));
        if (n == side) return;
        if (bitmap != null) { bmpGraphics.Dispose(); bitmap.Dispose(); }
        side = n;
        bitmap = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
        bmpGraphics = Graphics.FromImage(bitmap);
        dibPixels = bitmap.Pixels;
    }
    void ClearDib() { NativeMemory.Clear((void*)dibPixels, (nuint)(side * side * 4)); }

    // Clicks and scrolls anywhere but in our own windows. Watching the mouse needs no permission.
    [UnmanagedCallersOnly]
    static void Watch(IntPtr block, IntPtr e)
    {
        Guard(() =>
        {
            long type = (long)ObjC.Send(e, "type");
            if (type == 22)
            {
                // Windows counts 120 per wheel notch, positive away from the user.
                double notch = ObjC.Bool(e, "hasPreciseScrollingDeltas") ? 3 : 120;
                app.wheel -= (int)Math.Max(-360, Math.Min(360, ObjC.Double(e, "scrollingDeltaY") * notch));
            }
            else if (type == 25 && ((long)ObjC.Send(e, "modifierFlags") & 1 << 19) != 0) app.ToggleStudio(); // Option + middle click
            else app.clicks |= type == 1 ? 1 : type == 3 ? 2 : 4;
            app.Wake();
        });
    }
    [UnmanagedCallersOnly] static int HotKey(IntPtr next, IntPtr e, IntPtr user) { Guard(app.ToggleStudio); return 0; }
    [UnmanagedCallersOnly] static void ItemClicked(IntPtr self, IntPtr sel, IntPtr sender) { Guard(app.ToggleStudio); }
    [UnmanagedCallersOnly] static byte Reopened(IntPtr self, IntPtr sel, IntPtr a, byte windows) { Guard(() => { if (!app.studio.Visible) app.ToggleStudio(); }); return 0; }
    [UnmanagedCallersOnly] static void Quitting(IntPtr self, IntPtr sel, IntPtr note) { Guard(app.Shutdown); }
    [UnmanagedCallersOnly] static void TimerFired(IntPtr context) { Guard(app.Tick); }

    void Shutdown()
    {
        CursorToys.Restore();
        effects.Dispose();
        studio.Dispose();
        EndRenderer();
    }

    // A calm kitten is drawn less often; input ends the wait at once.
    void Wake()
    {
        if (!paused) timer.Every(Frame);
    }

    // Shakes are judged in points, so they feel the same on every display. A brisk shake on a Mac easily
    // spans more than the 320 pixels that Windows allows.
    partial void AdjustInput(ref FrameInput frame)
    {
        frame.gestureScale = dpi;
        frame.shakeReach = 900;
    }

    Input Sample(CGPoint p)
    {
        double now = clock.Elapsed.TotalSeconds;
        var input = new Input
        {
            pointer = new Point((int)Math.Round(p.X * dpi), (int)Math.Round(p.Y * dpi)),
            time = now, dt = Math.Max(.001, Math.Min(now - last, .06)), demo = demo, toy = cursorToy, toyReaction = toyReaction
        };
        demo = "";
        last = now;
        bool down = Mac.CGEventSourceButtonState(0, 0) != 0;
        if (down && !held) anchor = p;
        held = down;
        if (!down) dragging = false;
        else if (Math.Abs(p.X - anchor.X) + Math.Abs(p.Y - anchor.Y) > 9) dragging = true;
        if (!studio.Covers(p))
        {
            input.press = Math.Min(3, clicks);
            input.grab = dragging && yarn;
            input.scroll = wheel;
        }
        wheel = clicks = 0;
        // macOS does not tell apps when another one shows the busy pointer, so `busy` stays false.
        if (now - lastVolumePoll > .1)
        {
            lastVolumePoll = now;
            float level = Mac.OutputVolume();
            if (level >= 0 && volumeLevel >= 0 && level != volumeLevel) input.volume = level == 0 ? -2 : level > volumeLevel ? 1 : -1;
            volumeLevel = level;
        }
        return input;
    }

    void Tick()
    {
        if (paused) return;
        double began = clock.Elapsed.TotalSeconds, gap = began - lastTick;
        lastTick = began;
        CGPoint p = Mac.Pointer();
        if (!ready || count % 100 == 0 || !new CGRect(area.X / dpi, area.Y / dpi, area.Width / dpi, area.Height / dpi).Contains(p.X, p.Y) || MovedDisplay(p))
            ReadDisplays(p);
        var input = Sample(p);
        input.reset = !ready;
        ready = true;
        Pose pose = Render(input).Result;
        double drawn = clock.Elapsed.TotalSeconds;
        effects.Step(pose.state, input.time, coat == 1, pose.hit, pose.voice);
        overlay.Present(bitmap, pose.origin.X / dpi, pose.origin.Y / dpi, dpi, display);
        bool toyShown = cursorToy != CursorToys.Default;
        CursorToys.Step(p, dpi, display, hideFromCapture);
        laser.Step(input.pointer, input.time, dpi, display, cursorToy == CursorToys.Laser && laserTrail, hideFromCapture);
        if (input.time > raise)
        {
            overlay.Raise();
            raise = input.time + 3;
        }
        count++;
        if (selfTest != null) selfTest.Observe(this, pose.state, p, new CGPoint(kitten.x / dpi + area.X / dpi, kitten.y / dpi + area.Y / dpi), new[] { gap, drawn - began, clock.Elapsed.TotalSeconds - drawn });
        bool calm = (pose.state == "idle" || pose.state == "sit") && input.press == 0 && input.scroll == 0 && !input.grab;
        double wait = toyShown ? Frame : pose.state == "sleep" ? .048 : calm ? .022 : Frame;
        timer.Every(wait);
    }

    CGRect display;
    bool MovedDisplay(CGPoint p) { return !display.Contains(p.X, p.Y); }

    // Displays may have different sharpness. As on Windows, moving to another one starts the kitten afresh there.
    void ReadDisplays(CGPoint p)
    {
        var all = Mac.Displays();
        var here = Mac.DisplayAt(p, all);
        if (here.Id != monitor || here.Scale != dpi) ready = false;
        monitor = here.Id;
        display = here.Bounds;
        dpi = here.Scale;
        double x0 = display.X, y0 = display.Y, x1 = x0 + display.Width, y1 = y0 + display.Height;
        foreach (var d in all)
        {
            x0 = Math.Min(x0, d.Bounds.X); y0 = Math.Min(y0, d.Bounds.Y);
            x1 = Math.Max(x1, d.Bounds.X + d.Bounds.Width); y1 = Math.Max(y1, d.Bounds.Y + d.Bounds.Height);
        }
        area = Rectangle.FromLTRB((int)(x0 * dpi), (int)(y0 * dpi), (int)(x1 * dpi), (int)(y1 * dpi));
        CreateSurface();
    }

    void Run()
    {
        nsApp = ObjC.Send(ObjC.Class("NSApplication"), "sharedApplication");
        ObjC.Send(nsApp, "setActivationPolicy:", (IntPtr)1); // no Dock icon
        ObjC.Define("PawCursorDelegate", "NSObject",
            new ObjC.Method("itemClicked:", "v@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&ItemClicked),
            new ObjC.Method("applicationShouldHandleReopen:hasVisibleWindows:", "c@:@c", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, byte, byte>)&Reopened),
            new ObjC.Method("applicationWillTerminate:", "v@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&Quitting));
        IntPtr target = ObjC.New("PawCursorDelegate");
        ObjC.Send(nsApp, "setDelegate:", target);
        LoadOptions();

        overlay = new Overlay(-2);
        laser = new LaserOverlay();
        overlay.SetCaptureHide(hideFromCapture);
        ApplyCursorToy();

        statusItem = ObjC.Send(ObjC.Send(ObjC.Send(ObjC.Class("NSStatusBar"), "systemStatusBar"), "statusItemWithLength:", -2.0), "retain");
        IntPtr button = ObjC.Send(statusItem, "button"), tip = ObjC.Text("PawCursor \u00b7 \u2325P");
        ObjC.Send(button, "setImage:", StudioWindow.MenuBarImage());
        ObjC.Send(button, "setToolTip:", tip);
        ObjC.Send(button, "setTarget:", target);
        ObjC.Send(button, "setAction:", ObjC.Sel("itemClicked:"));
        ObjC.Send(button, "sendActionOn:", (IntPtr)(1 << 2 | 1 << 4)); // either button
        Mac.CFRelease(tip);

        ObjC.Send(ObjC.Class("NSEvent"), "addGlobalMonitorForEventsMatchingMask:handler:",
            (IntPtr)(1 << 1 | 1 << 3 | 1 << 22 | 1 << 25), ObjC.Block((delegate* unmanaged<IntPtr, IntPtr, void>)&Watch));

        var kind = new Mac.EventKind { Class = 0x6B657962, Kind = 5 }; // 'keyb', pressed
        IntPtr ignored;
        Mac.InstallEventHandler(Mac.GetApplicationEventTarget(), &HotKey, 1, &kind, IntPtr.Zero, out ignored);
        Mac.RegisterEventHotKey(35, 0x800, new Mac.HotKeyId { Signature = 0x50415743, Id = 1 }, Mac.GetApplicationEventTarget(), 0, out ignored); // Option + P

        // Without this, App Nap slows the kitten down, as the app has no ordinary window. The Mac may still sleep.
        IntPtr why = ObjC.Text("Animating the kitten");
        ObjC.Send(ObjC.Send(ObjC.Send(ObjC.Class("NSProcessInfo"), "processInfo"), "beginActivityWithOptions:reason:", (IntPtr)0x00EFFFFF, why), "retain");

        timer = new FrameTimer(&TimerFired);
        timer.Every(Frame);
        if (firstRun)
        {
            SaveOptions();
            ToggleStudio();
        }
        ObjC.Send(nsApp, "run");
    }

    static SelfTest selfTest;

    static int Main(string[] args)
    {
        try
        {
            ObjC.LoadAppKit();
            for (int id = 0; id < Locale.Count; id++)
            {
                Locale loc = Locale.Get(id);
                loc.HotkeyHint = loc.HotkeyHint.Replace("Alt+P", "\u2325P");
            }
            if (args.Length == 2 && args[0] == "--self-test")
            {
                SelfTest.Offline(args[1]);
                selfTest = new SelfTest(args[1]);
            }
            new DesktopCat().Run();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            CursorToys.Restore();
            return 1;
        }
    }
}
