using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

// The part of GDI+ that the shared sources use, drawn with Quartz.
// Color, Point, Size and Rectangle come from .NET itself.
namespace System.Drawing
{
    internal enum GraphicsUnit { World, Display, Pixel }
    [Flags] internal enum FontStyle { Regular = 0, Bold = 1 }
    [Flags] internal enum StringFormatFlags { NoWrap = 0x1000 }
    internal enum StringAlignment { Near, Center, Far }
    internal enum StringTrimming { None, Character, Word, EllipsisCharacter }

    internal abstract class Image : IDisposable
    {
        public int Width, Height;
        public abstract void Dispose();
    }

    internal sealed unsafe class Bitmap : Image
    {
        public IntPtr Pixels;
        public int Stride;
        readonly bool owned;

        public Bitmap(int w, int h, PixelFormat format)
        {
            Width = w; Height = h; Stride = w * 4;
            Pixels = (IntPtr)NativeMemory.AllocZeroed((nuint)(Stride * h));
            owned = true;
        }
        public Bitmap(int w, int h, int stride, PixelFormat format, IntPtr pixels)
        {
            Width = w; Height = h; Stride = stride; Pixels = pixels;
        }
        public void SetResolution(float x, float y) { }
        public Color GetPixel(int x, int y) { return Color.FromArgb(((int*)(Pixels + y * Stride))[x]); }
        public BitmapData LockBits(Rectangle r, ImageLockMode mode, PixelFormat format)
        {
            return new BitmapData { Scan0 = Pixels + r.Y * Stride + r.X * 4, Stride = Stride };
        }
        public void UnlockBits(BitmapData data) { }
        public IntPtr CreateImage() { return Mac.ImageFrom(Pixels, Width, Height, Stride); }

        public static Bitmap Load(byte[] file)
        {
            IntPtr data;
            fixed (byte* p = file) data = Mac.CFDataCreate(IntPtr.Zero, p, file.Length);
            IntPtr source = Mac.CGImageSourceCreateWithData(data, IntPtr.Zero);
            Mac.CFRelease(data);
            if (source == IntPtr.Zero) return null;
            IntPtr image = Mac.CGImageSourceCreateImageAtIndex(source, 0, IntPtr.Zero);
            Mac.CFRelease(source);
            if (image == IntPtr.Zero) return null;
            // Pointers are small, so there is no reason to unpack a huge photo at full size.
            double w = Mac.CGImageGetWidth(image), h = Mac.CGImageGetHeight(image), k = Math.Min(1, 512 / Math.Max(w, h));
            var bmp = new Bitmap(Math.Max(1, (int)(w * k)), Math.Max(1, (int)(h * k)), PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp)) g.DrawNative(image, 0, 0, bmp.Width, bmp.Height);
            Mac.CFRelease(image);
            return bmp;
        }

        public void SavePng(string path)
        {
            IntPtr data = Mac.CFDataCreateMutable(IntPtr.Zero, 0), type = Mac.String("public.png"), image = CreateImage();
            IntPtr writer = Mac.CGImageDestinationCreateWithData(data, type, 1, IntPtr.Zero);
            Mac.CGImageDestinationAddImage(writer, image, IntPtr.Zero);
            bool ok = Mac.CGImageDestinationFinalize(writer) != 0;
            if (ok) File.WriteAllBytes(path, new ReadOnlySpan<byte>((void*)Mac.CFDataGetBytePtr(data), (int)Mac.CFDataGetLength(data)).ToArray());
            foreach (IntPtr o in new[] { writer, image, type, data }) Mac.CFRelease(o);
            if (!ok) throw new IOException("Cannot write " + path);
        }

