using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// macOS has no way to replace the system pointer for every app. Instead the pointer is hidden and the
// toy is drawn in a click-through window at its position. The window server brings the pointer back by
// itself when this process ends, even after a crash.
internal static unsafe partial class CursorToys
{
    static Overlay overlay;
    static Bitmap toy;
    static Point hotspot;
    static float toyScale;
    static int currentId = Default, hides;
    static string currentPath = "";
    static bool looked, allowed;
    static delegate* unmanaged<uint> isVisible;

    // Only the frontmost app may hide the pointer unless its window server connection has this private
    // property. It is looked up at run time: without it the toys are unavailable and nothing else changes.
    static bool CanHide()
    {
        if (looked) return allowed;
        looked = true;
        IntPtr lib = NativeLibrary.Load("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices");
        IntPtr connection, set, visible;
        if (!NativeLibrary.TryGetExport(lib, "CGSMainConnectionID", out connection) ||
            !NativeLibrary.TryGetExport(lib, "CGSSetConnectionProperty", out set) ||
            !NativeLibrary.TryGetExport(lib, "CGCursorIsVisible", out visible)) return false;
        isVisible = (delegate* unmanaged<uint>)visible;
        int id = ((delegate* unmanaged<int>)connection)();
        IntPtr key = Mac.String("SetsCursorInBackground");
        allowed = ((delegate* unmanaged<int, int, IntPtr, IntPtr, int>)set)(id, id, key, Mac.True) == 0;
        Mac.CFRelease(key);
        return allowed;
    }

    public static bool PointerVisible() { return !CanHide() || isVisible() != 0; }

    public static bool Apply(int toyId, string customPath, bool testMode)
    {
        if (toyId <= Default || toyId >= Count) { Restore(); return true; }
        if (testMode) return true;
        if (!CanHide() || toyId == Custom && (string.IsNullOrEmpty(customPath) || !File.Exists(customPath))) return false;
        currentId = toyId;
        currentPath = customPath ?? "";
        toyScale = 0; // draw again on the next step
        return Draw(2);
    }

    static bool Draw(float scale)
    {
        if (scale == toyScale) return true;
        int size = (int)Math.Round(32 * scale), hx, hy;
        Bitmap next;
        if (currentId == Custom)
        {
            next = LoadCustomBitmap(currentPath, size);
            if (next == null) return false;
            hotspot = CurHotspot(currentPath, size) ?? DetectHotspot(next);
        }
        else
        {
            next = RenderCursorBitmap(currentId, size, out hx, out hy);
            hotspot = new Point(hx, hy);
        }
        if (toy != null) toy.Dispose();
        toy = next;
        toyScale = scale;
        return true;
    }

    // Follows the pointer. Other apps may bring the arrow back, so this also hides it again.
    public static void Step(CGPoint p, float scale, CGRect screen, bool hideFromCapture)
    {
        if (currentId == Default) return;
        Draw(scale);
        if (overlay == null) overlay = new Overlay(0);
        overlay.SetCaptureHide(hideFromCapture);
        overlay.Present(toy, p.X - hotspot.X / scale, p.Y - hotspot.Y / scale, scale, screen);
        if ((hides == 0 || isVisible() != 0) && Mac.CGDisplayHideCursor(Mac.CGMainDisplayID()) == 0) hides++;
    }

    public static void Restore()
    {
        currentId = Default;
        if (overlay != null) overlay.Hide();
        // Hides are counted by the system, so each one has to be undone.
        for (; hides > 0; hides--) Mac.CGDisplayShowCursor(Mac.CGMainDisplayID());
    }

    public static Bitmap LoadCustomBitmap(string path, int size)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            using (var raw = Bitmap.Load(File.ReadAllBytes(path)))
                return raw == null ? null : FitToSquare(raw, size);
        }
        catch (Exception) { return null; }
    }

    // A .cur file stores its own hotspot; the artwork is inset by 4% when it is fitted.
    static Point? CurHotspot(string path, int size)
    {
        if (!path.EndsWith(".cur", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            byte[] f = File.ReadAllBytes(path);
            if (f.Length < 22 || f[2] != 2) return null;
            double w = f[6] == 0 ? 256 : f[6], h = f[7] == 0 ? 256 : f[7], k = size * .92 / Math.Max(w, h);
            double x = (size - w * k) / 2 + (f[10] | f[11] << 8) * k, y = (size - h * k) / 2 + (f[12] | f[13] << 8) * k;
            return new Point((int)Math.Max(0, Math.Min(size - 1, x)), (int)Math.Max(0, Math.Min(size - 1, y)));
        }
        catch (IOException) { return null; }
    }
}

internal sealed partial class LaserOverlay : IDisposable
{
    readonly Overlay overlay = new Overlay(-1);
    Bitmap bmp;
    Graphics bmpG;

    public void HideOverlay()
    {
        ptCount = 0;
        overlay.Hide();
    }

    // Coordinates are in pixels of the current display, as on Windows.
    public void Step(Point cursorPos, double time, float dpi, CGRect screen, bool enabled, bool hideFromCapture)
    {
        if (!enabled) { HideOverlay(); return; }
        int ox, oy, w, h;
        if (!Track(cursorPos, time, dpi, out ox, out oy, out w, out h)) return;
        Dispose();
        bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        bmpG = Graphics.FromImage(bmp);
        DrawTrail(cursorPos, time, dpi, ox, oy);
        overlay.SetCaptureHide(hideFromCapture);
        overlay.Present(bmp, ox / dpi, oy / dpi, dpi, screen);
    }

    public void Dispose()
    {
        if (bmpG != null) { bmpG.Dispose(); bmpG = null; }
        if (bmp != null) { bmp.Dispose(); bmp = null; }
    }
}
