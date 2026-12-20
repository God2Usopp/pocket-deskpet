using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
sealed class LoadInfo
{
    [StructLayout(LayoutKind.Sequential)]
    struct Mem
    {
        public uint size, load;
        public ulong ram, free, swap, swapFree, vm, vmFree, ext;
    }
    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref Mem state);
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    long oldIdle, oldTotal;
    public int Cpu = -1, Ram = -1;
    public void Update()
    {
        var m = new Mem();
        m.size = (uint)Marshal.SizeOf(typeof(Mem));
        if (GlobalMemoryStatusEx(ref m))
            Ram = (int)m.load;
        long idle, k, u;
        if (GetSystemTimes(out idle, out k, out u))
        {
            long total = k + u, delta = total - oldTotal;
            if (oldTotal > 0 && delta > 0)
                Cpu = (int)Math.Round(Puppet.Clamp(100.0 * (delta - (idle - oldIdle)) / delta, 0, 100));
            oldIdle = idle;
            oldTotal = total;
        }
    }
    public bool Busy
    {
        get {
            return Cpu >= 85 || Ram >= 90;
        }
    }
}
static class LocalTools
{
    public static string Shelf
    {
        get {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                                "PocketDeskPet 素材箱");
        }
    }
    static readonly HashSet<string> types =
        new HashSet<string>((".png .apng .jpg .jpeg .bmp .gif .webp .avif .heic .tif .tiff .psd .mp4 " +
                             ".mov .mkv .wmv .avi .webm .m4v .wav .mp3 .m4a .flac .ogg .aac")
                                .Split(' '),
                            StringComparer.OrdinalIgnoreCase);
    public static bool Media(string path)
    {
        return types.Contains(Path.GetExtension(path));
    }
    public static string Save(string src, string folder)
    {
        if (!Media(src) || !File.Exists(src))
            return null;
        Directory.CreateDirectory(folder);
        string file = Path.GetFileName(src), dst = Path.Combine(folder, file);
        if (String.Equals(Path.GetFullPath(dst), Path.GetFullPath(src), StringComparison.OrdinalIgnoreCase))
            return null;
        for (int i = 1;; i++)
        {
            try
            {
                File.Copy(src, dst, false);
                return dst;
            }
            catch (IOException)
            {
                if (!File.Exists(dst) || i > 999)
                    throw;
            }
            dst = Path.Combine(folder, Path.GetFileNameWithoutExtension(file) + " (" + i + ")" +
                                           Path.GetExtension(file));
        }
    }
    public static string WeChatPath()
    {
        foreach (string name in new[] { "Weixin", "WeChat" })
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    try
                    {
                        string path = process.MainModule.FileName;
                        if (string.Equals(Path.GetFileName(path), name + ".exe",
                                          StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(path))
                            return path;
                    }
                    catch (System.ComponentModel.Win32Exception)
                    {
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            }
        }
        foreach (string root in new string[] {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
                 })
        {
            foreach (string sub in new string[] { @"Tencent\Weixin\Weixin.exe",
                                                  @"Tencent\WeChat\WeChat.exe", @"Weixin\Weixin.exe",
                                                  @"WeChat\WeChat.exe" })
            {
                string f = Path.Combine(root, sub);
                if (File.Exists(f))
                    return f;
            }
        }
        return null;
    }
    public static void Open(string target)
    {
        try
        {
            if (target == "wx")
            {
                target = WeChatPath();
                if (target == null)
                    throw new Exception("请先启动一次微信，或检查默认安装路径。");
            }
            if (target == Shelf)
                Directory.CreateDirectory(target);
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "桌宠 · 无法打开");
        }
    }
    public static void Verify()
    {
        string f = Path.Combine(Environment.CurrentDirectory, "verify-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(f);
        string src = Path.Combine(f, "图.png"), to = Path.Combine(f, "收纳");
        File.WriteAllText(src, "A");
        string a = Save(src, to);
        File.WriteAllText(src, "B");
        string b = Save(src, to);
        if (File.ReadAllText(a) != "A" || File.ReadAllText(b) != "B" || !File.Exists(src) ||
            Media("do.exe") || Save(a, to) != null)
            throw new Exception("copy");
        var meter = new LoadInfo();
        meter.Update();
        System.Threading.Thread.Sleep(150);
        meter.Update();
        if (meter.Ram < 0 || meter.Cpu < 0)
            throw new Exception("counters");
    }
}
