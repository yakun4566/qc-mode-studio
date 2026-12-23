using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static class Artwork
{
    public static readonly Color Ink = Color.FromArgb(21, 39, 55);
    public static readonly Color Muted = Color.FromArgb(82, 101, 117);
    public static readonly Color Teal = Color.FromArgb(0, 116, 110);
    public static readonly Color Edge = Color.FromArgb(216, 226, 232);
    public static readonly Color Mint = Color.FromArgb(118, 239, 207);

    public static void Round(Graphics g, Color color, float x, float y, float w, float h, float r)
    {
        using (var path = new GraphicsPath())
        using (var brush = new SolidBrush(color))
        {
            float d = 2 * r;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(brush, path);
        }
    }

    public static void Logo(Graphics g, float x, float y, float size)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 64, size / 64);
        Round(g, Ink, 0, 0, 64, 64, 15);
        using (var p = new Pen(Color.White, 5))
            g.DrawArc(p, 12, 12, 40, 41, 166, 208);
        Round(g, Color.White, 9, 32, 11, 18, 5);
        Round(g, Color.White, 44, 32, 11, 18, 5);
        Round(g, Mint, 24, 32, 4, 11, 2);
        Round(g, Mint, 30, 25, 4, 25, 2);
        Round(g, Mint, 36, 30, 4, 15, 2);
        g.Restore(state);
    }

    static void Oval(Graphics g, int x, int y, int w, int h, int light, int dark)
    {
        using (var b = new LinearGradientBrush(new Rectangle(x, y, w, h),
            Color.FromArgb(light, light + 13, light + 22), Color.FromArgb(dark, dark + 9, dark + 19), 50f))
            g.FillEllipse(b, x, y, w, h);
    }

    // Original vector artwork drawn in device-independent coordinates.
    public static void Banner(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(26, 66);
        Round(g, Ink, 0, 0, 800, 150, 16);
        g.SetClip(new Rectangle(380, 0, 400, 150));
        using (var p = new Pen(Color.FromArgb(50, 92, 199, 185), 0.9f))
            for (int n = 0; n < 17; n++)
                g.DrawBezier(p, 400, 150 + n * 2, 530, 145 - n * 6, 564, 40 + n * 9, 780, -40 + n * 4);
        g.TranslateTransform(655, 76);
        using (var ring = new Pen(Color.FromArgb(42, 125, 232, 219), 1))
            for (int r = 78; r <= 120; r += 14) g.DrawEllipse(ring, -r, -r, 2 * r, 2 * r);
        g.RotateTransform(-17);
        using (var p = new Pen(Color.FromArgb(7, 20, 31), 18))
        {
            g.DrawArc(p, -56, -56, 112, 120, 153, 234);
            p.Color = Color.FromArgb(104, 133, 148);
            p.Width = 9;
            g.DrawArc(p, -58, -60, 116, 122, 153, 234);
            p.Color = Color.FromArgb(189, 214, 219);
            p.Width = 1.7f;
            g.DrawArc(p, -62, -64, 124, 130, 169, 202);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var ear = g.Save();
            g.TranslateTransform(side * 44, 29);
            g.RotateTransform(side * 19);
            g.ScaleTransform(side, 1);
            Oval(g, -23, -35, 41, 73, 85, 4);
            Oval(g, -24, -32, 32, 67, 38, 3);
            Oval(g, -20, -25, 22, 51, 3, 26);
            Oval(g, -7, -35, 36, 70, 163, 27);
            Oval(g, -4, -33, 34, 68, 78, 14);
            Oval(g, 2, -30, 27, 61, 112, 29);
            Round(g, Mint, 13, 12, 3, 9, 1.5f);
            g.Restore(ear);
        }
        g.Restore(state);
    }
}
