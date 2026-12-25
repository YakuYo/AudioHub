using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AudioHub
{
    public static class AppPaths
    {
        static string _base;

        public static string BaseDir
        {
            get
            {
                if (_base != null) return _base;
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string portable = Path.Combine(exeDir, "AudioHubData");
                try
                {
                    Directory.CreateDirectory(portable);
                    string probe = Path.Combine(portable, ".write-test");
                    File.WriteAllText(probe, "x");
                    File.Delete(probe);
                    _base = portable;
                    return _base;
                }
                catch { }
                _base = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioHub");
                Directory.CreateDirectory(_base);
                return _base;
            }
        }
        public static string ToolsDir { get { return Path.Combine(BaseDir, "tools"); } }
        public static string ScrcpyDir { get { return Path.Combine(ToolsDir, "scrcpy-win64-v4.1"); } }
        public static string AdbExe { get { return Path.Combine(ScrcpyDir, "adb.exe"); } }
        public static string ScrcpyExe { get { return Path.Combine(ScrcpyDir, "scrcpy.exe"); } }
        public static string ConfigFile { get { return Path.Combine(BaseDir, "config.json"); } }
        public static string TempDir { get { return Path.Combine(BaseDir, "tmp"); } }

        /// <summary>
        /// 把本进程及所有子进程（adb / scrcpy）的 TEMP 切到程序目录。
        /// 用户机器上 %TEMP%\adb.log 是 LDPlayer 留下的旧文件，当前账户写不进去，
        /// adb 服务启动时会直接 fatal（main.cpp:55 cannot open ... Permission denied）。
        /// </summary>
        public static void PrepareTemp()
        {
            string oldTemp = Environment.GetEnvironmentVariable("TEMP");
            string oldTmp = Environment.GetEnvironmentVariable("TMP");
            CleanStaleAdbLog(oldTemp);
            if (!string.Equals(oldTemp, oldTmp, StringComparison.OrdinalIgnoreCase))
                CleanStaleAdbLog(oldTmp);
            try
            {
                Directory.CreateDirectory(TempDir);
                Environment.SetEnvironmentVariable("TEMP", TempDir, EnvironmentVariableTarget.Process);
                Environment.SetEnvironmentVariable("TMP", TempDir, EnvironmentVariableTarget.Process);
            }
            catch { }
        }

        static void CleanStaleAdbLog(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            try
            {
                string log = Path.Combine(dir, "adb.log");
                if (!File.Exists(log)) return;
                try { File.Delete(log); }
                catch
                {
                    // 被占用/被安全软件锁住时删不掉也没关系，程序已经改用私有 TEMP
                    try { File.Move(log, log + ".stale"); } catch { }
                }
            }
            catch { }
        }

        public static void EnsureTools()
        {
            if (File.Exists(ScrcpyExe)) return;
            Directory.CreateDirectory(ToolsDir);
            string tmp = Path.Combine(Path.GetTempPath(), "audiohub-scrcpy.zip");
            using (Stream s = typeof(AppPaths).Assembly.GetManifestResourceStream("scrcpy.zip"))
            {
                if (s == null) throw new Exception("内置 scrcpy 资源缺失");
                using (FileStream fs = File.Create(tmp)) { s.CopyTo(fs); }
            }
            System.IO.Compression.ZipFile.ExtractToDirectory(tmp, ToolsDir);
            try { File.Delete(tmp); } catch { }
            try
            {
                foreach (string f in Directory.GetFiles(ToolsDir, "*", SearchOption.AllDirectories))
                {
                    try { File.Delete(f + ":Zone.Identifier"); } catch { }
                }
            }
            catch { }
        }
    }

    public static class Adb
    {
        public const int ServerPort = 5037;
        public static string LastError = "";
        public static string LastErrorFull = "";
        static readonly object _gate = new object();

        /// <summary>adb 服务是否已经在监听 5037。只探测端口，不发协议数据。</summary>
        public static bool IsServerUp(int waitMs)
        {
            try
            {
                using (System.Net.Sockets.TcpClient c = new System.Net.Sockets.TcpClient())
                {
                    IAsyncResult ar = c.BeginConnect(IPAddress.Loopback, ServerPort, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(waitMs)) return false;
                    c.EndConnect(ar);
                    return true;
                }
            }
            catch { return false; }
        }

        /// <summary>冷启动 adb 服务。本机实测需要 5 秒左右（USB 枚举 + 安全软件扫描），不要用 6 秒超时去赌。</summary>
        public static bool EnsureServer(int timeoutMs, out string detail)
        {
            detail = "";
            if (IsServerUp(350))
            {
                detail = "already running";
                return true;
            }
            Stopwatch sw = Stopwatch.StartNew();
            Run("start-server", timeoutMs);
            long ms = sw.ElapsedMilliseconds;
            if (LastError.StartsWith("launch failed", StringComparison.Ordinal))
            {
                detail = "cannot launch adb: " + LastError;
                return false;
            }
            if (LastErrorFull.IndexOf("adb.log", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // 典型：%TEMP%\adb.log 被 LDPlayer 等占用/权限不对，adb 服务直接 fatal
                detail = "cannot open adb.log (permission denied)";
                return false;
            }
            // start-server 返回后端口偶尔还要几十毫秒才真正可连
            if (IsServerUp(1500))
            {
                detail = "started in " + ms + "ms";
                return true;
            }
            detail = "start failed in " + ms + "ms" + (LastError.Length > 0 ? " (" + LastError + ")" : "");
            return false;
        }

        /// <summary>强制结束所有 adb.exe。只在服务已无响应时作为最后手段调用。</summary>
        public static void KillProcesses()
        {
            // 不用 taskkill：部分安全软件/受限环境会拒绝 taskkill，但同用户进程 Kill() 可以。
            try
            {
                foreach (Process p in Process.GetProcessesByName("adb"))
                {
                    try
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static string Run(string args, int timeoutMs)
        {
            // 扫描线程和“连接/切换无线”按钮可能同时调 adb，串行化避免互相抢 5037
            lock (_gate) return RunLocked(args, timeoutMs);
        }

        static string RunLocked(string args, int timeoutMs)
        {
            LastError = "";
            LastErrorFull = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(AppPaths.AdbExe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                // 不让 adb 去碰用户 %TEMP%\adb.log（可能被旧 adb / LDPlayer 锁住）
                try { Directory.CreateDirectory(AppPaths.TempDir); } catch { }
                if (Directory.Exists(AppPaths.TempDir))
                {
                    psi.EnvironmentVariables["TEMP"] = AppPaths.TempDir;
                    psi.EnvironmentVariables["TMP"] = AppPaths.TempDir;
                }
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    StringBuilder sb = new StringBuilder();
                    StringBuilder sbErr = new StringBuilder();
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) lock (sb) sb.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (!string.IsNullOrEmpty(e.Data))
                        {
                            lock (sb)
                            {
                                sbErr.AppendLine(e.Data);
                                LastError = e.Data;
                            }
                        }
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    bool exited = p.WaitForExit(timeoutMs);
                    if (!exited)
                    {
                        // 注意：只在服务已经就绪后才允许走到这里。若在服务启动阶段杀客户端，
                        // adb 服务端会因管道断开而崩溃（0xc0000409），下次调用就更起不来。
                        LastError = "timeout " + timeoutMs + "ms: adb " + args;
                        LastErrorFull = LastError;
                        try { p.Kill(); } catch { }
                        try { p.WaitForExit(1500); } catch { }
                    }
                    else
                    {
                        try { p.WaitForExit(800); } catch { }
                    }
                    lock (sb)
                    {
                        LastErrorFull = sbErr.ToString().Trim();
                        return sb.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                LastError = "launch failed: " + ex.Message;
                LastErrorFull = LastError;
                return "";
            }
        }
    }

    public class HistoryEntry
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string Model { get; set; }
        public string Emoji { get; set; }
        public string Address { get; set; }
        public string Transport { get; set; }
        public string LastSeen { get; set; }
        public int Count { get; set; }
    }

    public class DeviceConfig
    {        public string Key { get; set; }
        public string Model { get; set; }
        public string Name { get; set; }
        public string Emoji { get; set; }
        public bool Enabled { get; set; }
        public double Volume { get; set; }
        public bool Mirror { get; set; }
        public string Transport { get; set; }
        public string Address { get; set; }
        public bool Confirmed { get; set; }
        public string QualityPreset { get; set; }
        public string VideoResolution { get; set; }
        public int VideoFps { get; set; }
        public int VideoBitrateKbps { get; set; }
        public string VideoCodec { get; set; }
        public bool HighQualityMode { get; set; }
        public string AudioPreset { get; set; }
        public int AudioBitrateKbps { get; set; }
        public string AudioCodec { get; set; }
        public bool AudioHighQualityMode { get; set; }

        public DeviceConfig()
        {
            Volume = 1.0;
            Emoji = "📱";
            Transport = "auto";
            Address = "";
            Model = "";
        }
    }

    public class AppConfig
    {
        public List<DeviceConfig> Devices { get; set; }
        public List<string> AudioOutputs { get; set; }
        public string AudioOutput { get; set; }
        public string PcName { get; set; }
        public string QualityPreset { get; set; }
        public string VideoResolution { get; set; }
        public int VideoFps { get; set; }
        public int VideoBitrateKbps { get; set; }
        public string VideoCodec { get; set; }
        public bool HighQualityMode { get; set; }
        public string AudioPreset { get; set; }
        public int AudioBitrateKbps { get; set; }
        public string AudioCodec { get; set; }
        public bool StopMirrorOnWindowClose { get; set; }
        public string NetworkMode { get; set; }
        public string ThemeMode { get; set; }
        public string Accent { get; set; }
        public string NoticeVersion { get; set; }
        public List<HistoryEntry> History { get; set; }
        public double MiniBackgroundOpacity { get; set; }
        public double MiniOverallOpacity { get; set; }
        public string MiniThemeMode { get; set; }
        public string MiniAccent { get; set; }
        public string MiniDetailMode { get; set; }
        public bool MiniPinCollapse { get; set; }

        public AppConfig()
        {
            Devices = new List<DeviceConfig>();
            AudioOutputs = new List<string>();
            AudioOutputs.Add("Windows 默认输出");
            AudioOutput = "Windows 默认输出";
            PcName = "电脑";
            QualityPreset = "legacy";
            VideoResolution = "1280";
            VideoFps = 0;
            VideoBitrateKbps = 8000;
            VideoCodec = "h264";
            HighQualityMode = false;
            AudioPreset = "high";
            AudioBitrateKbps = 128;
            AudioCodec = "opus";
            StopMirrorOnWindowClose = true;
            NetworkMode = "auto";
            ThemeMode = "dark";
            Accent = "blue";
            NoticeVersion = "";
            History = new List<HistoryEntry>();
            MiniBackgroundOpacity = 0.82;
            MiniOverallOpacity = 1.0;
            MiniThemeMode = "sync";
            MiniAccent = "blue";
            MiniDetailMode = "detail";
            MiniPinCollapse = true;
        }
    }

    public static class ConfigStore
    {
        static readonly JavaScriptSerializer Ser = new JavaScriptSerializer();

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(AppPaths.ConfigFile)) return new AppConfig();
                string json = File.ReadAllText(AppPaths.ConfigFile, Encoding.UTF8);
                AppConfig c = Ser.Deserialize<AppConfig>(json);
                if (c == null) c = new AppConfig();
                if (c.Devices == null) c.Devices = new List<DeviceConfig>();
                if (c.History == null) c.History = new List<HistoryEntry>();
                if (c.MiniBackgroundOpacity <= 0 || c.MiniBackgroundOpacity > 1) c.MiniBackgroundOpacity = 0.82;
                if (c.MiniOverallOpacity <= 0 || c.MiniOverallOpacity > 1) c.MiniOverallOpacity = 1.0;
                if (string.IsNullOrEmpty(c.MiniThemeMode)) c.MiniThemeMode = "sync";
                if (string.IsNullOrEmpty(c.MiniAccent)) c.MiniAccent = "blue";
                if (string.IsNullOrEmpty(c.MiniDetailMode)) c.MiniDetailMode = "detail";
                if (string.IsNullOrEmpty(c.NetworkMode)) c.NetworkMode = "auto";
                foreach (DeviceConfig d in c.Devices)
                {
                    if (string.IsNullOrEmpty(d.Model)) d.Model = d.Key;
                    if (string.IsNullOrEmpty(d.Transport)) d.Transport = "auto";
                    if (d.Address == null) d.Address = "";
                }
                if (c.AudioOutputs == null) c.AudioOutputs = new List<string>();
                if (c.AudioOutputs.Count == 0) c.AudioOutputs.Add("Windows 默认输出");
                if (string.IsNullOrEmpty(c.AudioOutput) ||
                    c.AudioOutputs.IndexOf(c.AudioOutput) < 0)
                    c.AudioOutput = c.AudioOutputs[0];
                if (string.IsNullOrEmpty(c.PcName)) c.PcName = "电脑";
                if (string.IsNullOrEmpty(c.QualityPreset)) c.QualityPreset = "legacy";
                if (string.IsNullOrEmpty(c.VideoResolution)) c.VideoResolution = "1280";
                // 旧版固定参数（1280 长边 + scrcpy 默认 8M + Opus 128K）作为新默认。
                // 只迁移仍是旧默认 auto/auto/0 的配置，用户已经改过的保留。
                if (c.QualityPreset == "auto" && c.VideoResolution == "auto"
                    && c.VideoFps == 0 && c.VideoBitrateKbps == 0)
                {
                    c.QualityPreset = "legacy";
                    c.VideoResolution = "1280";
                    c.VideoBitrateKbps = 8000;
                }
                if (c.VideoFps < 0) c.VideoFps = 0;
                if (c.VideoBitrateKbps < 0) c.VideoBitrateKbps = 0;
                if (c.VideoCodec != "h265") c.VideoCodec = "h264";
                if (string.IsNullOrEmpty(c.AudioPreset)) c.AudioPreset = "high";
                if (c.AudioCodec != "flac" && c.AudioCodec != "aac") c.AudioCodec = "opus";
                if (c.AudioBitrateKbps <= 0) c.AudioBitrateKbps = 128;
                return c;
            }
            catch { return new AppConfig(); }
        }

        public static void Save(AppConfig c)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.BaseDir);
                File.WriteAllText(AppPaths.ConfigFile, Ser.Serialize(c), Encoding.UTF8);
            }
            catch { }
        }
    }

    public class DeviceRuntime
    {
        public string Key;
        public string DisplayName;
        public string ModelName;
        public string Transport;
        public string UsbSerial;
        public string TcpSerial;
        public string Serial
        {
            get { return !string.IsNullOrEmpty(TcpSerial) ? TcpSerial : UsbSerial; }
        }
        public string Model;
        public string Market;
        public string Emoji;
        public string Ip;
        public string State;
        public bool IsHotspotHost;
        public Process Proc;
        public string Error;
        public double SpeedBps;
        public bool Booted;
    }

    public static class DeviceScanner
    {
        static readonly Dictionary<string, string> HwSerialCache = new Dictionary<string, string>();

        static string HardwareSerial(string adbSerial)
        {
            lock (HwSerialCache)
            {
                string cached;
                if (HwSerialCache.TryGetValue(adbSerial, out cached)) return cached;
            }
            string hw = "";
            try
            {
                hw = Adb.Run("-s " + adbSerial + " shell getprop ro.serialno", 3500).Trim();
                if (hw.Length == 0 || hw == "unknown")
                    hw = Adb.Run("-s " + adbSerial + " shell getprop ro.boot.serialno", 3500).Trim();
                if (hw == "unknown") hw = "";
            }
            catch { hw = ""; }
            lock (HwSerialCache) HwSerialCache[adbSerial] = hw;
            return hw;
        }
        static readonly Dictionary<string, string[]> Meta = new Dictionary<string, string[]>();
        static bool _serverReady;
        static DateTime _lastMdns = DateTime.MinValue;
        public static string LastNote = "";

        public static void Boot(string s)
        {
            try
            {
                string f = Path.Combine(AppPaths.BaseDir, "boot.log");
                FileInfo fi = new FileInfo(f);
                if (fi.Exists && fi.Length > 256 * 1024)
                {
                    try { File.Delete(f + ".old"); } catch { }
                    try { File.Move(f, f + ".old"); } catch { }
                }
                File.AppendAllText(f, DateTime.Now.ToString("HH:mm:ss.fff ") + s + Environment.NewLine);
            }
            catch { }
        }

        /// <summary>
        /// 只启动一次 adb 服务。启动失败才清理 adb.exe 再试；绝不主动 kill 健康服务。
        /// </summary>
        static bool WarmServer(bool forceKill)
        {
            if (forceKill)
            {
                Boot("adb cleanup start");
                Adb.KillProcesses();
                System.Threading.Thread.Sleep(700);
            }
            string detail;
            Stopwatch sw = Stopwatch.StartNew();
            if (Adb.EnsureServer(30000, out detail))
            {
                Boot("server ok " + sw.ElapsedMilliseconds + "ms (" + detail + ")");
                return true;
            }
            Boot("server FAIL " + sw.ElapsedMilliseconds + "ms (" + detail + ")");
            if (detail.IndexOf("adb.log", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // 重试也没用，直接给出可操作提示，别让界面再干等
                LastNote = "ADB 无法写 adb.log（" + detail + "）。请关闭 LDPlayer 等占用 adb 的程序，或删除 %TEMP%\\adb.log 后重启 AudioHub。";
                return false;
            }
            if (forceKill)
            {
                LastNote = "ADB 服务无响应，已尝试重启但仍失败。请双击 ADB-TEST.bat 查看原始输出。";
                return false;
            }
            // 端口可能被半死的旧服务占着，start-server 也会失败：清掉再试一次
            Boot("adb cleanup retry");
            Adb.KillProcesses();
            System.Threading.Thread.Sleep(700);
            sw = Stopwatch.StartNew();
            if (Adb.EnsureServer(30000, out detail))
            {
                Boot("server ok after cleanup " + sw.ElapsedMilliseconds + "ms (" + detail + ")");
                return true;
            }
            Boot("server FAIL after cleanup " + sw.ElapsedMilliseconds + "ms (" + detail + ")");
            LastNote = "ADB 服务启动失败：" + detail + " 请双击 ADB-TEST.bat 查看原始输出。";
            return false;
        }

        public static List<DeviceRuntime> Scan()
        {
            Boot("scan-enter");
            LastNote = "";
            if (!Adb.IsServerUp(350))
            {
                // 服务没在监听：主动用长超时启动，别让 devices 自己去冷启动再撞短超时
                _serverReady = WarmServer(_serverReady);
                if (!_serverReady) return new List<DeviceRuntime>();
            }
            _serverReady = true;

            string devs = "";
            string devErr = "";
            bool listed = false;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Stopwatch sw = Stopwatch.StartNew();
                devs = Adb.Run("devices -l", 10000);
                devErr = Adb.LastError;
                listed = devs.IndexOf("List of devices", StringComparison.Ordinal) >= 0;
                Boot("devices try " + attempt + " len=" + devs.Length + " " + sw.ElapsedMilliseconds + "ms"
                    + (devErr.Length > 0 ? " err=" + devErr : ""));
                if (listed) break;
                if (attempt == 0)
                {
                    _serverReady = false;
                    if (!WarmServer(true))
                    {
                        LastNote = "ADB 无响应：" + (devErr.Length > 0 ? devErr : "adb devices 超时") + "。请双击 ADB-TEST.bat 查看原始输出。";
                        return new List<DeviceRuntime>();
                    }
                    _serverReady = true;
                }
            }
            if (!listed)
            {
                LastNote = "ADB 无响应：" + (devErr.Length > 0 ? devErr : "adb devices 未返回列表") + "。请双击 ADB-TEST.bat 查看原始输出。";
                return new List<DeviceRuntime>();
            }

            string mdns = "";
            // 即使已经有一台设备，也继续做 mDNS 发现：Android 无线调试的
            // 已配对设备只有被 adb connect 后才会出现在 devices 里。
            if ((DateTime.UtcNow - _lastMdns).TotalSeconds >= 20)
            {
                _lastMdns = DateTime.UtcNow;
                Stopwatch sw = Stopwatch.StartNew();
                mdns = Adb.Run("mdns services", 6000);
                Boot("mdns len=" + mdns.Length + " " + sw.ElapsedMilliseconds + "ms"
                    + (Adb.LastError.Length > 0 ? " err=" + Adb.LastError : ""));
                HashSet<string> seen = new HashSet<string>();
                bool connected = false;
                foreach (Match m in Regex.Matches(mdns, @"_adb(?:-tls-connect)?\._tcp\s+(\d{1,3}(?:\.\d{1,3}){3}:\d+)"))
                {
                    string addr = m.Groups[1].Value;
                    if (!seen.Add(addr)) continue;
                    string cr = Adb.Run("connect " + addr, 8000);
                    Boot("connect " + addr + " -> " + cr.Trim());
                    if (cr.IndexOf("connected", StringComparison.OrdinalIgnoreCase) >= 0) connected = true;
                }
                if (connected)
                {
                    devs = Adb.Run("devices -l", 8000);
                    Boot("devices after connect len=" + devs.Length
                        + (Adb.LastError.Length > 0 ? " err=" + Adb.LastError : ""));
                }
            }
            Dictionary<string, DeviceRuntime> byKey = new Dictionary<string, DeviceRuntime>();
            if (Environment.GetEnvironmentVariable("AUDIOHUB_DEBUG") == "1")
            {
                try
                {
                    string lg = Path.Combine(AppPaths.BaseDir, "scan.log");
                    File.AppendAllText(lg, DateTime.Now.ToString("HH:mm:ss") + " adb=" + AppPaths.AdbExe + Environment.NewLine + "devices=[" + devs + "]" + Environment.NewLine + "mdns=[" + mdns + "]" + Environment.NewLine);
                }
                catch { }
            }
            foreach (string raw in devs.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("List of devices")) continue;
                string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                string serial = parts[0];
                string state = parts[1];
                if (state != "device" && state != "unauthorized" && state != "offline" && state != "recovery") continue;

                string model = null;
                for (int i = 2; i < parts.Length; i++)
                    if (parts[i].StartsWith("model:")) model = parts[i].Substring(6);
                string hw = state == "device" ? HardwareSerial(serial) : "";
                string key = !string.IsNullOrEmpty(hw) ? hw
                    : (model != null ? model + "@" + serial : serial);

                DeviceRuntime d;
                if (!byKey.TryGetValue(key, out d))
                {
                    d = new DeviceRuntime();
                    d.Key = key;
                    d.Model = model != null && model.Length > 0 ? model : serial;
                    d.State = state;
                    byKey[key] = d;
                }
                if (d.Model == null || d.Model.Length == 0)
                    d.Model = model != null && model.Length > 0 ? model : serial;
                if (serial.IndexOf(':') >= 0) d.TcpSerial = serial;
                else d.UsbSerial = serial;
                if (state == "device") d.State = "device";
                else if (d.State != "device") d.State = state;
            }

            List<DeviceRuntime> result = new List<DeviceRuntime>();
            foreach (DeviceRuntime d in byKey.Values)
            {
                if (d.State != "device")
                {
                    d.Market = d.Model;
                    d.Emoji = "📱";
                    result.Add(d);
                    continue;
                }
                string[] meta;
                if (!Meta.TryGetValue(d.Model, out meta))
                {
                    string use = d.Serial;
                    string m1 = Adb.Run("-s " + use + " shell getprop ro.product.marketname", 6000).Trim();
                    string m2 = Adb.Run("-s " + use + " shell getprop ro.config.marketing_name", 6000).Trim();
                    string m3 = Adb.Run("-s " + use + " shell getprop ro.product.vendor.marketname", 6000).Trim();
                    string m4 = Adb.Run("-s " + use + " shell settings get global device_name", 6000).Trim();
                    string name = m1.Length > 0 ? m1 : (m2.Length > 0 ? m2 : (m3.Length > 0 ? m3 : (m4.Length > 0 ? m4 : d.Model)));
                    meta = new string[] { name, GuessEmoji(name + " " + d.Model) };
                    Meta[d.Model] = meta;
                }
                d.Market = meta[0];
                d.Emoji = meta[1];
                d.Ip = PickIp(Adb.Run("-s " + d.Serial + " shell ip -f inet addr show", 6000));
                string boot = Adb.Run("-s " + d.Serial + " shell getprop sys.boot_completed", 6000).Trim();
                d.Booted = boot == "1";
                result.Add(d);
            }
            return result;
        }

        static string PickIp(string output)
        {
            string fallback = "";
            foreach (Match m in Regex.Matches(output, @"inet\s+(\d{1,3}(?:\.\d{1,3}){3})/"))
            {
                string ip = m.Groups[1].Value;
                if (ip.StartsWith("127.")) continue;
                if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172.")) return ip;
                if (fallback == "") fallback = ip;
            }
            return fallback;
        }

        static string GuessEmoji(string s)
        {
            string t = s.ToLower();
            if (t.Contains("pad") || t.Contains("tab") || t.Contains("平板")) return "📟";
            return "📱";
        }
    }

    public class NetIface
    {
        public string Name = "";
        public string Description = "";
        public string LocalIp = "";
        public string Gateway = "";
        public string Ssid = "";
        public string Band = "";
        public string Signal = "";
        public int PrefixLength = 24;
        public uint Index;
        public bool Wireless;

        public bool HasGateway { get { return !string.IsNullOrEmpty(Gateway); } }

        /// <summary>Windows 把 RNDIS/USB 网络共享识别成“以太网”，这不是网线。</summary>
        public bool UsbSharing
        {
            get
            {
                string d = (Description ?? "").ToLowerInvariant();
                return d.Contains("remote ndis") || d.Contains("rndis") ||
                    d.Contains("internet sharing") ||
                    (d.Contains("usb") && (d.Contains("ndis") || d.Contains("ethernet")));
            }
        }
    }

    public class NetInfo
    {
        // 兼容旧代码的“主网络”字段
        public string LocalIp = "";
        public string Gateway = "";
        public string Ssid = "";
        public string Band = "";
        public string Signal = "";
        public NetIface Primary;
        public List<NetIface> Interfaces = new List<NetIface>();

        public bool Multiple { get { return Interfaces.Count > 1; } }

        public NetIface SameLanFor(string ip)
        {
            IPAddress addr;
            if (string.IsNullOrEmpty(ip) || !IPAddress.TryParse(ip, out addr) ||
                addr.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return null;
            foreach (NetIface f in Interfaces)
            {
                IPAddress local;
                if (!IPAddress.TryParse(f.LocalIp, out local)) continue;
                if (Net.SameSubnet(local, addr, f.PrefixLength)) return f;
            }
            return null;
        }

        public int SameLanCount(string ip)
        {
            IPAddress addr;
            if (string.IsNullOrEmpty(ip) || !IPAddress.TryParse(ip, out addr) ||
                addr.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return 0;
            int count = 0;
            foreach (NetIface f in Interfaces)
            {
                IPAddress local;
                if (!IPAddress.TryParse(f.LocalIp, out local)) continue;
                if (Net.SameSubnet(local, addr, f.PrefixLength)) count++;
            }
            return count;
        }

        public NetIface BestFor(string ip)
        {
            if (Interfaces.Count == 0) return null;
            NetIface same = SameLanFor(ip);
            if (same != null) return same;
            IPAddress addr;
            if (!string.IsNullOrEmpty(ip) && IPAddress.TryParse(ip, out addr) &&
                addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                uint idx;
                if (Net.GetBestInterface(Net.IpToUInt(addr), out idx) == 0)
                    foreach (NetIface f in Interfaces)
                        if (f.Index == idx) return f;
            }
            return Primary != null ? Primary : Interfaces[0];
        }
    }

    public static class Net
    {
        [DllImport("iphlpapi.dll")]
        static extern int GetBestInterfaceNative(uint dwDestAddr, out uint pdwBestIfIndex);

        public static uint IpToUInt(IPAddress a)
        {
            byte[] b = a.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        public static bool SameSubnet(IPAddress a, IPAddress b, int prefix)
        {
            if (prefix <= 0 || prefix > 32) return false;
            uint mask = prefix == 32 ? 0xffffffffu : (0xffffffffu << (32 - prefix));
            return (IpToUInt(a) & mask) == (IpToUInt(b) & mask);
        }

        public static int GetBestInterface(uint dest, out uint index)
        {
            try { return GetBestInterfaceNative(dest, out index); }
            catch { index = 0; return -1; }
        }

        public static NetInfo Get()
        {
            NetInfo n = new NetInfo();
            try
            {
                List<NetIface> list = new List<NetIface>();
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Ethernet) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    string ip = "";
                    int prefix = 24;
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                            IPAddress.IsLoopback(ua.Address)) continue;
                        ip = ua.Address.ToString();
                        try { prefix = MaskToPrefix(ua.IPv4Mask); } catch { }
                        break;
                    }
                    if (ip == "") continue;

                    NetIface f = new NetIface();
                    f.Name = ni.Name;
                    f.Description = ni.Description;
                    f.LocalIp = ip;
                    f.PrefixLength = prefix;
                    f.Wireless = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                    try { f.Index = (uint)props.GetIPv4Properties().Index; } catch { }
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                    {
                        if (gw.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        {
                            f.Gateway = gw.Address.ToString();
                            break;
                        }
                    }
                    list.Add(f);
                }

                ParseWlan(RunNetsh("wlan show interfaces"), list);
                n.Interfaces = list;

                // 主网络优先选已连 Wi-Fi 的网卡，其次选默认路由网卡
                NetIface primary = null;
                foreach (NetIface f in list)
                    if (f.Wireless && f.Ssid.Length > 0) { primary = f; break; }
                if (primary == null)
                {
                    uint idx;
                    if (GetBestInterface(0x08080808u, out idx) == 0)
                        foreach (NetIface f in list)
                            if (f.Index == idx) { primary = f; break; }
                }
                if (primary == null)
                    foreach (NetIface f in list)
                        if (f.HasGateway) { primary = f; break; }
                if (primary == null && list.Count > 0) primary = list[0];

                n.Primary = primary;
                if (primary != null)
                {
                    n.LocalIp = primary.LocalIp;
                    n.Gateway = primary.Gateway;
                    n.Ssid = primary.Ssid;
                    n.Band = primary.Band;
                    n.Signal = primary.Signal;
                }
            }
            catch { }
            return n;
        }

        static int MaskToPrefix(IPAddress mask)
        {
            if (mask == null) return 24;
            byte[] b = mask.GetAddressBytes();
            int bits = 0;
            foreach (byte x in b)
                for (int i = 7; i >= 0; i--)
                    if ((x & (1 << i)) != 0) bits++;
            return bits;
        }

        static void ParseWlan(string output, List<NetIface> list)
        {
            Dictionary<string, NetIface> blocks = new Dictionary<string, NetIface>(StringComparer.OrdinalIgnoreCase);
            NetIface cur = null;
            foreach (string raw in output.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) { cur = null; continue; }
                int idx = line.IndexOf(':');
                if (idx <= 0) continue;
                string key = line.Substring(0, idx).Trim();
                string val = line.Substring(idx + 1).Trim();
                if (key.Equals("Name", StringComparison.OrdinalIgnoreCase) || key == "名称")
                {
                    cur = new NetIface();
                    cur.Name = val;
                    blocks[val] = cur;
                }
                else if (cur != null)
                {
                    if (key.Equals("SSID", StringComparison.OrdinalIgnoreCase)) cur.Ssid = DecodeSsid(val);
                    else if (key.Equals("Band", StringComparison.OrdinalIgnoreCase) || key == "频段") cur.Band = val;
                    else if (key.Equals("Signal", StringComparison.OrdinalIgnoreCase) || key == "信号") cur.Signal = val;
                }
            }
            foreach (NetIface f in list)
            {
                NetIface w;
                if (!blocks.TryGetValue(f.Name, out w)) continue;
                f.Ssid = w.Ssid;
                f.Band = w.Band;
                f.Signal = w.Signal;
            }
        }

        static string DecodeSsid(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.Length >= 8 && s.Length % 2 == 0 && Regex.IsMatch(s, "^[0-9A-Fa-f]+$"))
            {
                try
                {
                    byte[] bs = new byte[s.Length / 2];
                    for (int i = 0; i < bs.Length; i++)
                        bs[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
                    return Encoding.UTF8.GetString(bs);
                }
                catch { }
            }
            return s;
        }

        static string RunNetsh(string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netsh", args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.StandardOutputEncoding = Encoding.Default;
                using (Process p = Process.Start(psi))
                {
                    MemoryStream ms = new MemoryStream();
                    Stream st = p.StandardOutput.BaseStream;
                    byte[] buf = new byte[4096];
                    int n;
                    while ((n = st.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    p.WaitForExit(4000);
                    byte[] bytes = ms.ToArray();
                    string utf8 = Encoding.UTF8.GetString(bytes);
                    if (utf8.IndexOf('\uFFFD') >= 0) return Encoding.Default.GetString(bytes);
                    return utf8;
                }
            }
            catch { return ""; }
        }
    }

    public class QualityOptions
    {
        public int MaxSize;
        public int Fps;
        public int VideoBitrateKbps;
        public string VideoCodec = "h264";
        public bool HighQualityMode;
        public int AudioBitrateKbps = 96;
        public string AudioCodec = "opus";
        public bool AudioHighQualityMode;

        public string BuildArgs(string serial, bool mirror)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("-s ").Append(serial).Append(" --no-control");
            if (mirror)
            {
                if (MaxSize > 0) sb.Append(" --max-size=").Append(MaxSize);
                if (Fps > 0) sb.Append(" --max-fps=").Append(Fps);
                if (VideoBitrateKbps > 0)
                    sb.Append(" --video-bit-rate=").Append(VideoBitrateKbps).Append("K");
                if (VideoCodec == "h265") sb.Append(" --video-codec=h265");
                sb.Append(" --video-buffer=").Append(HighQualityMode ? 150 : 0);
            }
            else
            {
                sb.Append(" --no-video");
            }

            if (string.IsNullOrEmpty(AudioCodec)) AudioCodec = "opus";
            sb.Append(" --audio-codec=").Append(AudioCodec);
            if (AudioCodec != "flac" && AudioCodec != "raw" && AudioBitrateKbps > 0)
                sb.Append(" --audio-bit-rate=").Append(AudioBitrateKbps).Append("K");
            sb.Append(" --audio-buffer=").Append(AudioHighQualityMode ? 150 : 50);
            return sb.ToString();
        }
    }

    public static class Streams
    {
        public static void CleanupStale()
        {
            foreach (Process p in Process.GetProcessesByName("scrcpy"))
            {
                try
                {
                    string path = p.MainModule.FileName;
                    if (!string.Equals(path, AppPaths.ScrcpyExe, StringComparison.OrdinalIgnoreCase)) continue;
                    p.Kill();
                    p.WaitForExit(2000);
                }
                catch { }
            }
        }

        public static Process Start(string serial, bool mirror, QualityOptions q)
        {
            string args = q.BuildArgs(serial, mirror);
            DeviceScanner.Boot("scrcpy " + (mirror ? "mirror" : "audio") + " " + args);
            ProcessStartInfo psi = new ProcessStartInfo(AppPaths.ScrcpyExe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try { Directory.CreateDirectory(AppPaths.TempDir); } catch { }
            if (Directory.Exists(AppPaths.TempDir))
            {
                psi.EnvironmentVariables["TEMP"] = AppPaths.TempDir;
                psi.EnvironmentVariables["TMP"] = AppPaths.TempDir;
            }
            Process p = new Process();
            p.StartInfo = psi;
            p.OutputDataReceived += delegate { };
            p.ErrorDataReceived += delegate { };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return p;
        }
    }
}
