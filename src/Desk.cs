using System;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

partial class Desk : Form
{
    Puppet actor;
    NotifyIcon tray;
    readonly System.Windows.Forms.Timer loop = new System.Windows.Forms.Timer();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    ToolStripMenuItem snooze, quiet, auto, hide, full;
    List<ToolStripMenuItem> sizes = new List<ToolStripMenuItem>();
    Point anchor, start, origin, previousMouse;
    bool pressed, moved, dock = true, hidden, paused, fullScreen;
    double gx, gy, drag, lift, last, nap = -1, pet = -10, lastActivity;
    int mode, check;
    Screen screen;
    int scaleBase;
    public bool Rendered;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == ZhKeyId)
        {
            OpenChinese();
            return;
        }
        if (m.Msg == Native.BringHome && actor != null)
        {
            if (hidden)
                ToggleHide();
            HomePos();
            return;
        }
        base.WndProc(ref m);
    }
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    protected override CreateParams CreateParams
    {
        get {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x80 | 0x8000000;
            return p;
        }
    }
    ToolStripMenuItem Item(string text, Action action)
    {
        var entry = new ToolStripMenuItem(text);
        entry.Click += delegate
        {
            action();
        };
        menu.Items.Add(entry);
        return entry;
    }
    void ResizePet(int n)
    {
        mode = n;
        if (actor != null)
            actor.Frame.Dispose();
        int height = (int)(new double[] { 1, 1.35, 1.82, 2.35 }[mode] * scaleBase);
        actor = new Puppet(height);
        ClientSize = actor.Frame.Size;
        for (int j = 0; j < sizes.Count; j++)
            sizes[j].Checked = (j == mode);
        Fit();
        Render();
    }
    void Fit()
    {
        Rectangle b = screen.Bounds, a = screen.WorkingArea;
        int margin = (int)(actor.k * 734) + 1;
        anchor.X = Math.Max(b.Left + margin, Math.Min(anchor.X, b.Right - margin));
        int foot = (int)Math.Ceiling(actor.k * 517);
        if (dock)
            anchor.Y = Math.Min(a.Bottom, b.Bottom - foot);
        anchor.Y = Math.Max(a.Top + (int)(1060 * actor.k + 36), Math.Min(anchor.Y, b.Bottom - foot));
    }
    void HomePos()
    {
        screen = Screen.PrimaryScreen;
        var b = screen.Bounds;
        var a = screen.WorkingArea;
        int bar = b.Bottom - a.Bottom;
        scaleBase = bar >= 40 && bar < 105 ? (int)(bar * 2.79) : Math.Max(136, Math.Min(208, b.Height / 7));
        dock = true;
        anchor = new Point(a.Left + (int)(a.Width * .125), a.Bottom);
        ResizePet(0);
    }
    void ToggleHide()
    {
        hidden = !hidden;
        hide.Text = hidden ? "显示桌宠" : "暂时隐藏";
        if (hidden)
            Hide();
        else
        {
            lastActivity = TimeNow;
            Show();
            Render();
        }
    }
    void SleepMode(bool value)
    {
        nap = value ? TimeNow : -1;
        lastActivity = TimeNow;
        pet = -10;
        snooze.Text = value ? "叫醒她" : "打个盹";
    }
    double TimeNow
    {
        get {
            return clock.Elapsed.TotalSeconds;
        }
    }
    public Desk(bool test)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Text = "Pocket DeskPet";
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = false;
        Icon = Puppet.MakeIcon();
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = true;
        menu.Font = new Font("Microsoft YaHei UI", 10);
        menu.Items.Add(
            new ToolStripLabel("  POCKET    /    桌宠  ") { ForeColor = Color.FromArgb(29, 86, 180) });
        menu.Items.Add(new ToolStripSeparator());
        AddTools();
        snooze = Item("打个盹", delegate {
            SleepMode(nap < 0);
            Render();
        });
        Item("摸摸头", delegate { Pat(); });
        Item("回到任务栏", delegate {
            if (hidden)
                ToggleHide();
            HomePos();
        });
        var size = new ToolStripMenuItem("调整大小");
        menu.Items.Add(size);
        foreach (string n in new string[] { "贴合任务栏", "小号   ×1.35", "中号   ×1.8", "大号   ×2.35" })
        {
            int id = sizes.Count;
            var s = new ToolStripMenuItem(n);
            s.Click += delegate
            {
                ResizePet(id);
            };
            size.DropDownItems.Add(s);
            sizes.Add(s);
        }
        auto = Item("闲置 3 分钟后打盹", delegate {
            auto.Checked = !auto.Checked;
            lastActivity = TimeNow;
        });
        auto.Checked = true;
        full = Item("全屏时自动躲开", delegate {
            full.Checked = !full.Checked;
            check = 0;
        });
        full.Checked = true;
        quiet = Item("暂停动作", delegate {
            paused = !paused;
            quiet.Checked = paused;
        });
        hide = Item("暂时隐藏", ToggleHide);
        menu.Items.Add(new ToolStripSeparator());
        Item("退出桌宠", delegate { Close(); });
        tray = new NotifyIcon() { Icon = Icon, Text = "桌宠 · 双击工具箱 / 右键菜单 / 拖入素材",
                                  ContextMenuStrip = menu, Visible = !test };
        tray.MouseClick += delegate(object o, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                ToggleHide();
        };
        screen = Screen.PrimaryScreen;
        HomePos();
        Location = new Point(anchor.X - actor.X, anchor.Y - actor.Y);
        loop.Interval = 33;
        loop.Tick += delegate
        {
            TickFrame();
        };
        Shown += delegate
        {
            if (!test)
                BindShortcut();
            Render();
            loop.Start();
        };
        FormClosed += delegate
        {
            loop.Stop();
            tray.Visible = false;
            tray.Dispose();
            actor.Frame.Dispose();
            menu.Dispose();
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
        FormClosed += delegate
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
        };
    }
    void DisplayChanged(object sender, EventArgs e)
    {
        if (!IsDisposed && IsHandleCreated)
            BeginInvoke((Action)HomePos);
    }
    void Pat()
    {
        if (nap >= 0)
            SleepMode(false);
        lastActivity = pet = TimeNow;
        paused = quiet.Checked = false;
        Render();
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            pressed = false;
            Capture = false;
            OpenHub();
        }
        base.OnMouseDoubleClick(e);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            start = Cursor.Position;
            origin = anchor;
            pressed = true;
            moved = false;
            Capture = true;
        }
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (pressed)
        {
            var p = Cursor.Position;
            int dx = p.X - start.X, dy = p.Y - start.Y;
            if (moved || Math.Abs(dx) + Math.Abs(dy) > 5)
            {
                moved = true;
                int nx = origin.X + dx;
                drag = Puppet.Clamp(drag + (nx - anchor.X) * .025, -1, 1);
                anchor = new Point(nx, origin.Y + dy);
                screen = Screen.FromPoint(p);
                dock = false;
                Fit();
                Location = new Point(anchor.X - actor.X, anchor.Y - actor.Y);
                lastActivity = TimeNow;
            }
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && pressed)
        {
            pressed = false;
            Capture = false;
            if (!moved)
            {
                Pat();
            }
            else
            {
                dock =
                    anchor.Y >=
                    Math.Min(screen.WorkingArea.Bottom, screen.Bounds.Bottom - (int)(517 * actor.k)) - 24;
                Fit();
                Render();
            }
        }
        if (e.Button == MouseButtons.Right)
            menu.Show(Cursor.Position);
        if (e.Button == MouseButtons.Middle)
            LocalTools.Open("wx");
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture)
            pressed = false;
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ResizePet(Math.Max(0, Math.Min(3, mode + Math.Sign(e.Delta))));
    }
    bool IsFull()
    {
        if (!full.Checked || menu.Visible || (hub != null && hub.Visible))
            return false;
        IntPtr h = Native.GetForegroundWindow();
        Native.RECT rc;
        if (h == IntPtr.Zero || h == Handle || !Native.GetWindowRect(h, out rc))
            return false;
        Rectangle b = screen.Bounds;
        if (rc.left > b.Left || rc.top > b.Top || rc.right < b.Right || rc.bottom < b.Bottom)
            return false;
        var buf = new System.Text.StringBuilder(128);
        GetClassName(h, buf, 128);
        string c = buf.ToString();
        return c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd";
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, System.Text.StringBuilder buf, int size);
    void TickFrame()
    {
        PollTools();
        if (check-- <= 0)
        {
            check = loop.Interval > 60 ? 5 : 18;
            bool f = IsFull();
            if (f != fullScreen)
            {
                fullScreen = f;
                if (f)
                    Hide();
                else if (!hidden)
                {
                    Show();
                    Render();
                }
            }
        }
        if (hidden || fullScreen || paused)
        {
            if (loop.Interval != 180)
                loop.Interval = 180;
            return;
        }
        int delay = nap >= 0 ? 80 : mode >= 2 ? 40 : 33;
        if (loop.Interval != delay)
            loop.Interval = delay;
        double t = TimeNow, dt = Math.Min(.14, t - last);
        last = t;
        var mouse = Cursor.Position;
        if (mouse != previousMouse)
        {
            previousMouse = mouse;
            lastActivity = t;
        }
        if (nap < 0 && auto.Checked && t - lastActivity > 180 && !pressed)
            SleepMode(true);
        double a = 1 - Math.Exp(-dt * 9);
        gx += (Math.Tanh((mouse.X - anchor.X) / (actor.k * 980)) - gx) * a;
        gy += (Math.Tanh((mouse.Y - anchor.Y + 560 * actor.k) / (actor.k * 770)) - gy) * a;
        lift += ((pressed && moved ? 1 : 0) - lift) * a;
        drag *= Math.Exp(-dt * 6);
        Render();
    }
    public void Render()
    {
        if (!IsHandleCreated || hidden || fullScreen)
            return;
        double t = TimeNow;
        actor.Draw(t, gx, gy, t - pet > 1.6 ? -1 : t - pet, lift, drag, nap);
        DrawBadge(t);
        Native.Present(Handle, new Point(anchor.X - actor.X, anchor.Y - actor.Y), actor.Frame);
        Rendered = true;
    }
    public void Check()
    {
        HomePos();
        if (!Rendered)
            throw new Exception("layer missing");
        CheckTools();
        for (int t = 0; t < 320; t++)
        {
            actor.Draw(t * .04, Math.Sin(t * .06), Math.Cos(t * .07), t % 40 * .04, t % 2, Math.Sin(t * .5),
                       t % 88 < 12 ? 1 : -1);
            Native.Present(Handle, new Point(anchor.X - actor.X, anchor.Y - actor.Y), actor.Frame);
        }
        for (int i = 0; i < 4; i++)
        {
            ResizePet(i);
            if (anchor.Y + actor.k * 516 > screen.Bounds.Bottom)
                throw new Exception("edge");
            SleepMode(true);
            Render();
            Pat();
        }
        HomePos();
    }
    static void Demo()
    {
        Directory.CreateDirectory("frames");
        var p = new Puppet(344);
        for (int i = 0; i < 126; i++)
        {
            double t = i * .06;
            double pet = t >= 2.16 && t < 3.72 ? t - 2.16 : -1;
            p.Draw(t + .3, Math.Sin(1.5 * t), Math.Cos(2 * t), pet, 0, 0, t >= 4.8 ? 1 : -1);
            using (Bitmap dest = new Bitmap(440, 458))
            {
                using (Graphics g = Graphics.FromImage(dest))
                {
                    using (Brush br = new LinearGradientBrush(
                               new Rectangle(0, 0, 440, 458), Color.FromArgb(27, 32, 57),
                               Color.FromArgb(13, 16, 33), 45f)) g.FillRectangle(br, 0, 0, 440, 458);
                    using (Brush edge = new SolidBrush(Color.FromArgb(49, 56, 83)))
                        g.FillRectangle(edge, 0, 317, 440, 141);
                    using (Pen pen = new Pen(Color.FromArgb(106, 126, 171), 2))
                        g.DrawLine(pen, 0, 317, 440, 317);
                    g.DrawImageUnscaled(p.Frame, 220 - p.X, 317 - p.Y);
                }
                dest.Save("frames/" + i.ToString("D3") + ".png", ImageFormat.Png);
            }
        }
        p.Frame.Dispose();
    }
    [STAThread]
    static int Main(string[] args)
    {
        Native.SetProcessDPIAware();
        if (args.Length == 1 && args[0] == "--check-quota")
        {
            var data = Limits.Query();
            if (data.Error != null)
            {
                File.WriteAllText("quota-check.txt", data.Error);
                return 2;
            }
            using (var form = new Desk(true))
            {
                form.Quota = data;
                Thread.Sleep(160);
                form.stats.Update();
                form.TestHotKey();
                using (var panel = new Hub(form)) panel.Snapshot("quota-check.png");
            }
            File.WriteAllText(
                "quota-check.txt",
                String.Join(" / ",
                            Array.ConvertAll(
                                new[] { data.First, data.Second },
                                w => w == null ? "n/a" : w.Label + " " + w.Remaining + "% " + w.When)));
            return 0;
        }
        if (args.Length == 1 && args[0] == "--preview")
        {
            Demo();
            return 0;
        }
        bool test = args.Length == 1 && args[0] == "--check";
        bool first;
        using (Mutex mutex = new Mutex(true, "Local\\PocketDeskPet.v1" + (test ? ".check" : ""), out first))
        {
            if (!first)
            {
                if (!test)
                    Native.SignalHome();
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new Desk(test))
            {
                if (test)
                {
                    try
                    {
                        var h = form.Handle;
                        form.Check();
                        form.Close();
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText("check-error.txt", ex.ToString());
                        return 1;
                    }
                }
                if (args.Length == 1 && args[0] == "--panel")
                    form.Shown += delegate
                    {
                        form.BeginInvoke((Action)form.OpenHub);
                    };
                Application.Run(form);
            }
        }
        return 0;
    }
}
