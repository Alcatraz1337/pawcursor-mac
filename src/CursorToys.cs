using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Pure C# procedural Windows cursor replacement (SetSystemCursor + CreateIconIndirect)
// with zero Registry modification, multi-guard automatic restoration, custom .cur/.ico/.png
// import, and an ultra-lightweight click-through Laser Trail overlay.
internal static partial class CursorToys
{
    const uint OCR_NORMAL = 32512;
    const uint SPI_SETCURSORS = 0x0057;
    const uint IMAGE_CURSOR = 2;
    const uint LR_LOADFROMFILE = 0x00000010;
    const int SM_CXCURSOR = 13;

    [StructLayout(LayoutKind.Sequential)]
    struct ICONINFO
    {
        public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [DllImport("user32.dll")] static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr CreateIconIndirect(ref ICONINFO piconinfo);
    [DllImport("user32.dll", SetLastError = true)] static extern bool DestroyCursor(IntPtr hCursor);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetSystemCursor(IntPtr hcur, uint id);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadImage(IntPtr hInst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint cPlanes, uint cBitsPerPel, IntPtr lpvBits);

    static readonly object Sync = new object();
    static bool applied;
    static bool hooksRegistered;
    static int currentId = Default;
    static string currentCustomPath = "";

    public static bool IsActive { get { return applied; } }

    public static int GetCursorSize()
    {
        int sz = GetSystemMetrics(SM_CXCURSOR);
        if (sz < 32) sz = 32;
        if (sz > 96) sz = 96;
        return sz;
    }

    static void EnsureSafetyHooks()
    {
        if (hooksRegistered) return;
        hooksRegistered = true;
        AppDomain.CurrentDomain.ProcessExit += delegate { Restore(); };
        AppDomain.CurrentDomain.UnhandledException += delegate { Restore(); };
        try { SystemEvents.SessionEnding += delegate { Restore(); }; }
        catch (Exception) { }
    }

    public static void Restore()
    {
        lock (Sync)
        {
            if (!applied) return;
            applied = false;
            currentId = Default;
            try { SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0); }
            catch (Exception) { }
        }
    }

    public static bool Apply(int toyId, string customPath, bool testMode)
    {
        if (testMode) return true;
        lock (Sync)
        {
            EnsureSafetyHooks();
            if (toyId <= Default || toyId >= Count)
            {
                if (applied)
                {
                    applied = false;
                    currentId = Default;
                    SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                }
                return true;
            }

            int size = GetCursorSize();
            IntPtr hcur = IntPtr.Zero;

            if (toyId == Custom)
            {
                if (string.IsNullOrEmpty(customPath) || !File.Exists(customPath))
                {
                    Restore();
                    return false;
                }
                string ext = Path.GetExtension(customPath).ToLowerInvariant();
                if (ext == ".cur")
                {
                    hcur = LoadImage(IntPtr.Zero, customPath, IMAGE_CURSOR, size, size, LR_LOADFROMFILE);
                }
                if (hcur == IntPtr.Zero)
                {
                    using (var bmp = LoadCustomBitmap(customPath, size))
                    {
                        if (bmp == null) return false;
                        Point hot = DetectHotspot(bmp);
                        hcur = CreateCursorFromBitmap(bmp, hot.X, hot.Y);
                    }
                }
            }
            else
            {
                int hx, hy;
                using (var bmp = RenderCursorBitmap(toyId, size, out hx, out hy))
                    hcur = CreateCursorFromBitmap(bmp, hx, hy);
            }

            if (hcur == IntPtr.Zero) return false;

            // SetSystemCursor takes ownership of hcur on success; only destroy on failure.
            if (!SetSystemCursor(hcur, OCR_NORMAL))
            {
                DestroyCursor(hcur);
                return false;
            }
            applied = true;
            currentId = toyId;
            currentCustomPath = customPath ?? "";
            return true;
        }
    }

    public static Bitmap LoadCustomBitmap(string path, int size)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".ico" || ext == ".cur")
            {
                using (var ico = new Icon(path, new Size(size, size)))
                using (var src = ico.ToBitmap())
                    return FitToSquare(src, size);
            }
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var raw = Image.FromStream(fs))
                return FitToSquare(raw, size);
        }
        catch (Exception)
        {
            return null;
        }
    }

    static IntPtr CreateCursorFromBitmap(Bitmap bmp, int hotX, int hotY)
    {
        IntPtr hColor = IntPtr.Zero;
        IntPtr hMask = IntPtr.Zero;
        try
        {
            hColor = bmp.GetHbitmap(Color.FromArgb(0));
            // All-zero monochrome mask lets Windows composite using the 32-bit ARGB alpha channel.
            hMask = CreateBitmap(bmp.Width, bmp.Height, 1, 1, IntPtr.Zero);
            var info = new ICONINFO
            {
                fIcon = false,
                xHotspot = Math.Max(0, Math.Min(bmp.Width - 1, hotX)),
                yHotspot = Math.Max(0, Math.Min(bmp.Height - 1, hotY)),
                hbmMask = hMask,
                hbmColor = hColor
            };
            return CreateIconIndirect(ref info);
        }
        finally
        {
            if (hColor != IntPtr.Zero) DeleteObject(hColor);
            if (hMask != IntPtr.Zero) DeleteObject(hMask);
        }
    }
}

