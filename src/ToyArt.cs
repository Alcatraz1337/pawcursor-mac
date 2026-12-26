using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Toy ids, artwork and hotspots, shared by the pointer itself and the Studio icons.
internal static partial class CursorToys
{
    public const int Default = 0;
    public const int Laser = 1;
    public const int Fish = 2;
    public const int Yarn = 3;
    public const int Feather = 4;
    public const int Mouse = 5;
    public const int Custom = 6;
    public const int Count = 7;

    static Bitmap FitToSquare(Image src, int size)
    {
        var dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(dst))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float pad = size * 0.04f;
            float avail = size - pad * 2;
            float scale = Math.Min(avail / Math.Max(1, src.Width), avail / Math.Max(1, src.Height));
            float dw = src.Width * scale, dh = src.Height * scale;
            g.DrawImage(src, (size - dw) * 0.5f, (size - dh) * 0.5f, dw, dh);
        }
        return dst;
    }

    static Point DetectHotspot(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        int bestDist = int.MaxValue;
        int bx = 2, by = 2;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (bmp.GetPixel(x, y).A > 140)
                {
                    int d = x + y;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bx = x;
                        by = y;
                    }
                }
            }
        }
        if (bestDist == int.MaxValue) return new Point(w / 2, h / 2);
        return new Point(Math.Min(w - 1, Math.Max(0, bx)), Math.Min(h - 1, Math.Max(0, by)));
    }

    public static Bitmap RenderCursorBitmap(int toyId, int size, out int hotX, out int hotY)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            DrawToyIcon(g, new RectangleF(0, 0, size, size), toyId, false, null, true);
        }
        switch (toyId)
        {
            case Laser:
                hotX = size / 2; hotY = size / 2;
                break;
            case Yarn:
                hotX = Math.Max(2, (int)Math.Round(size * 0.22));
                hotY = Math.Max(2, (int)Math.Round(size * 0.22));
                break;
            case Fish:
            case Feather:
                hotX = Math.Max(2, (int)Math.Round(size * 0.18));
                hotY = Math.Max(2, (int)Math.Round(size * 0.18));
                break;
            case Mouse:
                hotX = Math.Max(2, (int)Math.Round(size * 0.16));
                hotY = Math.Max(2, (int)Math.Round(size * 0.16));
                break;
            default:
                hotX = Math.Max(1, (int)Math.Round(size * 0.14));
                hotY = Math.Max(1, (int)Math.Round(size * 0.10));
                break;
        }
        return bmp;
    }

    // Shared crisp vector artwork rendered both as real Windows cursors and as Studio preview icons!
    public static void DrawToyIcon(Graphics g, RectangleF r, int toyId, bool darkBg, Bitmap customThumb, bool forCursor = false)
    {
        float s = Math.Min(r.Width, r.Height);
        float ox = r.X + (r.Width - s) * 0.5f;
        float oy = r.Y + (r.Height - s) * 0.5f;
        var st = g.Save();
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(s / 32f, s / 32f);

        switch (toyId)
        {
            case Default:
                DrawArrowIcon(g);
                break;
            case Laser:
                DrawLaserIcon(g, forCursor);
                break;
            case Fish:
                DrawFishIcon(g);
                break;
            case Yarn:
                DrawYarnIcon(g);
                break;
            case Feather:
                DrawFeatherIcon(g);
                break;
            case Mouse:
                DrawMouseIcon(g);
                break;
            case Custom:
                if (customThumb != null)
                {
                    g.DrawImage(customThumb, 2f, 2f, 28f, 28f);
                }
                else
                {
                    DrawCustomPlaceholderIcon(g, darkBg);
                }
                break;
        }
        g.Restore(st);
    }

    static void DrawArrowIcon(Graphics g)
    {
        PointF[] arrow = {
            new PointF(5.5f, 3.5f),
            new PointF(5.5f, 25.5f),
            new PointF(10.8f, 20.6f),
            new PointF(14.8f, 28.4f),
            new PointF(18.0f, 26.8f),
            new PointF(14.0f, 19.0f),
            new PointF(21.4f, 18.6f)
        };
        using (var sh = new SolidBrush(Color.FromArgb(42, 20, 18, 16)))
        {
            var sp = new PointF[arrow.Length];
            for (int i = 0; i < arrow.Length; i++) sp[i] = new PointF(arrow[i].X + 1.1f, arrow[i].Y + 1.4f);
            g.FillPolygon(sh, sp);
        }
        using (var fill = new SolidBrush(Color.White))
        using (var pen = new Pen(Color.FromArgb(34, 30, 34), 1.85f) { LineJoin = LineJoin.Round })
        {
            g.FillPolygon(fill, arrow);
            g.DrawPolygon(pen, arrow);
        }
    }

    static void DrawLaserIcon(Graphics g, bool forCursor)
    {
        // Multi-layered ruby laser dot with soft outer halo & bright hot core
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(1f, 1f, 30f, 30f);
            using (var pgb = new PathGradientBrush(gp))
            {
                pgb.CenterColor = Color.FromArgb(forCursor ? 210 : 185, 255, 36, 48);
                pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 24, 38) };
                pgb.FocusScales = new PointF(0.28f, 0.28f);
                g.FillPath(pgb, gp);
            }
        }
        using (var mid = new SolidBrush(Color.FromArgb(242, 255, 42, 52)))
            g.FillEllipse(mid, 10.2f, 10.2f, 11.6f, 11.6f);
        using (var ring = new Pen(Color.FromArgb(145, 255, 196, 202), 1.0f))
            g.DrawEllipse(ring, 10.8f, 10.8f, 10.4f, 10.4f);
        using (var core = new SolidBrush(Color.FromArgb(255, 255, 246, 246)))
            g.FillEllipse(core, 13.0f, 13.0f, 6.0f, 6.0f);
    }

    static void DrawFishIcon(Graphics g)
    {
        // Diagonal golden dried fish (Niboshi), mouth pointing cleanly to top-left (3,3)!
        var st = g.Save();
        g.TranslateTransform(16f, 16f);
        g.RotateTransform(45f);

        // Forked tail fin on the right (+X)
        PointF[] tail = {
            new PointF(6.5f, 0f),
            new PointF(14.5f, -5.8f),
            new PointF(12.2f, 0f),
            new PointF(14.5f, 5.8f)
        };
        using (var tFill = new SolidBrush(Color.FromArgb(228, 154, 68)))
        using (var outline = new Pen(Color.FromArgb(72, 38, 16), 1.75f) { LineJoin = LineJoin.Round })
        {
            g.FillPolygon(tFill, tail);
            g.DrawPolygon(outline, tail);

            // Dorsal fin
            using (var fin = new GraphicsPath())
            {
                fin.AddBezier(-2f, -4.5f, 1.5f, -8.8f, 5.2f, -7.8f, 5.5f, -3.8f);
                fin.CloseFigure();
                g.FillPath(tFill, fin);
                g.DrawPath(outline, fin);
            }

            // Plump tapered fish body pointing left (-14.5, 0)
            using (var body = new GraphicsPath())
            {
                body.AddBezier(-14.5f, 0f, -9.5f, -7.2f, 3.0f, -6.5f, 8.8f, 0f);
                body.AddBezier(8.8f, 0f, 3.0f, 6.5f, -9.5f, 7.2f, -14.5f, 0f);
                body.CloseFigure();
                using (var br = new LinearGradientBrush(new RectangleF(-15, -7, 25, 14),
                    Color.FromArgb(255, 224, 140), Color.FromArgb(204, 118, 42), 90f))
                    g.FillPath(br, body);
                // Crisp roasted belly highlight
                using (var hi = new SolidBrush(Color.FromArgb(145, 255, 245, 212)))
                    g.FillEllipse(hi, -9.5f, -3.5f, 12.0f, 3.6f);
                // Roasted grill marks
                using (var stripe = new Pen(Color.FromArgb(135, 134, 66, 22), 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(stripe, -4.2f, -3.8f, 3.4f, 7.6f, 250, 140);
                    g.DrawArc(stripe, -0.2f, -3.4f, 3.2f, 6.8f, 250, 140);
                    g.DrawArc(stripe, 3.4f, -2.6f, 2.6f, 5.2f, 250, 140);
                }
                g.DrawPath(outline, body);
            }

            // Cute gill curve & shiny eye
            using (var gill = new Pen(Color.FromArgb(145, 86, 44, 18), 1.3f) { StartCap = LineCap.Round })
                g.DrawArc(gill, -7.8f, -3.4f, 3.8f, 6.8f, 290, 140);
            using (var eye = new SolidBrush(Color.FromArgb(36, 24, 18)))
                g.FillEllipse(eye, -10.8f, -2.5f, 3.1f, 3.1f);
            using (var glint = new SolidBrush(Color.White))
                g.FillEllipse(glint, -10.3f, -2.1f, 1.2f, 1.2f);
        }
        g.Restore(st);
    }

    static void DrawYarnIcon(Graphics g)
    {
        // Cute dangling thread tail at bottom-right
        using (var tailPen = new Pen(Color.FromArgb(218, 72, 122), 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawBezier(tailPen, 21.5f, 22.5f, 26.8f, 24.0f, 23.2f, 28.8f, 29.2f, 28.4f);

        // Main plump pink yarn ball positioned toward top-left for snappy click feel
        RectangleF ball = new RectangleF(4.2f, 4.2f, 21.2f, 21.2f);
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(ball);
            using (var br = new LinearGradientBrush(ball, Color.FromArgb(255, 158, 192), Color.FromArgb(222, 72, 124), 135f))
                g.FillPath(br, gp);

            var clipSave = g.Save();
            g.SetClip(gp);
            // Woven criss-cross yarn strand arcs
            using (var arcHi = new Pen(Color.FromArgb(185, 255, 218, 232), 1.55f) { StartCap = LineCap.Round })
            using (var arcLo = new Pen(Color.FromArgb(145, 162, 34, 82), 1.45f) { StartCap = LineCap.Round })
            {
                g.DrawArc(arcLo, 2f, 8f, 19f, 14f, 195, 150);
                g.DrawArc(arcHi, 2f, 6.4f, 19f, 14f, 195, 150);
                g.DrawArc(arcLo, 6f, 13f, 20f, 14f, 195, 145);
                g.DrawArc(arcHi, 6f, 11.4f, 20f, 14f, 195, 145);

                g.DrawArc(arcLo, 10f, 1f, 14f, 22f, 105, 145);
                g.DrawArc(arcHi, 11.6f, 1f, 14f, 22f, 105, 145);
                g.DrawArc(arcLo, 4f, 1f, 14f, 22f, 110, 140);
            }
            // Soft top-left highlight
            using (var hi = new SolidBrush(Color.FromArgb(120, 255, 250, 252)))
                g.FillEllipse(hi, 7.6f, 6.8f, 6.2f, 4.2f);
            g.Restore(clipSave);

            using (var edge = new Pen(Color.FromArgb(92, 26, 54), 1.75f))
                g.DrawPath(edge, gp);
        }
    }

    static void DrawFeatherIcon(Graphics g)
    {
        // Graceful diagonal teasing feather pointing cleanly to top-left (2,2)!
        var st = g.Save();
        g.TranslateTransform(16f, 16f);
        g.RotateTransform(45f);

        using (var outline = new Pen(Color.FromArgb(44, 58, 66), 1.7f) { LineJoin = LineJoin.Round })
        using (var plume = new GraphicsPath())
        {
            // Plume silhouette with cute natural feather notches
            plume.AddBezier(-14.5f, 0f, -9.5f, -6.2f, -3.0f, -7.2f, 2.0f, -5.8f);
            plume.AddLine(2.0f, -5.8f, 0.5f, -3.2f);
            plume.AddLine(0.5f, -3.2f, 4.2f, -5.4f);
            plume.AddBezier(4.2f, -5.4f, 8.8f, -4.6f, 11.2f, -2.2f, 11.5f, 0f);
            plume.AddBezier(11.5f, 0f, 10.5f, 3.8f, 5.5f, 6.2f, -0.5f, 6.2f);
            plume.AddLine(-0.5f, 6.2f, 0.6f, 3.5f);
            plume.AddLine(0.6f, 3.5f, -3.2f, 6.0f);
            plume.AddBezier(-3.2f, 6.0f, -8.8f, 5.6f, -12.5f, 2.8f, -14.5f, 0f);
            plume.CloseFigure();

            using (var br = new LinearGradientBrush(new RectangleF(-15, -7, 28, 14),
                Color.FromArgb(88, 224, 198), Color.FromArgb(255, 134, 102), 18f))
                g.FillPath(br, plume);
            g.DrawPath(outline, plume);
        }
        // White quill shaft extending to tiny teaser wand handle at bottom-right
        using (var quill = new Pen(Color.FromArgb(245, 255, 252, 246), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(quill, -11.5f, 0f, 14.5f, 0f);
        using (var tipDot = new SolidBrush(Color.FromArgb(255, 246, 226)))
            g.FillEllipse(tipDot, -14.8f, -1.6f, 3.2f, 3.2f);
        g.Restore(st);
    }

    static void DrawMouseIcon(Graphics g)
    {
        // Adorable diagonal plush toy mouse pointing cleanly to top-left (nose at ~3,3)!
        var st = g.Save();
        g.TranslateTransform(15.5f, 15.5f);
        g.RotateTransform(45f);

        // Curled pink string tail at bottom-right (tucked cleanly inside 32x32 bounds)
        using (var tailPen = new Pen(Color.FromArgb(240, 140, 166), 1.85f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawBezier(tailPen, 8.2f, 0.5f, 12.6f, -1.2f, 11.4f, 5.4f, 14.0f, 3.6f);

        using (var outline = new Pen(Color.FromArgb(52, 56, 68), 1.7f) { LineJoin = LineJoin.Round })
        {
            // Plump pear-shaped mouse body pointing left (-13.5, 0)
            using (var body = new GraphicsPath())
            {
                body.AddBezier(-13.2f, 0f, -8.5f, -5.8f, 2.5f, -8.2f, 8.2f, -4.6f);
                body.AddBezier(8.2f, -4.6f, 11.4f, -2.5f, 11.4f, 2.5f, 8.2f, 4.6f);
                body.AddBezier(8.2f, 4.6f, 2.5f, 8.2f, -8.5f, 5.8f, -13.2f, 0f);
                body.CloseFigure();
                using (var br = new LinearGradientBrush(new RectangleF(-14, -8, 26, 16),
                    Color.FromArgb(228, 232, 240), Color.FromArgb(148, 156, 172), 90f))
                    g.FillPath(br, body);
                // Soft dorsal highlight
                using (var hi = new SolidBrush(Color.FromArgb(125, 255, 255, 255)))
                    g.FillEllipse(hi, -4.5f, -4.5f, 9.8f, 4.2f);
                g.DrawPath(outline, body);
            }

            // Two round ears with sweet pink insides
            using (var earOuter = new SolidBrush(Color.FromArgb(182, 188, 202)))
            using (var earPink = new SolidBrush(Color.FromArgb(250, 166, 188)))
            {
                // Top ear
                g.FillEllipse(earOuter, -5.6f, -9.2f, 6.2f, 6.2f);
                g.FillEllipse(earPink, -4.3f, -7.9f, 3.6f, 3.6f);
                g.DrawEllipse(outline, -5.6f, -9.2f, 6.2f, 6.2f);
                // Bottom ear
                g.FillEllipse(earOuter, -5.6f, 3.0f, 6.2f, 6.2f);
                g.FillEllipse(earPink, -4.3f, 4.3f, 3.6f, 3.6f);
                g.DrawEllipse(outline, -5.6f, 3.0f, 6.2f, 6.2f);
            }

            // Tiny shiny bead eyes
            using (var eye = new SolidBrush(Color.FromArgb(30, 30, 38)))
            {
                g.FillEllipse(eye, -9.2f, -2.8f, 2.2f, 2.2f);
                g.FillEllipse(eye, -9.2f, 0.8f, 2.2f, 2.2f);
            }
            // Cute pink button nose right at the pointer tip!
            using (var nose = new SolidBrush(Color.FromArgb(246, 118, 146)))
                g.FillEllipse(nose, -14.4f, -1.6f, 3.2f, 3.2f);
        }
        g.Restore(st);
    }

    static void DrawCustomPlaceholderIcon(Graphics g, bool darkBg)
    {
        Color stroke = darkBg ? Color.FromArgb(180, 186, 204) : Color.FromArgb(124, 116, 108);
        using (var pen = new Pen(stroke, 1.8f) { DashStyle = DashStyle.Dash })
        using (var path = new GraphicsPath())
        {
            float r = 6f, x = 4f, y = 4f, w = 24f, h = 24f;
            path.AddArc(x, y, r * 2, r * 2, 180, 90);
            path.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
            path.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();
            g.DrawPath(pen, path);
        }
        using (var plus = new Pen(Color.FromArgb(232, 114, 42), 2.3f) { StartCap = LineCap.Round })
        {
            g.DrawLine(plus, 16f, 10.5f, 16f, 21.5f);
            g.DrawLine(plus, 10.5f, 16f, 21.5f, 16f);
        }
    }
}
