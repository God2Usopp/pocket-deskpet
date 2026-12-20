using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Desk
{
    const int ZhKeyId = 0x47A1;
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    bool bound;
    TranslateZh translator;
    public string KeyHint
    {
        get {
            return bound ? "Ctrl + Alt + T" : "快捷键不可用，点左侧";
        }
    }
    void BindShortcut()
    {
        bound = RegisterHotKey(Handle, ZhKeyId, 0x4003, (uint)Keys.T);
        if (!bound)
            tray.ShowBalloonTip(3500, "桌宠 · 快捷键不可用", "请在工具箱点「翻译成中文」。",
                                ToolTipIcon.Info);
        FormClosed += delegate
        {
            if (bound && IsHandleCreated)
                UnregisterHotKey(Handle, ZhKeyId);
            if (translator != null && !translator.IsDisposed)
                translator.Dispose();
        };
    }
    public void OpenChinese()
    {
        if (hub != null && !hub.IsDisposed)
            hub.Hide();
        if (translator == null || translator.IsDisposed)
        {
            translator = new TranslateZh();
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            translator.Location = new Point(area.Left + Math.Max(0, (area.Width - translator.Width) / 2),
                                            area.Top + Math.Max(0, (area.Height - translator.Height) / 2));
        }
        translator.Show();
        translator.Activate();
        translator.FocusInput();
    }
    void TestHotKey()
    {
        bound = RegisterHotKey(Handle, ZhKeyId, 0x4003, (uint)Keys.T);
        if (bound)
            UnregisterHotKey(Handle, ZhKeyId);
        System.IO.File.WriteAllText("shortcut-test.txt", KeyHint);
    }
}
sealed class TranslateZh : Form
{
    readonly TextBox input = new TextBox();
    readonly Label message = new Label();
    readonly Button submit = new Button();
    readonly Color cyan = Color.FromArgb(114, 224, 255), dim = Color.FromArgb(178, 193, 220);
    const string Hint = "确认后在浏览器打开 Google 翻译，文字会包含在网址中。";
    public TranslateZh()
    {
        AutoScaleMode = AutoScaleMode.None;
        Text = "桌宠 · 翻译成中文";
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        KeyPreview = true;
        BackColor = Color.FromArgb(18, 25, 43);
        ForeColor = Color.White;
        float k;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = Math.Min(2, Math.Max(1, g.DpiX / 96f));
        Func<int, int> p = n => (int)Math.Round(k * n);
        ClientSize = new Size(p(480), p(299));
        Font = new Font("Microsoft YaHei UI", p(13), FontStyle.Regular, GraphicsUnit.Pixel);
        var heading =
            new Label { Text = "自动识别语言   →   简体中文", ForeColor = cyan,
                        TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Font, FontStyle.Bold) };
        heading.SetBounds(p(18), p(8), p(430), p(33));
        input.Multiline = true;
        input.AcceptsReturn = true;
        input.ScrollBars = ScrollBars.Vertical;
        input.BackColor = Color.FromArgb(33, 44, 69);
        input.ForeColor = Color.White;
        input.BorderStyle = BorderStyle.None;
        input.Font = new Font("Microsoft YaHei UI", p(15), FontStyle.Regular, GraphicsUnit.Pixel);
        input.SetBounds(p(25), p(56), p(430), p(124));
        Paint += delegate(object sender, PaintEventArgs e)
        {
            using (var fill = new SolidBrush(input.BackColor))
                e.Graphics.FillRectangle(fill, p(17), p(47), p(446), p(143));
        };
        message.ForeColor = dim;
        message.TextAlign = ContentAlignment.MiddleLeft;
        message.SetBounds(p(16), p(191), p(450), p(38));
        submit.Text = "翻译成中文  ↵";
        submit.BackColor = cyan;
        submit.ForeColor = BackColor;
        submit.FlatStyle = FlatStyle.Flat;
        submit.FlatAppearance.BorderSize = 0;
        submit.SetBounds(p(300), p(237), p(163), p(42));
        submit.Click += delegate
        {
            Submit();
        };
        var keys = new Label { Text = "Shift + Enter 换行    Esc 取消", ForeColor = dim,
                               TextAlign = ContentAlignment.MiddleLeft };
        keys.SetBounds(p(16), p(237), p(278), p(42));
        Controls.AddRange(new Control[] { input, heading, message, submit, keys });
        input.BringToFront();
        input.TextChanged += delegate
        {
            ValidateText();
        };
        KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                Close();
            }
            else if (e.KeyCode == Keys.Enter && !e.Shift && input.Focused)
            {
                e.SuppressKeyPress = true;
                Submit();
            }
        };
        ValidateText();
    }
    public void FocusInput()
    {
        input.Focus();
    }
    static string Address(string raw)
    {
        string text = raw.Trim();
        if (text.Length == 0 || text.Length > 5000)
            return null;
        string encoded;
        try
        {
            encoded = Uri.EscapeDataString(text);
        }
        catch (UriFormatException)
        {
            return null;
        }
        if (encoded.Length > 14500)
            return null;
        return "https://translate.google.com/?sl=auto&tl=zh-CN&text=" + encoded + "&op=translate";
    }
    void ValidateText()
    {
        bool blank = String.IsNullOrWhiteSpace(input.Text);
        submit.Enabled = Address(input.Text) != null;
        message.Text = blank            ? "按 Ctrl + V 粘贴，或直接输入原文。"
                       : submit.Enabled ? Hint
                                        : "文字太长或格式有误，请分段翻译。";
    }
    void Submit()
    {
        string url = Address(input.Text);
        if (url == null)
        {
            ValidateText();
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            Close();
        }
        catch (Exception)
        {
            message.Text = "无法启动默认浏览器，请检查浏览器设置。";
        }
    }
    public static void Verify()
    {
        string t = "Hello & welcome! #1?\r\nこんにちは 😀";
        var url = new Uri(Address(t));
        if (url.Host != "translate.google.com" || !url.Query.Contains("sl=auto&tl=zh-CN&text=") ||
            url.Fragment != "")
            throw new Exception("route");
        string q = url.Query.Split('&') [2].Substring(5);
        if (Uri.UnescapeDataString(q) != t || Address("  ") != null ||
            Address(new string('A', 5001)) != null)
            throw new Exception("encoding");
        using (var dialog = new TranslateZh())
        {
            dialog.Opacity = 0;
            dialog.Show();
            dialog.Update();
            if (dialog.submit.Enabled)
                throw new Exception("blank");
            dialog.input.Text = t;
            if (!dialog.submit.Enabled)
                throw new Exception("valid");
            using (var b = new Bitmap(dialog.Width, dialog.Height))
            {
                dialog.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                b.Save("zh-test.png", System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
