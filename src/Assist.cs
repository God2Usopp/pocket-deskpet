using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk
{

    public readonly LoadInfo stats = new LoadInfo();
    public string StorageText = "把图片、视频或音乐拖给我，我帮你存一份。";
    public double Now
    {
        get {
            return TimeNow;
        }
    }
    Hub hub;
    double nextSample, noticeEnd;
    string notice = "";
    bool copying;
    ToolStripMenuItem gauge;

    public void RefreshTools()
    {
        if (hub != null && !hub.IsDisposed)
            hub.UpdateView();
        Render();
    }
    void OpenHub()
    {
        if (hub == null || hub.IsDisposed)
            hub = new Hub(this);
        hub.PositionAt(anchor, screen.WorkingArea, (int)(actor.k * 570));
        if (!hub.Visible)
            hub.Show();
        hub.UpdateView();
        hub.Activate();
    }
    void AddTools()
    {
        Item("打开工具箱       双击", OpenHub);
        Item("翻译成中文", delegate { OpenChinese(); });
        Item("打开微信", delegate { LocalTools.Open("wx"); });
        Item("打开素材箱", delegate { LocalTools.Open(LocalTools.Shelf); });
        AddMonitor();
        gauge = Item("常显 CPU 和内存", delegate {
            gauge.Checked = !gauge.Checked;
            Render();
        });
        menu.Items.Add(new ToolStripSeparator());
        AllowDrop = true;
        DragEnter += EnterFiles;
        DragDrop += ReceiveFiles;
        stats.Update();
        FormClosed += delegate
        {
            if (hub != null && !hub.IsDisposed)
                hub.Dispose();
        };
    }
    public void EnterFiles(object sender, DragEventArgs e)
    {
        e.Effect = DragDropEffects.None;
        if (copying || !e.Data.GetDataPresent(DataFormats.FileDrop) ||
            (e.AllowedEffect & DragDropEffects.Copy) == 0)
            return;
        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (files != null && Array.Exists(files, LocalTools.Media))
            e.Effect = DragDropEffects.Copy;
    }
    public async void ReceiveFiles(object sender, DragEventArgs e)
    {
        if (copying || !e.Data.GetDataPresent(DataFormats.FileDrop))
            return;
        string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (files == null || files.Length == 0)
            return;
        copying = true;
        StorageText = "正在复制到素材箱…";
        RefreshTools();
        int count = 0;
        try
        {
            count = await Task.Run(delegate {
                int ok = 0;
                foreach (var file in files)
                {
                    try
                    {
                        if (LocalTools.Save(file, LocalTools.Shelf) != null)
                            ok++;
                    }
                    catch (Exception)
                    {
                    }
                }
                return ok;
            });
        }
        finally
        {
            copying = false;
        }
        if (IsDisposed || Disposing)
            return;
        notice = count == 0 ? "未能收纳" : "已收好 " + count + " 份";
        StorageText = "已复制 " + count + " 份" +
                      (count < files.Length ? "，跳过或失败 " + (files.Length - count) + " 份" : "") +
                      "。原文件保留。";
        noticeEnd = Now + 4;
        if (count > 0)
            Pat();
        RefreshTools();
        if (count != files.Length)
            tray.ShowBalloonTip(3500, "桌宠 · 素材箱", StorageText, ToolTipIcon.Info);
    }
    void PollTools()
    {
        double t = Now;
        if (t < nextSample)
            return;
        nextSample = t + 1;
        if (t >= nextLimits)
            RefreshLimits();
        bool wasBusy = stats.Busy;
        stats.Update();
        if (stats.Busy && !wasBusy && t > noticeEnd && nap < 0)
        {
            notice = "忙炸了！";
            noticeEnd = t + 3;
        }
        if (hub != null && hub.Visible)
            hub.UpdateView();
        if (paused)
            Render();
    }
    void DrawBadge(double t)
    {
        bool showLoad = gauge != null && gauge.Checked;
        if (!showLoad && !copying && t > noticeEnd)
            return;
        string text = copying ? "正在收纳…"
                      : t <= noticeEnd
                          ? notice
                          : "CPU " + Math.Max(0, stats.Cpu) + "%   内存 " + Math.Max(0, stats.Ram) + "%";
        using (Graphics g = Graphics.FromImage(actor.Frame))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int fs = Math.Max(12, Math.Min(19, (int)(actor.k * 108)));
            using (Font f = new Font("Microsoft YaHei UI", fs, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                int w = Math.Min(actor.W - 4, (int)g.MeasureString(text, f).Width + 26), h = fs + 14;
                int x = actor.X - w / 2,
                    y = Math.Max(2, actor.Y - (int)((nap >= 0 ? 1060 : 1020) * actor.k) - h);
                Color color = stats.Busy ? Color.FromArgb(255, 141, 188) : Color.FromArgb(109, 225, 255);
                using (var path = new GraphicsPath())
                {
                    path.AddArc(x, y, h, h, 90, 180);
                    path.AddArc(x + w - h, y, h, h, 270, 180);
                    path.CloseFigure();
                    using (Brush b = new SolidBrush(Color.FromArgb(246, 17, 24, 43))) g.FillPath(b, path);
                    using (Pen pen = new Pen(color, 1.2f)) g.DrawPath(pen, path);
                }
                using (var br = new SolidBrush(color)) using (var fmt = new StringFormat {
                    LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center
                }) g.DrawString(text, f, br, new RectangleF(x, y, w, h), fmt);
            }
        }
    }
    void CheckTools()
    {
        Limits.Verify();
        LocalTools.Verify();
        TranslateZh.Verify();
        TestHotKey();
        stats.Update();
        using (var view = new Hub(this))
        {
            view.UpdateView();
            view.Snapshot("panel.png");
            view.CheckButtons();
            var data = new DataObject(DataFormats.FileDrop, new string[] { "test.png" });
            var e = new DragEventArgs(data, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None);
            EnterFiles(null, e);
            if (e.Effect != DragDropEffects.Copy)
                throw new Exception("drop");
            File.WriteAllText("verified.txt", "CPU " + stats.Cpu + " RAM " + stats.Ram);
        }
    }
}
