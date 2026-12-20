using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

// Coordinates in the original 1086 x 1448 seated illustration.
// Inverse skeleton sampling, using premultiplied-alpha pixels throughout.
sealed class Puppet
{
    class Skin
    {
        public readonly int w, h;
        public readonly int[] c;
        public Skin(Bitmap source, int width)
        {
            w = width;
            h = (int)Math.Round(w * source.Height / (double)source.Width);
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(source, 0, 0, w, h);
                }
                c = new int[w * h];
                var data = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, b.PixelFormat);
                Marshal.Copy(data.Scan0, c, 0, c.Length);
                b.UnlockBits(data);
            }
        }
        static uint Mix(uint a, uint b, uint f)
        {
            const uint m = 0x00ff00ff;
            return ((((a & m) * (256 - f) + (b & m) * f) >> 8) & m) |
                   ((((a >> 8) & m) * (256 - f) + ((b >> 8) & m) * f) & 0xff00ff00);
        }
        public int Read(double x, double y)
        {
            if (x < 0 || y < 0 || x >= w - 1 || y >= h - 1)
                return 0;
            int u = (int)x, v = (int)y, i = u + v * w;
            uint fx = (uint)((x - u) * 256), fy = (uint)((y - v) * 256);
            return (int)Mix(Mix((uint)c[i], (uint)c[i + 1], fx),
                            Mix((uint)c[i + w], (uint)c[i + w + 1], fx), fy);
        }
    }
    // If there are no local illustrations, keep the utility available as a neutral dock button.
    static Bitmap Load(string name)
    {
        using (Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (input != null)
                using (Bitmap b = new Bitmap(input)) return new Bitmap(b);
        }
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", name);
        if (File.Exists(path))
        {
            try
            {
                using (var b = new Bitmap(path))
                {
                    if (b.Width >= 200 && b.Height >= 100 && b.Width <= 4096 && b.Height <= 4096 &&
                        Math.Abs((double)b.Width / b.Height - (name == "Sit.png" ? .75 : 2)) < .05)
                        return new Bitmap(b);
                }
            }
            catch (ArgumentException)
            {
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (OutOfMemoryException)
            {
            }
        }
        return null;
    }
    static void DockButton(Graphics g, float x, float y, float d)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var b = new SolidBrush(Color.FromArgb(23, 33, 57))) g.FillEllipse(b, x, y, d, d);
        using (var p = new Pen(Color.FromArgb(105, 229, 255), d * .035f))
            g.DrawEllipse(p, x + d * .025f, y + d * .025f, d * .95f, d * .95f);
        for (int i = 0; i < 3; i++)
        {
            float h = d * new float[] { .18f, .44f, .30f }[i];
            using (var p = new Pen(i == 2 ? Color.FromArgb(254, 141, 189) : Color.White, d * .085f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, x + d * (.33f + i * .17f), y + d * .67f, x + d * (.33f + i * .17f),
                           y + d * .67f - h);
            }
        }
    }
    public static double Clamp(double x, double lo, double hi)
    {
        return Math.Max(lo, Math.Min(x, hi));
    }
    static double Ease(double x)
    {
        x = Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }
    public static Icon MakeIcon()
    {
        using (Bitmap b = Load("Sit.png")) using (Bitmap icon = new Bitmap(64, 64))
        {
            using (Graphics g = Graphics.FromImage(icon))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                if (b == null)
                    DockButton(g, 0, 0, 64);
                else
                    g.DrawImage(
                        b, new Rectangle(0, 0, 64, 64),
                        new Rectangle(183 * b.Width / 1086, 0, 638 * b.Width / 1086, 638 * b.Width / 1086),
                        GraphicsUnit.Pixel);
            }
            IntPtr hi = icon.GetHicon();
            try
            {
                using (Icon i = Icon.FromHandle(hi)) return (Icon)i.Clone();
            }
            finally
            {
                DestroyIcon(hi);
            }
        }
    }
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr i);
    Skin sit, sleep, shut;
    readonly int[] canvas;
    public readonly int W, H, X, Y;
    public readonly double k;
    public readonly Bitmap Frame;
    static void Lid(Graphics g, float x, float y, float angle, float scale)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        g.ScaleTransform(scale, scale);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddBezier(-54, 10, -58, -34, 10, -38, 49, -24);
            p.AddBezier(49, -24, 72, 1, 53, 31, 15, 33);
            p.AddBezier(15, 33, -20, 36, -48, 31, -54, 10);
            using (LinearGradientBrush br = new LinearGradientBrush(
                       new Point(0, -27), new Point(0, 35), Color.FromArgb(108, 69, 105),
                       Color.FromArgb(230, 193, 214))) g.FillPath(br, p);
        }
        using (Pen pen = new Pen(Color.FromArgb(30, 13, 41), 9))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            g.DrawBezier(pen, -48, 9, -20, 24, 25, 28, 53, -4);
            pen.Width = 4;
            g.DrawBezier(pen, 26, 15, 41, 16, 55, 13, 63, 0);
        }
        g.Restore(state);
    }
    public Puppet(int height)
    {
        k = height / 1448.0;
        X = (int)Math.Ceiling(872 * k);
        Y = 38 + (int)Math.Ceiling(1250 * k);
        W = X * 2;
        H = Y + (int)Math.Ceiling(590 * k);
        Frame = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        canvas = new int[W * H];
        int res = (int)Math.Min(1086, Math.Max(192, height * 1.08));
        using (Bitmap b = Load("Sit.png"))
        {
            if (b == null)
                return;
            sit = new Skin(b, res);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(b.Width / 1086f, b.Height / 1448f);
                Lid(g, 453, 377, 7, -.82f);
                Lid(g, 615, 352, -13, .95f);
            }
            shut = new Skin(b, res);
        }
        using (Bitmap s = Load("Sleep.png")) sleep = s == null ? null : new Skin(s, (int)(res * 1.32));
    }
    public void Draw(double t, double gx, double gy, double pet, double lift, double drag, double nap)
    {
        if (sit == null)
        {
            using (Graphics g = Graphics.FromImage(Frame))
            {
                g.Clear(Color.Transparent);
                float d = (float)k * 414;
                DockButton(g, X - d / 2, Y - d - (float)(k * (26 + 12 * Math.Sin(3 * t))), d);
            }
            if (pet >= 0 && pet < 1.52)
                Effects(t, pet, false, 0);
            return;
        }
        bool asleep = nap >= 0 && sleep != null;
        bool blink = nap >= 0 || t % 4.75 < .115 || (t + 1.8) % 7.6 < .12 || (pet >= 0 && pet < .61);
        Skin img = asleep ? sleep : (blink ? shut : sit);
        double u = 1 / k, s = img.w / (asleep ? 1430.0 : 1086.0);
        double breath = Math.Sin(t * 2.46);
        double happy = pet < 0 ? 0 : Math.Exp(-2.85 * pet) * Math.Sin(pet * 13);
        double hop = pet < 0 ? 0 : Math.Max(0, Math.Sin(Math.Min(Math.PI, pet * 8))) * 58;
        double lean = gx * .054 + drag * .14 + happy * .18;
        double ca = Math.Cos(lean), sa = Math.Sin(lean);
        double phase = t * 3.65 + .52 * Math.Sin(t * 1.51);
        double f = Math.Sin(phase), f2 = Math.Sin(t * 2.17 + .4), f3 = Math.Cos(t * 2.17 + .4);
        double breathSleep = Math.Sin(t * 1.92);
        Array.Clear(canvas, 0, canvas.Length);
        int y0 = asleep ? Math.Max(0, Y - (int)(760 * k + 2)) : Math.Max(0, Y - (int)(1130 * k + 4));
        int y1 = asleep ? Math.Min(H, Y + 2) : H;
        for (int j = y0; j < y1; j++)
        {
            double row = (j + .5 - Y) * u + 932 + hop;
            double upper = Ease((737 - row) / 272);
            double down = Ease((row - 486) / 760);
            double curl = down * (f2 * 36 + f3 * (row - 890) * .075 + drag * 93);
            double breathY = breath * 9 * Ease((918 - row) / 510);
            double high = Ease((row - 870) / 145);
            double sleepY = (j + .5 - Y) * u;
            int edge = asleep ? (int)(730 * k + 1) : row < 430 ? (int)(455 * k + 1) : (int)(690 * k + 1);
            for (int i = X - edge; i < X + edge; i++)
            {
                double x = (i + .5 - X) * u + 543, y = row;
                if (asleep)
                {
                    double xx = x - 543 + 715;
                    y = sleepY * (1 - .019 * breathSleep * Ease((1350 - xx) / 700)) + 710;
                    canvas[j * W + i] = img.Read(xx * s - .5, y * s - .5);
                    continue;
                }
                double off = x - 543, ab = Math.Abs(off);
                if (row > 860 && ab < (row > 1150 ? 254 : 225) && high > 0)
                {
                    // Swing in depth around the knees with a small lateral pendulum.
                    double side = x < 535 ? -1 : 1;
                    double swing = side * f;
                    double bend = (.107 + .094 * swing + lift * .13);
                    double len = (row - 884) * high;
                    y += bend * len;
                    x -= len * (side * (.04 + .039 * swing) + .035 * f2 + drag * .052);
                    if ((x - 535) * side < 0)
                        continue;
                }
                else if (row > 480 && ab > 154 && ab > Math.Min(392, 142 + (row - 480) * .49))
                {
                    double weight = Ease((ab - Math.Min(365, 140 + (row - 480) * .45)) / 67);
                    x -= weight * curl;
                    y += weight * down * (Math.Abs(curl) * .31 + down * 16);
                }
                else if (row < 920)
                {
                    double ox = x - 540, oy = y - 488;
                    x += upper * ((ca - 1) * ox + sa * oy - 14 * gx);
                    y += upper * ((ca - 1) * oy - sa * ox - gy * 14 + 9 * happy) - breathY;
                    if (!blink && y > 294 && y < 435 && x > 395 && x < 686)
                    {
                        double dx = x < 530 ? x - 455 : x - 611, dy = x < 530 ? y - 377 : y - 354;
                        double wt = Ease(1.65 - (dx * dx / 2304 + dy * dy / 1089));
                        x -= gx * 10 * wt;
                        y -= gy * 6 * wt;
                    }
                }
                canvas[j * W + i] = img.Read(x * s - .5, y * s - .5);
            }
        }
        var data = Frame.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, Frame.PixelFormat);
        Marshal.Copy(canvas, 0, data.Scan0, canvas.Length);
        Frame.UnlockBits(data);
        if (asleep || (pet >= 0 && pet < 1.52) || lift > .33)
            Effects(t, pet, asleep, lift);
    }
    void Effects(double t, double pet, bool asleep, double lift)
    {
        using (Graphics g = Graphics.FromImage(Frame))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(X, Y);
            g.ScaleTransform((float)k, (float)k);
            if (asleep)
            {
                for (int i = 0; i < 3; i++)
                {
                    double p = (t * .42 + i / 3.0) % 1;
                    float x = (float)(-143 + p * 253 + 20 * Math.Sin(7 * p)), y = (float)(-710 - p * 350),
                          d = (float)(48 + p * 42);
                    int a = (int)(Math.Sin(Math.PI * p) * 245);
                    PointF[] z = { new PointF(x, y), new PointF(x + d, y), new PointF(x, y + d),
                                   new PointF(x + d, y + d) };
                    using (Pen pen = new Pen(Color.FromArgb(a, 19, 33, 70), 27))
                    {
                        pen.LineJoin = LineJoin.Round;
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        g.DrawLines(pen, z);
                        pen.Color = Color.FromArgb(a, 159, 231, 255);
                        pen.Width = 13;
                        g.DrawLines(pen, z);
                    }
                }
            }
            else if (pet >= 0 && pet < 1.52)
            {
                for (int i = 0; i < 5; i++)
                {
                    double p = (pet - .095 * i) / 1.1;
                    if (p < .001 || p > .999)
                        continue;
                    var st = g.Save();
                    g.TranslateTransform(
                        (float)((i % 2 == 0 ? 1 : -1) * (280 + 110 * p + 42 * i) + Math.Sin(p * 8) * 30),
                        (float)(-585 - 548 * p - 25 * i));
                    g.RotateTransform(i % 2 == 0 ? 12 : -16);
                    float size = (float)(1.08 * Math.Pow(Math.Sin(p * Math.PI), .4));
                    g.ScaleTransform(size, size);
                    using (GraphicsPath heart = new GraphicsPath())
                    {
                        heart.AddBezier(0, 55, -125, -22, -38, -94, 0, -39);
                        heart.AddBezier(0, -39, 44, -97, 115, -20, 0, 55);
                        using (Brush b = new SolidBrush(i % 2 == 0 ? Color.FromArgb(255, 77, 157)
                                                                   : Color.FromArgb(88, 229, 255)))
                            g.FillPath(b, heart);
                        using (Pen outline = new Pen(Color.FromArgb(54, 20, 76), 8))
                            g.DrawPath(outline, heart);
                        g.FillEllipse(Brushes.White, -36, -38, 15, 13);
                    }
                    g.Restore(st);
                }
            }
        }
    }
}
