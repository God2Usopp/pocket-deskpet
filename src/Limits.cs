using System.Windows.Forms;
using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Text;

sealed class Limits
{
    public sealed class Window
    {
        public int Remaining;
        public int Minutes;
        public DateTime? Reset;
        public string Label
        {
            get {
                if (Minutes == 10080)
                    return "每周";
                if (Minutes % 60 == 0)
                    return (Minutes / 60) + " 小时";
                return Minutes + " 分钟";
            }
        }
        public string When
        {
            get {
                return !Reset.HasValue ? "重置时间未知" : Reset.Value.ToString("MM/dd HH:mm") + " 重置";
            }
        }
    }
    public Window First, Second;
    public string Error;
    public DateTime Updated;
    public bool Expired
    {
        get {
            return Past(First) || Past(Second) || Updated.AddMinutes(7) < DateTime.Now;
        }
    }
    static bool Past(Window w)
    {
        return w != null && w.Reset.HasValue && w.Reset.Value <= DateTime.Now;
    }
    static object Value(Dictionary<string, object> d, string k)
    {
        object obj;
        return d != null && d.TryGetValue(k, out obj) ? obj : null;
    }
    static Dictionary<string, object> Sub(Dictionary<string, object> d, string k)
    {
        return Value(d, k) as Dictionary<string, object>;
    }
    static Window ReadWindow(Dictionary<string, object> w)
    {
        if (Value(w, "usedPercent") == null || Value(w, "windowDurationMins") == null)
            return null;
        double used = Convert.ToDouble(w["usedPercent"], CultureInfo.InvariantCulture);
        int mins = Convert.ToInt32(w["windowDurationMins"]);
        if (mins <= 0)
            return null;
        var item = new Window { Minutes = mins,
                                Remaining = (int)Math.Max(0, Math.Min(100, 100 - Math.Round(used))) };
        if (Value(w, "resetsAt") != null)
        {
            item.Reset = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                             .AddSeconds(Convert.ToDouble(w["resetsAt"]))
                             .ToLocalTime();
        }
        return item;
    }
    static Limits Parse(Dictionary<string, object> result)
    {
        var map = Sub(result, "rateLimitsByLimitId");
        var bucket = Sub(map, "codex");
        if (bucket == null)
        {
            var legacy = Sub(result, "rateLimits");
            string id = Value(legacy, "limitId") as string;
            if (id == "codex" || (id == null && (map == null || map.Count == 0)))
                bucket = legacy;
        }
        var data = new Limits { First = ReadWindow(Sub(bucket, "primary")),
                                Second = ReadWindow(Sub(bucket, "secondary")), Updated = DateTime.Now };
        if (data.First == null && data.Second == null)
            data.Error = "无额度数据，请检查 Codex 登录状态";
        return data;
    }
    // Only look in installation directories. Never execute a binary from the working directory.
    static string Locate()
    {
        string root =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         "OpenAI", "Codex", "bin");
        string newest = null;
        DateTime stamp = DateTime.MinValue;
        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                string file = Path.Combine(dir, "codex.exe");
                if (File.Exists(file) && File.GetLastWriteTimeUtc(file) > stamp)
                {
                    newest = file;
                    stamp = File.GetLastWriteTimeUtc(file);
                }
            }
            if (newest != null)
                return newest;
            if (File.Exists(Path.Combine(root, "codex.exe")))
                return Path.Combine(root, "codex.exe");
        }
        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            var dir = entry.Trim().Trim('"');
            if (dir.Length < 3 || dir[1] != ':' || dir[2] != '\\')
                continue;
            var file = Path.Combine(dir, "codex.exe");
            if (File.Exists(file) && !String.Equals(Path.GetFullPath(dir).TrimEnd('\\'),
                                                    Environment.CurrentDirectory.TrimEnd('\\'),
                                                    StringComparison.OrdinalIgnoreCase))
                return file;
        }
        return null;
    }
    static Limits ReadProtocol(Process p)
    {
        var json = new JavaScriptSerializer();
        var writer = p.StandardInput;
        writer.AutoFlush = true;
        writer.WriteLine(json.Serialize(new {id=1,method="initialize",@params=new {clientInfo=new{name="pocket_deskpet",title="Pocket DeskPet",version="2.2.0"},capabilities=new Dictionary<string,string>()}}));
            string line;
            while ((line = p.StandardOutput.ReadLine()) != null)
            {
                if (!line.StartsWith("{"))
                    continue;
                var packet = json.DeserializeObject(line) as Dictionary<string, object>;
                if (Value(packet, "id") == null || Value(packet, "method") != null)
                    continue;
                string id = Value(packet, "id").ToString();
                if (Value(packet, "error") != null)
                    return new Limits { Error = "查询失败，请检查 Codex 登录和网络" };
                if (id == "1")
                {
                    writer.WriteLine(json.Serialize(new { method = "initialized" }));
                    writer.WriteLine(json.Serialize(
                        new { id = 2, method = "account/rateLimits/read", @params = (object)null }));
                }
                else if (id == "2")
                    return Parse(Sub(packet, "result"));
            }
            return new Limits { Error = "Codex 没有返回额度" };
    }
    public static Limits Query(){
            try
            {
                string path = Locate();
                if (path == null)
                    return new Limits { Error = "未找到 Codex，请安装并登录" };
                var cfg = new ProcessStartInfo(
                    path, "app-server --listen stdio://") { WorkingDirectory = Path.GetDirectoryName(path),
                                                            UseShellExecute = false,
                                                            CreateNoWindow = true,
                                                            RedirectStandardInput = true,
                                                            RedirectStandardOutput = true,
                                                            RedirectStandardError = true,
                                                            StandardOutputEncoding = Encoding.UTF8 };
                using (var p = Process.Start(cfg))
                {
                    try
                    {
                        p.ErrorDataReceived += delegate {};
                        p.BeginErrorReadLine();
                        var task = Task.Run(() => ReadProtocol(p));
                        if (!task.Wait(18000))
                            return new Limits { Error = "额度查询超时，请重试" };
                        return task.Result;
                    }
                    finally
                    {
                        try
                        {
                            p.StandardInput.Close();
                        }
                        catch
                        {
                        }
                        try
                        {
                            if (!p.WaitForExit(1600))
                                p.Kill();
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
                return new Limits { Error = "无法连接 Codex，请检查安装及登录" };
            }
    }
    public static void Verify(){
            var json = new JavaScriptSerializer();
            var a = Parse(json.DeserializeObject(
                @"{""rateLimitsByLimitId"":{""codex"":{""primary"":{""usedPercent"":20,""" +
                @"windowDurationMins"":300,""resetsAt"":2000000000},""secondary"":{""usedPercent"":100,""" +
                @"windowDurationMins"":10080}}}}") as Dictionary<string, object>);
            if (a.First.Remaining != 80 || a.Second.Remaining != 0 || !a.First.Reset.HasValue ||
                a.Second.Reset.HasValue)
                throw new Exception("limits");
            var b = Parse(json.DeserializeObject(
                @"{""rateLimits"":{""primary"":{""usedPercent"":0,""windowDurationMins"":300}}}")
                              as Dictionary<string, object>);
            if (b.First.Remaining != 100 || b.Second != null || Parse(null).Error == null)
                throw new Exception("fallback");
    }
    }

    partial class Desk
    {
        public Limits Quota = new Limits();
        public bool Fetching;
        double nextLimits;
        bool warned;
        ToolStripMenuItem monitor;
        public bool EnabledQuota
        {
            get {
                return monitor != null && monitor.Checked;
            }
        }
        void AddMonitor()
        {
            monitor = Item("监测 Codex 额度", delegate {
                monitor.Checked = !monitor.Checked;
                if (monitor.Checked)
                    RefreshLimits();
                else
                {
                    Quota = new Limits();
                    warned = false;
                    RefreshTools();
                }
            });
            monitor.Checked = true;
        }
        public async void RefreshLimits()
        {
            if (Fetching || !EnabledQuota || !IsHandleCreated)
                return;
            Fetching = true;
            if (hub != null && hub.Visible)
                hub.UpdateView();
            Limits value = await Task.Run(() => Limits.Query());
            if (IsDisposed || Disposing)
                return;
            Fetching = false;
            nextLimits = Now + 300;
            if (!EnabledQuota)
                return;
            if (value.Error == null)
            {
                Quota = value;
                bool low = (value.First != null && value.First.Remaining <= 10) ||
                           (value.Second != null && value.Second.Remaining <= 10);
                if (low && !warned && !value.Expired)
                {
                    notice = "Codex 额度不足";
                    noticeEnd = Now + 5;
                    tray.ShowBalloonTip(4000, "Codex 剩余额度 ≤ 10%", "双击桌宠查看剩余额度和重置时间。",
                                        ToolTipIcon.Info);
                }
                warned = low;
            }
            else
                Quota.Error = value.Error;
            RefreshTools();
        }
    }
