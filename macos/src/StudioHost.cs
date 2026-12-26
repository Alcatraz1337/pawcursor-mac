using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// The macOS half of the Studio panel: window, mouse, keyboard and the stage timer.
sealed unsafe partial class StudioWindow : IDisposable
{
    const string HotkeyBadge = "\u2325 P";
    const double FrameTime = 1 / 30.0;

    static StudioWindow shown;
    IntPtr window, layer;
    IntPtr timer;
    Bitmap canvas;
    Graphics canvasGraphics;
    float density = 1f;

    public bool Visible { get; private set; }
    // In points from the top left of the main display, or null while hidden.
    public CGRect Frame { get { return Overlay.Flip(ObjC.Rect(window, "frame")); } }
    public bool Covers(CGPoint p) { return Visible && Frame.Contains(p.X, p.Y); }

    void CreateWindow()
    {
        shown = this;
        IntPtr windowClass = ObjC.Define("PawCursorStudio", "NSWindow",
            new ObjC.Method("canBecomeKeyWindow", "c@:", (delegate* unmanaged<IntPtr, IntPtr, byte>)&Yes));
        IntPtr viewClass = ObjC.Define("PawCursorStudioView", "NSView",
            new ObjC.Method("acceptsFirstResponder", "c@:", (delegate* unmanaged<IntPtr, IntPtr, byte>)&Yes),
            new ObjC.Method("acceptsFirstMouse:", "c@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, byte>)&YesTo),
            new ObjC.Method("mouseDown:", "v@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&MouseDown),
            new ObjC.Method("mouseUp:", "v@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&MouseUp),
            new ObjC.Method("mouseMoved:", "v@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&MouseMoved),
            new ObjC.Method("mouseDragged:", "v@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&MouseMoved),
            new ObjC.Method("keyDown:", "v@:@", (delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&KeyDown));
        var size = new CGRect(0, 0, LogicalW, LogicalH);
        window = ObjC.Window(ObjC.Send(windowClass, "alloc"), size, 0);
        ObjC.Send(window, "setOpaque:", false);
        ObjC.Send(window, "setBackgroundColor:", ObjC.Send(ObjC.Class("NSColor"), "clearColor"));
        ObjC.Send(window, "setHasShadow:", true);
        ObjC.Send(window, "setReleasedWhenClosed:", false);
        ObjC.Send(window, "setAcceptsMouseMovedEvents:", true);
        ObjC.Send(window, "setLevel:", (IntPtr)3); // floating
        ObjC.Send(window, "setCollectionBehavior:", (IntPtr)(1 << 1 | 1 << 8)); // moves to the active Space
        IntPtr view = ObjC.Send(ObjC.Send(viewClass, "alloc"), "initWithFrame:", size);
        layer = Overlay.HostLayer(view);
        ObjC.Send(layer, "setCornerRadius:", 12.0);
        ObjC.Send(layer, "setMasksToBounds:", true);
        ObjC.Send(window, "setContentView:", view);
        ObjC.Send(window, "makeFirstResponder:", view);
        timer = Mac.CFRunLoopTimerCreate(IntPtr.Zero, Mac.CFAbsoluteTimeGetCurrent() + 1e9, FrameTime, 0, 0, &StageTick, IntPtr.Zero);
        Mac.CFRunLoopAddTimer(Mac.CFRunLoopGetMain(), timer, Mac.CommonModes);
    }

    [UnmanagedCallersOnly] static byte Yes(IntPtr self, IntPtr sel) { return 1; }
    [UnmanagedCallersOnly] static byte YesTo(IntPtr self, IntPtr sel, IntPtr e) { return 1; }

    static Point Local(IntPtr e)
    {
        CGPoint p = ObjC.Point(e, "locationInWindow");
        return new Point((int)Math.Floor(p.X), (int)Math.Floor(LogicalH - p.Y));
    }
    [UnmanagedCallersOnly]
    static void MouseMoved(IntPtr self, IntPtr sel, IntPtr e)
    {
        DesktopCat.Guard(() =>
        {
            if (!shown.Hover(Local(e))) return;
            bool hand = shown.hoverTag != "" && shown.hoverTag != "stage";
            ObjC.Send(ObjC.Send(ObjC.Class("NSCursor"), hand ? "pointingHandCursor" : "arrowCursor"), "set");
            shown.Invalidate();
        });
    }
    [UnmanagedCallersOnly]
    static void MouseDown(IntPtr self, IntPtr sel, IntPtr e)
    {
        DesktopCat.Guard(() =>
        {
            Point p = Local(e);
            string tag; int idx;
            shown.FindZone(p, out tag, out idx);
            if (tag == "" && p.Y <= TitleH) ObjC.Send(shown.window, "performWindowDragWithEvent:", e);
        });
    }
    [UnmanagedCallersOnly]
    static void MouseUp(IntPtr self, IntPtr sel, IntPtr e) { DesktopCat.Guard(() => shown.Click(Local(e))); }
    [UnmanagedCallersOnly]
    static void KeyDown(IntPtr self, IntPtr sel, IntPtr e)
    {
        DesktopCat.Guard(() => { if ((ushort)ObjC.Send(e, "keyCode") == 53) shown.HidePanel(); });
    }
    [UnmanagedCallersOnly]
    static void StageTick(IntPtr t, IntPtr context)
    {
        DesktopCat.Guard(() =>
        {
            if (!shown.Visible) return;
            double now = shown.watch.Elapsed.TotalSeconds;
            double dt = Math.Max(.008, Math.Min(.05, now - shown.lastTick));
            shown.lastTick = now;
            if (shown.hoverTag != "" && !shown.Covers(Mac.Pointer())) { shown.hoverTag = ""; shown.hoverIndex = -1; }
            shown.StepPreview(now, dt);
            shown.Paint();
        });
    }

    // The stage repaints the whole panel at its own pace, so there is nothing to schedule.
    void Invalidate() { }

    void Paint()
    {
        int w = (int)Math.Ceiling(LogicalW * density), h = (int)Math.Ceiling(LogicalH * density);
        if (canvas == null || canvas.Width != w)
        {
            FreeCanvas();
            canvas = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            canvasGraphics = Graphics.FromImage(canvas);
            canvasGraphics.ScaleTransform(density, density);
        }
        RenderTo(canvasGraphics, dark, true);
        IntPtr transaction = ObjC.Class("CATransaction");
        ObjC.Send(transaction, "begin");
        ObjC.Send(transaction, "setDisableActions:", true);
        Overlay.SetContents(layer, canvas);
        ObjC.Send(transaction, "commit");
    }

    static bool DetectDarkTheme()
    {
        IntPtr key = ObjC.Text("AppleInterfaceStyle");
        string style = ObjC.Managed(ObjC.Send(ObjC.Send(ObjC.Class("NSUserDefaults"), "standardUserDefaults"), "stringForKey:", key));
        Mac.CFRelease(key);
        return style == "Dark";
    }

    // Everything is in points, so the shared half sees a scale of 1; `State.Dpi` only sets the sharpness.
    public void OpenNear(CGPoint cursor, CGRect work, State s)
    {
        if (window == IntPtr.Zero) CreateWindow();
        current = s;
        RefreshCustomThumb();
        dark = DetectDarkTheme();
        density = Math.Max(1f, s.Dpi);
        const double pad = 16;
        double x = (work.X + (work.Width - LogicalW) / 2 + (cursor.X - LogicalW / 2) * 2) / 3;
        double y = (work.Y + (work.Height - LogicalH) / 2 + (cursor.Y - LogicalH / 2) * 2) / 3;
        x = Math.Max(work.X + pad, Math.Min(work.X + work.Width - LogicalW - pad, x));
        y = Math.Max(work.Y + pad, Math.Min(work.Y + work.Height - LogicalH - pad, y));
        ObjC.Send(window, "setFrame:display:", Overlay.Flip(new CGRect(Math.Round(x), Math.Round(y), LogicalW, LogicalH)), false);
        hoverTag = ""; hoverIndex = -1;
        stageReset = true;
        lastTick = watch.Elapsed.TotalSeconds;
        Paint();
        Visible = true;
        ObjC.Send(ObjC.Send(ObjC.Class("NSApplication"), "sharedApplication"), "activateIgnoringOtherApps:", true);
        ObjC.Send(window, "makeKeyAndOrderFront:", IntPtr.Zero);
        Mac.CFRunLoopTimerSetNextFireDate(timer, Mac.CFAbsoluteTimeGetCurrent());
    }

    public void HidePanel()
    {
        if (!Visible) return;
        Visible = false;
        ObjC.Send(window, "orderOut:", IntPtr.Zero);
        Mac.CFRunLoopTimerSetNextFireDate(timer, Mac.CFAbsoluteTimeGetCurrent() + 1e9);
    }

    void FreeCanvas()
    {
        if (canvasGraphics != null) canvasGraphics.Dispose();
        if (canvas != null) canvas.Dispose();
        canvasGraphics = null; canvas = null;
    }
    public void Dispose()
    {
        HidePanel();
        FreeCanvas();
        if (previewCat != null) { previewCat.Dispose(); previewCat = null; }
        if (customThumb != null) { customThumb.Dispose(); customThumb = null; }
    }

    // A black paw for the menu bar, which tints it to match.
    public static IntPtr MenuBarImage()
    {
        using (var b = new Bitmap(36, 36, PixelFormat.Format32bppPArgb))
        {
            using (var g = Graphics.FromImage(b)) DrawPawIcon(g, 18, 18, Color.Black, 2f);
            IntPtr image = b.CreateImage();
            IntPtr icon = ObjC.Send(ObjC.Send(ObjC.Class("NSImage"), "alloc"), "initWithCGImage:size:", image, new CGSize(18, 18));
            Mac.CFRelease(image);
            ObjC.Send(icon, "setTemplate:", true);
            return icon;
        }
    }
}
