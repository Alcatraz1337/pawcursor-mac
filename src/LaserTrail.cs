using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Path and drawing of the laser trail. The host half of this class owns the window and bmpG.
internal sealed partial class LaserOverlay
{
    struct TrailPt
    {
        public float X, Y;
        public double Time;
    }

    const int MaxPts = 14;
    const double TrailLife = 0.20;
    const int MaxBox = 380;

    readonly TrailPt[] pts = new TrailPt[MaxPts];
    int ptCount;
    double lastIdlePaint = -1;

    // Records the pointer and finds the box the trail covers. Returns false when there is nothing new to paint.
    bool Track(Point cursorPos, double time, float dpi, out int ox, out int oy, out int w, out int h)
    {
        ox = oy = w = h = 0;
        bool moved = ptCount == 0 ||
            Math.Abs(pts[ptCount - 1].X - cursorPos.X) + Math.Abs(pts[ptCount - 1].Y - cursorPos.Y) >= 2f;

        if (moved)
        {
            if (ptCount == MaxPts)
            {
                Array.Copy(pts, 1, pts, 0, MaxPts - 1);
                ptCount = MaxPts - 1;
            }
            pts[ptCount++] = new TrailPt { X = cursorPos.X, Y = cursorPos.Y, Time = time };
        }
        else if (ptCount > 0)
        {
            pts[ptCount - 1].Time = time;
        }

        // Expire old trail tail points while always keeping the live cursor point
        int keep = 0;
        for (int i = 0; i < ptCount - 1; i++)
        {
            if (time - pts[i].Time <= TrailLife)
                pts[keep++] = pts[i];
        }
        if (ptCount > 0)
            pts[keep++] = pts[ptCount - 1];
        ptCount = keep;

        // Throttle gentle breathing halo repaints when stationary
        if (ptCount <= 1 && lastIdlePaint > 0 && time - lastIdlePaint < 0.05)
            return false;
        if (ptCount <= 1) lastIdlePaint = time;
        else lastIdlePaint = -1;

        float pad = Math.Max(26f, 28f * dpi);
        float minX = cursorPos.X - pad, maxX = cursorPos.X + pad;
        float minY = cursorPos.Y - pad, maxY = cursorPos.Y + pad;
        for (int i = 0; i < ptCount; i++)
        {
            if (pts[i].X - pad < minX) minX = pts[i].X - pad;
            if (pts[i].X + pad > maxX) maxX = pts[i].X + pad;
            if (pts[i].Y - pad < minY) minY = pts[i].Y - pad;
            if (pts[i].Y + pad > maxY) maxY = pts[i].Y + pad;
        }

        ox = (int)Math.Floor(minX);
        oy = (int)Math.Floor(minY);
        w = Math.Min(MaxBox, Math.Max(64, (int)Math.Ceiling(maxX - ox)));
        h = Math.Min(MaxBox, Math.Max(64, (int)Math.Ceiling(maxY - oy)));
        // Re-center box on cursor if clamped by MaxBox during ultra-fast flicks
        if (maxX - minX > MaxBox) ox = cursorPos.X - w / 2;
        if (maxY - minY > MaxBox) oy = cursorPos.Y - h / 2;
        return true;
    }

    void DrawTrail(Point cursorPos, double time, float dpi, int ox, int oy)
    {
        // Draw silky tapered crimson laser trail
        for (int i = 1; i < ptCount; i++)
        {
            double age = (time - pts[i - 1].Time) / TrailLife;
            double fade = Math.Max(0, 1.0 - age);
            fade = fade * fade;
            if (fade <= 0.02) continue;

            float x0 = pts[i - 1].X - ox, y0 = pts[i - 1].Y - oy;
            float x1 = pts[i].X - ox, y1 = pts[i].Y - oy;
            float prog = (float)i / Math.Max(1, ptCount - 1);

            float outerW = (3.2f + 7.2f * prog) * dpi;
            float coreW = (1.2f + 2.8f * prog) * dpi;
            using (var outer = new Pen(Color.FromArgb((int)(92 * fade * prog), 255, 36, 52), outerW) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                bmpG.DrawLine(outer, x0, y0, x1, y1);
            using (var inner = new Pen(Color.FromArgb((int)(185 * fade * prog), 255, 165, 175), coreW) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                bmpG.DrawLine(inner, x0, y0, x1, y1);
        }

        // Subtle pulsing ruby halo right under the live laser dot
        float cx = cursorPos.X - ox, cy = cursorPos.Y - oy;
        float pulse = 1.0f + 0.14f * (float)Math.Sin(time * 5.2);
        float haloR = 16f * dpi * pulse;
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(cx - haloR, cy - haloR, haloR * 2, haloR * 2);
            using (var pgb = new PathGradientBrush(gp))
            {
                pgb.CenterColor = Color.FromArgb(105, 255, 32, 48);
                pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 20, 38) };
                bmpG.FillPath(pgb, gp);
            }
        }
    }
}
