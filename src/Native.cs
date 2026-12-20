using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Threading;
using System.Reflection;
using System.Collections.Generic;

static class Native
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int RegisterWindowMessage(string text);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string name, string title);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp);
    public static readonly int BringHome = RegisterWindowMessage("PocketDeskPet.Home.726acf94");
    public static void SignalHome()
    {
        IntPtr h = FindWindow(null, "Pocket DeskPet");
        if (h != IntPtr.Zero && BringHome != 0)
            PostMessage(h, BringHome, IntPtr.Zero, IntPtr.Zero);
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct Blend
    {
        public byte op, flags, alpha, format;
    }
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr handle);
    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr handle, IntPtr dc);
    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr handle);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr handle);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr handle);
    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr dc, IntPtr h);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(IntPtr handle, IntPtr dst, ref Point pos, ref Size size,
                                                  IntPtr src, ref Point source, int key, ref Blend blend,
                                                  int flags);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hwnd, out RECT rc);
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int left, top, right, bottom;
    }
    public static void Present(IntPtr hwnd, Point pos, Bitmap img)
    {
        IntPtr dst = GetDC(IntPtr.Zero), src = CreateCompatibleDC(dst),
               hb = img.GetHbitmap(Color.FromArgb(0)), prev = SelectObject(src, hb);
        try
        {
            Point zero = Point.Empty;
            Size size = img.Size;
            Blend b = new Blend { alpha = 255, format = 1 };
            if (!UpdateLayeredWindow(hwnd, dst, ref pos, ref size, src, ref zero, 0, ref b, 2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            SelectObject(src, prev);
            DeleteObject(hb);
            DeleteDC(src);
            ReleaseDC(IntPtr.Zero, dst);
        }
    }
}