// Ultra-lightweight click-through layered window rendering a silky crimson laser trail & halo
// ONLY when CursorToys.Laser + laserTrail are active. Costs 0% CPU when hidden or idle.
internal sealed partial class LaserOverlay : Form
{
    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public int size, width, height;
        public short planes, depth;
        public int format, length, x, y, used, important;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte op, flags, opacity, alpha;
    }

    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header info, uint usage, out IntPtr pixels, IntPtr file, int offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr target, ref Point topLeft, ref Size size, IntPtr dc, ref Point source, uint key, ref Blend blend, uint mode);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    IntPtr dc, dib, dibPixels, prevObj;
    int bufW, bufH;
    Bitmap bmp;
    Graphics bmpG;
    bool affinityApplied, currentHide;

    public LaserOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(-20000, -20000, 1, 1);
        AutoScaleMode = AutoScaleMode.None;
        Text = "PawCursor Laser";
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000;
            return p;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; }
        base.WndProc(ref m);
    }

    void EnsureSurface(int w, int h)
    {
        if (w == bufW && h == bufH && dc != IntPtr.Zero) return;
        ReleaseSurface();
        bufW = w; bufH = h;
        dc = CreateCompatibleDC(IntPtr.Zero);
        var hdr = new Header { size = 40, width = w, height = -h, planes = 1, depth = 32 };
        dib = CreateDIBSection(dc, ref hdr, 0, out dibPixels, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new Win32Exception();
        prevObj = SelectObject(dc, dib);
        bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, dibPixels);
        bmpG = Graphics.FromImage(bmp);
        bmpG.SmoothingMode = SmoothingMode.AntiAlias;
        bmpG.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    unsafe void ClearSurface()
    {
        if (dibPixels == IntPtr.Zero || bufW <= 0 || bufH <= 0) return;
        int total = bufW * bufH;
        long* p = (long*)dibPixels;
        int quads = total >> 1;
        while (quads-- > 0) *p++ = 0;
        if ((total & 1) != 0) *(int*)p = 0;
    }

    void ReleaseSurface()
    {
        if (bmpG != null) { bmpG.Dispose(); bmpG = null; }
        if (bmp != null) { bmp.Dispose(); bmp = null; }
        if (dc != IntPtr.Zero)
        {
            SelectObject(dc, prevObj);
            DeleteObject(dib);
            DeleteDC(dc);
            dc = IntPtr.Zero;
            dib = IntPtr.Zero;
            dibPixels = IntPtr.Zero;
        }
        bufW = bufH = 0;
    }

    public void HideOverlay()
    {
        ptCount = 0;
        if (Visible) Hide();
    }

    public void SetCaptureHide(bool hide)
    {
        currentHide = hide;
        if (IsHandleCreated)
        {
            SetWindowDisplayAffinity(Handle, hide ? 0x11u : 0x00u);
            affinityApplied = true;
        }
    }

    public void Step(Point cursorPos, double time, float dpi, bool enabled, bool hideFromCapture)
    {
        if (!enabled)
        {
            HideOverlay();
            return;
        }

        if (!IsHandleCreated) CreateHandle();
        if (!affinityApplied || currentHide != hideFromCapture)
            SetCaptureHide(hideFromCapture);

        int ox, oy, w, h;
        if (!Track(cursorPos, time, dpi, out ox, out oy, out w, out h)) return;

        EnsureSurface(w, h);
        ClearSurface();

        DrawTrail(cursorPos, time, dpi, ox, oy);

        var origin = new Point(ox, oy);
        var size = new Size(w, h);
        var src = Point.Empty;
        var blend = new Blend { opacity = 255, alpha = 1 };
        UpdateLayeredWindow(Handle, IntPtr.Zero, ref origin, ref size, dc, ref src, 0, ref blend, 2);
        if (!Visible) Show();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ReleaseSurface();
        base.Dispose(disposing);
    }
}