        public override void Dispose()
        {
            if (owned && Pixels != IntPtr.Zero) NativeMemory.Free((void*)Pixels);
            Pixels = IntPtr.Zero;
        }
    }

    internal abstract class Brush : IDisposable { public void Dispose() { } }
    internal sealed class SolidBrush : Brush
    {
        public readonly Color Color;
        public SolidBrush(Color c) { Color = c; }
    }

    internal sealed class Pen : IDisposable
    {
        public Color Color;
        public float Width;
        public LineCap StartCap, EndCap;
        public LineJoin LineJoin;
        public DashStyle DashStyle;
        public Pen(Color c, float width) { Color = c; Width = width; }
        public void Dispose() { }
    }

    internal sealed class Font : IDisposable
    {
        public IntPtr Handle;
        public readonly float Size;
        // Always the system font: the Windows families are not installed, and it covers all five languages.
        public Font(string family, float size, FontStyle style, GraphicsUnit unit)
        {
            Size = size;
            Handle = Mac.CTFontCreateUIFontForLanguage((style & FontStyle.Bold) != 0 ? 3 : 2, size, IntPtr.Zero);
        }
        public void Dispose()
        {
            if (Handle != IntPtr.Zero) Mac.CFRelease(Handle);
            Handle = IntPtr.Zero;
        }
    }

    internal sealed class StringFormat : IDisposable
    {
        public readonly bool Wrap;
        public StringAlignment Alignment, LineAlignment;
        public StringTrimming Trimming;
        public StringFormat() { Wrap = true; }
        public StringFormat(StringFormatFlags flags) { Wrap = (flags & StringFormatFlags.NoWrap) == 0; }
        public void Dispose() { }
    }

    internal sealed unsafe class Graphics : IDisposable
    {
        IntPtr c;
        readonly CGAffine start;
        int depth;

        public SmoothingMode SmoothingMode { set { } }
        public PixelOffsetMode PixelOffsetMode { set { } }
        public TextRenderingHint TextRenderingHint { set { } }
        public InterpolationMode InterpolationMode { set { } }

        Graphics(Bitmap b)
        {
            c = Mac.CGBitmapContextCreate(b.Pixels, b.Width, b.Height, 8, b.Stride, Mac.DeviceRgb, Mac.Bgra);
            if (c == IntPtr.Zero) throw new InvalidOperationException("Cannot create a " + b.Width + "x" + b.Height + " drawing context");
            // GDI+ has y pointing down, Quartz up.
            Mac.CGContextTranslateCTM(c, 0, b.Height);
            Mac.CGContextScaleCTM(c, 1, -1);
            Mac.CGContextSetInterpolationQuality(c, 3);
            Mac.CGContextSetTextMatrix(c, new CGAffine { A = 1, D = -1 });
            start = Mac.CGContextGetCTM(c);
        }
        public static Graphics FromImage(Bitmap b) { return new Graphics(b); }
        public void Dispose()
        {
            if (c != IntPtr.Zero) Mac.CGContextRelease(c);
            c = IntPtr.Zero;
        }

        public int Save() { Mac.CGContextSaveGState(c); return depth++; }
        public void Restore(int state)
        {
            for (; depth > state; depth--) Mac.CGContextRestoreGState(c);
        }
        public void ResetTransform()
        {
            Mac.CGContextConcatCTM(c, Mac.CGAffineTransformInvert(Mac.CGContextGetCTM(c)));
            Mac.CGContextConcatCTM(c, start);
        }
        public void TranslateTransform(float x, float y) { Mac.CGContextTranslateCTM(c, x, y); }
        public void ScaleTransform(float x, float y) { Mac.CGContextScaleCTM(c, x, y); }
        public void RotateTransform(float degrees) { Mac.CGContextRotateCTM(c, degrees * Math.PI / 180); }
        // Always narrows the clip; the shared code never widens one.
        public void SetClip(GraphicsPath p, CombineMode mode = CombineMode.Intersect)
        {
            Mac.CGContextAddPath(c, p.Handle);
            Mac.CGContextEOClip(c);
        }

        void Fill(Color k) { Mac.CGContextSetRGBFillColor(c, k.R / 255.0, k.G / 255.0, k.B / 255.0, k.A / 255.0); }
        void Stroke(Pen p)
        {
            Color k = p.Color;
            Mac.CGContextSetRGBStrokeColor(c, k.R / 255.0, k.G / 255.0, k.B / 255.0, k.A / 255.0);
            Mac.CGContextSetLineWidth(c, p.Width);
            // Quartz has one cap for both ends. Pens that set only the start cap want a round look anyway.
            Mac.CGContextSetLineCap(c, p.StartCap == LineCap.Round || p.EndCap == LineCap.Round ? 1 : 0);
            Mac.CGContextSetLineJoin(c, p.LineJoin == LineJoin.Round ? 1 : 0);
            double* dash = stackalloc double[] { p.Width * 3, p.Width };
            Mac.CGContextSetLineDash(c, 0, dash, p.DashStyle == DashStyle.Dash ? 2 : 0);
        }

        // Only called on empty canvases, so painting over them is the same as replacing them.
        public void Clear(Color k)
        {
            if (k.A == 0) return;
            Fill(k);
            Mac.CGContextFillRect(c, new CGRect(-1e5, -1e5, 2e5, 2e5));
        }

        public void FillPath(Brush b, GraphicsPath p)
        {
            var solid = b as SolidBrush;
            if (solid != null)
            {
                Fill(solid.Color);
                Mac.CGContextAddPath(c, p.Handle);
                Mac.CGContextEOFillPath(c);
                return;
            }
            Mac.CGContextSaveGState(c);
            Mac.CGContextAddPath(c, p.Handle);
            Mac.CGContextEOClip(c);
            var radial = b as PathGradientBrush;
            if (radial != null)
            {
                CGRect box = Mac.CGPathGetBoundingBox(p.Handle);
                var center = new CGPoint(box.X + box.Width / 2, box.Y + box.Height / 2);
                double r = Math.Min(box.Width, box.Height) / 2;
                IntPtr g = Gradient(radial.CenterColor, radial.SurroundColors[0]);
                Mac.CGContextDrawRadialGradient(c, g, center, r * radial.FocusScales.X, center, r, 1);
                // The flat middle is part of the gradient's "before start" extension.
                Mac.CGGradientRelease(g);
            }
            else
            {
                var linear = (LinearGradientBrush)b;
                double a = linear.Angle * Math.PI / 180, dx = Math.Cos(a), dy = Math.Sin(a);
                double reach = (Math.Abs(linear.Box.Width * dx) + Math.Abs(linear.Box.Height * dy)) / 2;
                double mx = linear.Box.X + linear.Box.Width / 2, my = linear.Box.Y + linear.Box.Height / 2;
                IntPtr g = Gradient(linear.From, linear.To);
                Mac.CGContextDrawLinearGradient(c, g, new CGPoint(mx - dx * reach, my - dy * reach), new CGPoint(mx + dx * reach, my + dy * reach), 3);
                Mac.CGGradientRelease(g);
            }
            Mac.CGContextRestoreGState(c);
        }
        static IntPtr Gradient(Color a, Color b)
        {
            double* parts = stackalloc double[] { a.R / 255.0, a.G / 255.0, a.B / 255.0, a.A / 255.0, b.R / 255.0, b.G / 255.0, b.B / 255.0, b.A / 255.0 };
            double* stops = stackalloc double[] { 0, 1 };
            return Mac.CGGradientCreateWithColorComponents(Mac.DeviceRgb, parts, stops, 2);
        }
        public void DrawPath(Pen p, GraphicsPath path)
        {
            Stroke(p);
            Mac.CGContextAddPath(c, path.Handle);
            Mac.CGContextStrokePath(c);
        }

        public void FillRectangle(Brush b, float x, float y, float w, float h)
        {
            using (var path = new GraphicsPath())
            {
                path.AddPolygon(new[] { new PointF(x, y), new PointF(x + w, y), new PointF(x + w, y + h), new PointF(x, y + h) });
                FillPath(b, path);
            }
        }
        public void FillRectangle(Brush b, RectangleF r) { FillRectangle(b, r.X, r.Y, r.Width, r.Height); }
        public void DrawRectangle(Pen p, float x, float y, float w, float h)
        {
            DrawPolygon(p, new[] { new PointF(x, y), new PointF(x + w, y), new PointF(x + w, y + h), new PointF(x, y + h) });
        }
        public void FillEllipse(Brush b, float x, float y, float w, float h)
        {
            using (var path = new GraphicsPath()) { path.AddEllipse(x, y, w, h); FillPath(b, path); }
        }
        public void FillEllipse(Brush b, RectangleF r) { FillEllipse(b, r.X, r.Y, r.Width, r.Height); }
        public void DrawEllipse(Pen p, float x, float y, float w, float h) { Stroke(p); Mac.CGContextStrokeEllipseInRect(c, new CGRect(x, y, w, h)); }
        public void DrawEllipse(Pen p, RectangleF r) { DrawEllipse(p, r.X, r.Y, r.Width, r.Height); }
        public void FillPolygon(Brush b, PointF[] points)
        {
            using (var path = new GraphicsPath()) { path.AddPolygon(points); FillPath(b, path); }
        }
        public void DrawPolygon(Pen p, PointF[] points)
        {
            using (var path = new GraphicsPath()) { path.AddPolygon(points); DrawPath(p, path); }
        }
        public void DrawLine(Pen p, float x1, float y1, float x2, float y2) { DrawLines(p, new[] { new PointF(x1, y1), new PointF(x2, y2) }); }
        public void DrawLines(Pen p, Point[] points) { DrawLines(p, Array.ConvertAll(points, q => (PointF)q)); }
        public void DrawLines(Pen p, PointF[] points)
        {
            using (var path = new GraphicsPath())
            {
                for (int i = 1; i < points.Length; i++) path.AddLine(points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y);
                DrawPath(p, path);
            }
        }
        public void DrawBezier(Pen p, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            using (var path = new GraphicsPath()) { path.AddBezier(x1, y1, x2, y2, x3, y3, x4, y4); DrawPath(p, path); }
        }
        public void DrawArc(Pen p, float x, float y, float w, float h, float from, float sweep)
        {
            using (var path = new GraphicsPath()) { path.AddArc(x, y, w, h, from, sweep); DrawPath(p, path); }
        }

        // Quartz draws images bottom up, so flip back around the target.
        public void DrawNative(IntPtr image, float x, float y, float w, float h)
        {
            Mac.CGContextSaveGState(c);
            Mac.CGContextTranslateCTM(c, x, y + h);
            Mac.CGContextScaleCTM(c, 1, -1);
            Mac.CGContextDrawImage(c, new CGRect(0, 0, w, h), image);
            Mac.CGContextRestoreGState(c);
        }
        public void DrawImage(Image image, float x, float y, float w, float h)
        {
            IntPtr native = ((Bitmap)image).CreateImage();
            DrawNative(native, x, y, w, h);
            Mac.CFRelease(native);
        }
        public void DrawImage(Image image, RectangleF to, RectangleF from, GraphicsUnit unit)
        {
            var b = (Bitmap)image;
            var area = Rectangle.Intersect(Rectangle.Round(from), new Rectangle(0, 0, b.Width, b.Height));
            if (area.Width <= 0 || area.Height <= 0) return;
            IntPtr part = Mac.ImageFrom(b.Pixels + area.Y * b.Stride + area.X * 4, area.Width, area.Height, b.Stride);
            DrawNative(part, to.X, to.Y, to.Width, to.Height);
            Mac.CFRelease(part);
        }

        static IntPtr Attributed(string s, Font f)
        {
            IntPtr* keys = stackalloc IntPtr[] { Mac.FontKey, Mac.ContextColorKey };
            IntPtr* values = stackalloc IntPtr[] { f.Handle, Mac.True };
            IntPtr attributes = Mac.CFDictionaryCreate(IntPtr.Zero, keys, values, 2, Mac.KeyCalls, Mac.ValueCalls);
            IntPtr text = Mac.String(s);
            IntPtr result = Mac.CFAttributedStringCreate(IntPtr.Zero, text, attributes);
            Mac.CFRelease(text);
            Mac.CFRelease(attributes);
            return result;
        }
        static IntPtr Line(string s, Font f)
        {
            IntPtr text = Attributed(s, f), line = Mac.CTLineCreateWithAttributedString(text);
            Mac.CFRelease(text);
            return line;
        }
        // GDI+ measures with a small margin on both sides, which the layout relies on.
        public SizeF MeasureString(string s, Font f)
        {
            double up, down, gap;
            IntPtr line = Line(s, f);
            double w = Mac.CTLineGetTypographicBounds(line, out up, out down, out gap);
            Mac.CFRelease(line);
            return new SizeF((float)w + f.Size / 3, (float)(up + down + gap));
        }
        public void DrawString(string s, Font f, Brush b, RectangleF r, StringFormat format)
        {
            if (string.IsNullOrEmpty(s)) return;
            float margin = format.Alignment == StringAlignment.Center ? 0 : f.Size / 6;
            double width = r.Width - margin * 2;
            var lines = new Collections.Generic.List<IntPtr>();
            if (format.Wrap)
            {
                IntPtr text = Attributed(s, f), setter = Mac.CTTypesetterCreateWithAttributedString(text);
                for (nint at = 0; at < s.Length;)
                {
                    nint n = Math.Max(1, Mac.CTTypesetterSuggestLineBreak(setter, at, width));
                    lines.Add(Mac.CTTypesetterCreateLine(setter, new Mac.CFRange { Location = at, Length = n }));
                    at += n;
                }
                Mac.CFRelease(setter);
                Mac.CFRelease(text);
            }
            else
            {
                IntPtr line = Line(s, f);
                double up, down, gap;
                if (format.Trimming == StringTrimming.EllipsisCharacter && Mac.CTLineGetTypographicBounds(line, out up, out down, out gap) > r.Width)
                {
                    IntPtr dots = Line("\u2026", f), cut = Mac.CTLineCreateTruncatedLine(line, r.Width, 1, dots);
                    Mac.CFRelease(dots);
                    if (cut != IntPtr.Zero) { Mac.CFRelease(line); line = cut; }
                }
                lines.Add(line);
            }
            Fill(((SolidBrush)b).Color);
            double pitch = f.Size * 1.3, top = r.Y;
            if (format.LineAlignment == StringAlignment.Center) top += (r.Height - pitch * lines.Count) / 2;
            else if (format.LineAlignment == StringAlignment.Far) top += r.Height - pitch * lines.Count;
            foreach (IntPtr line in lines)
            {
                double up, down, gap, w = Mac.CTLineGetTypographicBounds(line, out up, out down, out gap);
                double x = format.Alignment == StringAlignment.Center ? r.X + (r.Width - w) / 2
                    : format.Alignment == StringAlignment.Far ? r.Right - margin - w : r.X + margin;
                Mac.CGContextSetTextPosition(c, x, top + (pitch + up - down) / 2);
                Mac.CTLineDraw(line, c);
                Mac.CFRelease(line);
                top += pitch;
            }
        }
    }
}

