using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Collections.Generic;

sealed class Hub : Form
{
    public readonly Color white = C(0xf1f6ff), dim = C(0xa7b7d0), blue = C(0x72e0ff), pink = C(0xff8fbc),
                          panel = C(0x212c45), bg = C(0x12192b);
    public static Color C(int n)
    {
        return Color.FromArgb(255, Color.FromArgb(n));
    }
    class Hit
    {
        public Rectangle Rect;
        public Action Run;
        public string Tag;
    }
    readonly List<Hit> hits = new List<Hit>();
    Point hover = new Point(-1, -1);
    readonly Desk pet;
    readonly float dpi;
    readonly Bitmap icon;
    readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

    public Hub(Desk owner)
    {
        pet = owner;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = bg;
        Text = "桌宠 · 桌面助手";
        KeyPreview = true;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = Math.Max(1, Math.Min(2, g.DpiX / 96f));
        ClientSize = new Size(P(376), P(520));
        icon = pet.Icon.ToBitmap();
        KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
                Hide();
        };
        Deactivate += delegate
        {
            if (!IsDisposed)
                Hide();
        };
        FormClosed += delegate
        {
            icon.Dispose();
            foreach (Font f in fonts.Values)
                f.Dispose();
        };
        AllowDrop = true;
        DragEnter += pet.EnterFiles;
        DragDrop += pet.ReceiveFiles;
    }
    public void PositionAt(Point p, Rectangle area, int distance)
    {
        int x = p.X + distance + 12;
        if (x + Width > area.Right)
            x = p.X - distance - Width - 12;
        Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, x)),
                             Math.Max(area.Top, Math.Min(area.Bottom - Height - 6, p.Y - Height + 12)));
    }
    int P(int val)
    {
        return (int)Math.Round(dpi * val);
    }
    Font F(int size, bool bold)
    {
        string id = size.ToString() + bold;
        if (!fonts.ContainsKey(id))
            fonts[id] = new Font("Microsoft YaHei UI", size * dpi,
                                 bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        return fonts[id];
    }
    Rectangle R(int x, int y, int w, int h)
    {
        return new Rectangle(P(x), P(y), P(w), P(h));
    }
    void Box(Graphics g, Rectangle r, Color color, int radius)
    {
        if (r.Width < 1)
            return;
        int z = Math.Max(1, Math.Min(Math.Min(r.Width, r.Height), P(radius * 2)));
        using (var path = new GraphicsPath()) using (var b = new SolidBrush(color))
        {
            path.AddArc(r.Left, r.Top, z, z, 180, 90);
            path.AddArc(r.Right - z, r.Top, z, z, 270, 90);
            path.AddArc(r.Right - z, r.Bottom - z, z, z, 0, 90);
            path.AddArc(r.Left, r.Bottom - z, z, z, 90, 90);
            path.CloseFigure();
            g.FillPath(b, path);
        }
    }
    void Txt(Graphics g, string str, Rectangle r, Color c, int size, bool bold, bool center)
    {
        using (var fmt = new StringFormat {
            LineAlignment = StringAlignment.Center,
            Alignment = center ? StringAlignment.Center : StringAlignment.Near,
            FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter
        }) using (var brush = new SolidBrush(c)) g.DrawString(str, F(size, bold), brush, r, fmt);
    }
    void Button(Graphics g, string str, Rectangle r, Color c, Color fg, Action act)
    {
        hits.Add(new Hit { Rect = r, Run = act, Tag = str });
        if (r.Contains(hover))
            c = ControlPaint.Light(c, .18f);
        Box(g, r, c, 9);
        Txt(g, str, r, fg, 14, true, true);
    }
    void Meter(Graphics g, int x, string name, int percent, Color color)
    {
        string n = percent < 0 ? "…" : percent + "%";
        Txt(g, name + "   " + n, R(x, 307, 150, 23), white, 13, true, false);
        Box(g, R(x, 336, 152, 6), panel, 3);
        Box(g, R(x, 336, Math.Max(0, percent * 152 / 100), 6), color, 3);
    }
    void ShowLimit(Graphics g, Limits.Window window, int x, bool stale)
    {
        if (window == null)
            return;
        Color color = stale ? dim : window.Remaining <= 10 ? pink : blue;
        Txt(g, window.Label, R(x, 397, 87, 25), white, 13, true, false);
        Txt(g, window.Remaining + "%", R(x + 88, 394, 64, 29), color, 17, true, true);
        Box(g, R(x, 427, 152, 6), panel, 3);
        Box(g, R(x, 427, window.Remaining * 152 / 100, 6), color, 3);
        Txt(g, window.When, R(x, 438, 161, 24), dim, 12, false, false);
    }
    void DrawLimits(Graphics g)
    {
        var data = pet.Quota;
        bool cached = data.First != null || data.Second != null;
        bool stale = data.Error != null || data.Expired;
        Txt(g, "Codex 剩余额度", R(20, 355, 200, 32), white, 15, true, false);
        if (pet.EnabledQuota)
            Button(g, pet.Fetching ? "更新中" : "刷新", R(281, 355, 75, 31), panel, blue,
                   pet.RefreshLimits);
        if (!cached)
        {
            string status = !pet.EnabledQuota ? "已关闭，可在右键菜单开启监测"
                            : pet.Fetching    ? "正在读取 Codex 额度…"
                                              : data.Error ?? "等待 Codex 响应";
            Txt(g, status, R(20, 404, 337, 40), dim, 13, false, false);
        }
        else
        {
            ShowLimit(g, data.First ?? data.Second, 20, stale);
            if (data.First != null)
                ShowLimit(g, data.Second, 204, stale);
            string when = data.Updated.ToString("HH:mm");
            Txt(g,
                stale ? "数据已过期  ·  " + when + " 上次更新，请刷新"
                      : when + " 更新   ·   每 5 分钟自动刷新",
                R(20, 464, 337, 21), stale ? pink : dim, 12, false, false);
        }
    }

    public void UpdateView()
    {
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        hits.Clear();
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(bg);
        g.DrawImage(icon, R(18, 14, 44, 44));
        Txt(g, "POCKET", R(70, 10, 138, 26), blue, 18, true, false);
        Txt(g, "桌宠工具箱", R(70, 34, 220, 21), dim, 12, false, false);
        Button(g, "×", R(327, 19, 30, 30), panel, dim, Hide);
        Button(g, "微信", R(20, 72, 106, 40), C(0x1a3937), C(0x81edb7), delegate { Launch("wx"); });
        Button(g, "X  主页", R(135, 72, 106, 40), panel, white, delegate { Launch("https://x.com/home"); });
        Button(g, "GitHub", R(250, 72, 106, 40), panel, white, delegate { Launch("https://github.com/"); });
        Button(g, "翻译成中文", R(20, 130, 139, 42), blue, bg, delegate {
            Hide();
            pet.OpenChinese();
        });
        Txt(g, pet.KeyHint, R(170, 129, 188, 22), white, 13, true, false);
        Txt(g, "Google 翻译  ·  简体中文", R(170, 152, 190, 20), dim, 12, false, false);
        Txt(g, "素材箱", R(20, 206, 173, 24), white, 15, true, false);
        Button(g, "打开文件夹", R(234, 202, 122, 34), panel, blue, delegate { Launch(LocalTools.Shelf); });
        Txt(g, pet.StorageText, R(20, 241, 336, 22), dim, 12, false, false);
        Txt(g, "电脑状态", R(20, 276, 136, 26), white, 15, true, false);
        Txt(g, pet.stats.Busy ? "忙炸了！" : "运行中", R(265, 276, 91, 26), pet.stats.Busy ? pink : blue,
            12, true, true);
        Meter(g, 20, "CPU", pet.stats.Cpu, blue);
        Meter(g, 204, "内存", pet.stats.Ram, pink);
        DrawLimits(g);
        Txt(g, "双击打开   ·   左键摸头   ·   右键设置", R(12, 489, 352, 23), dim, 12, false, true);
        using (Pen edge = new Pen(C(0x36455e))) g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
    }

    void Launch(string target)
    {
        Hide();
        LocalTools.Open(target);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var h = hits.Find(x => x.Rect.Contains(e.Location));
        if (h != hits.Find(x => x.Rect.Contains(hover)))
            Invalidate();
        Cursor = h == null ? Cursors.Default : Cursors.Hand;
        hover = e.Location;
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = new Point(-1, -1);
        Invalidate();
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var h = hits.Find(x => x.Rect.Contains(e.Location));
        if (e.Button == MouseButtons.Left && h != null)
            h.Run();
    }
    public void CheckButtons()
    {
        foreach (var label in new[] { "微信", "X  主页", "GitHub", "打开文件夹", "翻译成中文", "×" })
            if (!hits.Exists(h => h.Tag == label))
                throw new Exception(label);
        if (hits.Count != (pet.EnabledQuota ? 7 : 6))
            throw new Exception("buttons");
    }
    public void Snapshot(string path)
    {
        using (var b = new Bitmap(Width, Height))
        {
            DrawToBitmap(b, ClientRectangle);
            b.Save(path, ImageFormat.Png);
        }
    }
}