namespace System.Drawing.Text
{
    internal enum TextRenderingHint { SystemDefault, ClearTypeGridFit, AntiAlias }
}

namespace System.Drawing.Imaging
{
    internal enum PixelFormat { Format32bppArgb, Format32bppPArgb }
    internal enum ImageLockMode { ReadOnly, WriteOnly, ReadWrite }
    internal sealed class BitmapData { public IntPtr Scan0; public int Stride; }
}

namespace System.Drawing.Drawing2D
{
    internal enum SmoothingMode { Default, AntiAlias, HighQuality }
    internal enum InterpolationMode { Default, HighQualityBilinear, HighQualityBicubic }
    internal enum PixelOffsetMode { Default, HighQuality, Half }
    internal enum CombineMode { Replace, Intersect }
    internal enum DashStyle { Solid, Dash }
    internal enum LineCap { Flat, Round }
    internal enum LineJoin { Miter, Round }

    internal sealed class PathGradientBrush : Brush
    {
        public Color CenterColor;
        public Color[] SurroundColors;
        public PointF FocusScales;
        public PathGradientBrush(GraphicsPath p) { }
    }
    internal sealed class LinearGradientBrush : Brush
    {
        public readonly RectangleF Box;
        public readonly Color From, To;
        public readonly float Angle;
        public LinearGradientBrush(RectangleF box, Color from, Color to, float angle) { Box = box; From = from; To = to; Angle = angle; }
    }

    internal sealed class GraphicsPath : IDisposable
    {
        public IntPtr Handle = Mac.CGPathCreateMutable();
        bool open;

        public void Dispose()
        {
            if (Handle != IntPtr.Zero) Mac.CGPathRelease(Handle);
            Handle = IntPtr.Zero;
        }
        // Like GDI+, a new piece is joined to the end of the open figure.
        void Reach(double x, double y)
        {
            if (open) Mac.CGPathAddLineToPoint(Handle, IntPtr.Zero, x, y);
            else Mac.CGPathMoveToPoint(Handle, IntPtr.Zero, x, y);
            open = true;
        }
        public void CloseFigure()
        {
            if (open) Mac.CGPathCloseSubpath(Handle);
            open = false;
        }
        public void AddLine(float x1, float y1, float x2, float y2) { Reach(x1, y1); Reach(x2, y2); }
        public void AddPolygon(PointF[] points)
        {
            CloseFigure();
            foreach (var p in points) Reach(p.X, p.Y);
            CloseFigure();
        }
        public void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            Reach(x1, y1);
            Mac.CGPathAddCurveToPoint(Handle, IntPtr.Zero, x2, y2, x3, y3, x4, y4);
        }
        public void AddEllipse(RectangleF r) { AddEllipse(r.X, r.Y, r.Width, r.Height); }
        public void AddEllipse(float x, float y, float w, float h)
        {
            open = false;
            AddArc(x, y, w, h, 0, 360);
            CloseFigure();
        }
        public void AddArc(float x, float y, float w, float h, float from, float sweep)
        {
            double rx = w / 2.0, ry = h / 2.0, cx = x + rx, cy = y + ry;
            double a = Parameter(from, rx, ry), b = Parameter(from + sweep, rx, ry);
            int parts = Math.Max(1, (int)Math.Ceiling(Math.Abs(b - a) / (Math.PI / 2) - 1e-6));
            double step = (b - a) / parts, k = 4.0 / 3 * Math.Tan(step / 4);
            Reach(cx + rx * Math.Cos(a), cy + ry * Math.Sin(a));
            for (int i = 0; i < parts; i++, a += step)
            {
                double c0 = Math.Cos(a), s0 = Math.Sin(a), c1 = Math.Cos(a + step), s1 = Math.Sin(a + step);
                Mac.CGPathAddCurveToPoint(Handle, IntPtr.Zero,
                    cx + rx * (c0 - k * s0), cy + ry * (s0 + k * c0),
                    cx + rx * (c1 + k * s1), cy + ry * (s1 - k * c1),
                    cx + rx * c1, cy + ry * s1);
            }
        }
        // GDI+ measures the angle on the drawn ellipse, not on the circle it was squashed from.
        static double Parameter(double degrees, double rx, double ry)
        {
            double a = degrees * Math.PI / 180, turn = Math.Round(a / (Math.PI * 2)) * Math.PI * 2;
            if (Math.Abs(rx - ry) < 1e-6 || rx <= 0 || ry <= 0) return a;
            return turn + Math.Atan2(rx * Math.Sin(a - turn), ry * Math.Cos(a - turn));
        }
    }
}
