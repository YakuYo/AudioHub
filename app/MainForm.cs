using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AudioHub
{
    public class MainForm : Form
    {
        AppConfig _cfg;
        List<DeviceRuntime> _devices = new List<DeviceRuntime>();
        NetInfo _net = new NetInfo();
        FlowLayoutPanel _list;
        DarkScrollBar _vscroll;
        bool _layoutScrollBusy;
        DiagramPanel _diagram;
        Label _lblNet;
        Label _lblSteps;
        Label _lblStatus;
        Timer _timer;
        bool _refreshing;
        Dictionary<string, DeviceCard> _cards = new Dictionary<string, DeviceCard>();
        Dictionary<string, Process> _procs = new Dictionary<string, Process>();
        HashSet<string> _prompted = new HashSet<string>();
        Button _btnRefresh;
        static Image _logo;
        public const string AppVersion = "beta 1.8.0";
        Panel _side, _pageDevice, _pageAbout, _pageSettings;
        int _page = 0;
        MiniForm _mini;
        Button _btnAdd, _btnMini, _btnAllOn, _btnAllOff;
        Button _btnGuide;
        Button _btnTheme;
        LoadingSpinner _statusSpinner;
        LoadingCard _loadingCard;
        int _busyCount;
        bool _savedConnected;
        Timer _speedTimer;
        Dictionary<string, SpeedSample> _speedSamples = new Dictionary<string, SpeedSample>();

        class SpeedSample
        {
            public ulong Bytes;
            public DateTime At;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS counters);

        public MainForm(bool headlessUi = false)
        {
            _headlessUi = headlessUi;
            AppPaths.EnsureTools();
            Streams.CleanupStale();
            _logo = LoadLogo();
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            _cfg = ConfigStore.Load();
            // 启动时不自动打开任何通道：投音不能默认打开
            bool wasEnabled = false;
            foreach (DeviceConfig c in _cfg.Devices)
            {
                if (c.Enabled) { c.Enabled = false; wasEnabled = true; }
            }
            if (wasEnabled) ConfigStore.Save(_cfg);
            if (string.IsNullOrEmpty(_cfg.ThemeMode)) _cfg.ThemeMode = "dark";
            if (string.IsNullOrEmpty(_cfg.Accent)) _cfg.Accent = "blue";
            ApplyThemeAndRepaint(false);

            Text = "AudioHub · 音频中心";
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(1050, Math.Max(860, wa.Width - 40)), Math.Min(600, Math.Max(540, wa.Height - 40)));
            Location = new Point(wa.X + Math.Max(0, (wa.Width - Math.Min(1050, wa.Width - 40)) / 2), wa.Y + 8);
            MinimumSize = new Size(840, 540);
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            BuildUi();

            _timer = new Timer();
            _timer.Interval = 5000;
            _timer.Tick += delegate
            {
                if (_cfg.ThemeMode == "system" && IsSystemDark() != Ui.Dark) ApplyThemeAndRepaint(true);
                RefreshAsync();
            };
            _timer.Start();

            _speedTimer = new Timer();
            _speedTimer.Interval = 2000;
            _speedTimer.Tick += delegate { UpdateSpeeds(); };
            _speedTimer.Start();

            Shown += delegate
            {
                if (_headlessUi) return;
                ApplyDebugHooks();
                Ui.ApplyScrollTheme(_list);
                RefreshNow();
            };
            FormClosing += delegate { Shutdown(); };
        }

        bool _headlessUi;
        IWin32Window _uiOwner;
        readonly JavaScriptSerializer _uiJson = new JavaScriptSerializer();

        /// <summary>WebView2 外壳作为旧对话框的 owner，避免对话框藏在网页后面。</summary>
        public void SetUiOwner(IWin32Window owner) { _uiOwner = owner; }
        IWin32Window DialogOwner { get { return _uiOwner != null ? _uiOwner : this; } }

        public AppConfig Config { get { return _cfg; } }
        public void SaveConfig() { ConfigStore.Save(_cfg); }

        /// <summary>WebView2 实验界面的隐藏后端：创建句柄、启动扫描，但不显示旧 WinForms 界面。</summary>
        public void StartHeadlessBackend()
        {
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            Opacity = 0;
            Show();
            Hide();
            RefreshNow();
            if (string.Equals(_cfg.NetworkMode, "lan", StringComparison.OrdinalIgnoreCase))
                ScanLanNow();
        }

        public string BuildUiStateJson()
        {
            try
            {
                Dictionary<string, object> s = new Dictionary<string, object>();
                s["version"] = AppVersion;
                s["theme"] = _cfg.ThemeMode;
                s["dark"] = Ui.Dark;
                s["accent"] = _cfg.Accent;
                s["status"] = _lblStatus != null ? _lblStatus.Text : "";
                s["statusWarn"] = _lblStatus != null && _lblStatus.ForeColor.ToArgb() == Ui.Warn.ToArgb();
                s["steps"] = _lblSteps != null ? _lblSteps.Text : "";
                s["pcName"] = string.IsNullOrEmpty(_cfg.PcName) ? "电脑" : _cfg.PcName;
                s["appVersion"] = AppVersion;

                List<object> nets = new List<object>();
                if (_net != null)
                {
                    foreach (NetIface n in _net.Interfaces)
                    {
                        Dictionary<string, object> o = new Dictionary<string, object>();
                        o["name"] = n.Name;
                        o["description"] = n.Description;
                        o["ip"] = n.LocalIp;
                        o["gateway"] = n.Gateway;
                        o["ssid"] = n.Ssid;
                        o["band"] = n.Band;
                        o["signal"] = n.Signal;
                        o["wireless"] = n.Wireless;
                        o["usbSharing"] = n.UsbSharing;
                        nets.Add(o);
                    }
                }
                s["networks"] = nets;

                bool sameSubnet = false;
                if (_net != null)
                {
                    for (int i = 0; i < _net.Interfaces.Count && !sameSubnet; i++)
                    {
                        for (int j = i + 1; j < _net.Interfaces.Count; j++)
                        {
                            NetIface a = _net.Interfaces[i];
                            NetIface b = _net.Interfaces[j];
                            try
                            {
                                System.Net.IPAddress ia = System.Net.IPAddress.Parse(a.LocalIp);
                                System.Net.IPAddress ib = System.Net.IPAddress.Parse(b.LocalIp);
                                if (Net.SameSubnet(ia, ib, a.PrefixLength) &&
                                    Net.SameSubnet(ia, ib, b.PrefixLength))
                                {
                                    sameSubnet = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                }
                s["netWarning"] = sameSubnet
                    ? "电脑有两块网卡在同一网段，ADB/网络可能走错出口；可临时禁用一块，或把移动 WiFi 的 LAN 改到不同网段。"
                    : "";

                int running = 0;
                List<object> devs = new List<object>();
                foreach (DeviceRuntime d in _devices)
                {
                    DeviceConfig c = FindCfg(d);
                    if (c == null) continue;
                    DeviceCard card;
                    _cards.TryGetValue(c.Key, out card);
                    bool run = IsRunning(c.Key);
                    if (run) running++;
                    Dictionary<string, object> o = new Dictionary<string, object>();
                    o["key"] = c.Key;
                    o["name"] = c.Name;
                    o["model"] = string.IsNullOrEmpty(c.Model) ? c.Key : c.Model;
                    o["kind"] = c.Emoji == "📟" ? "tablet" : "phone";
                    o["emoji"] = c.Emoji;
                    o["online"] = true;
                    o["enabled"] = c.Enabled;
                    o["mirror"] = c.Mirror;
                    o["running"] = run;
                    o["busy"] = card != null && card.Busy;
                    o["busyText"] = card != null ? card.BusyText : "";
                    o["volume"] = (int)Math.Round(Math.Max(0, Math.Min(1, c.Volume)) * 100);
                    o["ip"] = d.Ip;
                    o["serial"] = d.Serial;
                    o["address"] = c.Address;
                    o["transport"] = c.Transport;
                    bool usbNow = !string.IsNullOrEmpty(d.UsbSerial) &&
                        (c.Transport == "usb" || c.Transport == "auto");
                    o["connection"] = usbNow ? "USB" : "Wi-Fi";
                    o["hotspot"] = d.IsHotspotHost;
                    o["net"] = BuildNetLine(d, c);
                    o["speed"] = d.SpeedBps;
                    o["warn"] = !usbNow && (_net.SameLanFor(d.Ip) == null ||
                        (_net.SameLanCount(d.Ip) > 1));
                    devs.Add(o);
                }
                s["devices"] = devs;
                s["running"] = running;

                List<object> history = new List<object>();
                List<HistoryEntry> hs = new List<HistoryEntry>(_cfg.History);
                hs.Sort(delegate(HistoryEntry a, HistoryEntry b)
                {
                    return string.Compare(b.LastSeen, a.LastSeen, StringComparison.Ordinal);
                });
                foreach (HistoryEntry h in hs)
                {
                    Dictionary<string, object> o = new Dictionary<string, object>();
                    o["key"] = h.Key;
                    o["name"] = h.Name;
                    o["model"] = h.Model;
                    o["emoji"] = h.Emoji;
                    o["address"] = h.Address;
                    o["transport"] = h.Transport;
                    o["lastSeen"] = h.LastSeen;
                    o["count"] = h.Count;
                    bool online = false;
                    foreach (DeviceRuntime d in _devices)
                        if (d.Key == h.Key) { online = true; break; }
                    o["online"] = online;
                    history.Add(o);
                }
                s["history"] = history;

                Dictionary<string, object> set = new Dictionary<string, object>();
                set["stopMirrorOnWindowClose"] = _cfg.StopMirrorOnWindowClose;
                set["audioOutput"] = _cfg.AudioOutput;
                set["audioOutputs"] = _cfg.AudioOutputs;
                set["networkMode"] = string.IsNullOrEmpty(_cfg.NetworkMode) ? "auto" : _cfg.NetworkMode;
                s["settings"] = set;
                s["online"] = _devices.Count;
                return _uiJson.Serialize(s);
            }
            catch { return "{}"; }
        }

        public void HandleUiCommand(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            Dictionary<string, object> m;
            try { m = _uiJson.Deserialize<Dictionary<string, object>>(json); }
            catch { return; }
            if (m == null || !m.ContainsKey("cmd")) return;
            string cmd = Convert.ToString(m["cmd"]);
            string key = m.ContainsKey("key") ? Convert.ToString(m["key"]) : "";
            DeviceConfig cfg = FindCfgByKey(key);
            DeviceCard card = FindCardByKey(key);

            switch (cmd)
            {
                case "refresh":
                    RefreshNow();
                    break;
                case "scanlan":
                    ScanLanNow();
                    break;
                case "networkMode":
                    string nm = Convert.ToString(m["mode"]);
                    if (nm != "auto" && nm != "hotspot" && nm != "lan") nm = "auto";
                    _cfg.NetworkMode = nm;
                    ConfigStore.Save(_cfg);
                    SetStatus(nm == "lan" ? "网络模式：局域网，正在搜索同网段设备…" :
                        nm == "hotspot" ? "网络模式：手机热点" : "网络模式：自动", Ui.Accent);
                    if (nm == "lan") ScanLanNow();
                    break;
                case "all":
                    SetAll(m.ContainsKey("on") && Convert.ToBoolean(m["on"]));
                    break;
                case "mode":
                    if (card != null) SetDeviceMode(card, m.ContainsKey("mirror") && Convert.ToBoolean(m["mirror"]));
                    break;
                case "volume":
                    if (cfg != null)
                    {
                        cfg.Volume = Math.Max(0, Math.Min(100, Convert.ToInt32(m["value"]))) / 100.0;
                        ConfigStore.Save(_cfg);
                        ApplyVolume(cfg);
                        if (card != null) card.SetVolumeValue(cfg.Volume, true);
                    }
                    break;
                case "theme":
                    _cfg.ThemeMode = Convert.ToString(m["mode"]);
                    ConfigStore.Save(_cfg);
                    ApplyThemeAndRepaint(true);
                    break;
                case "accent":
                    _cfg.Accent = AccentKey(Convert.ToString(m["color"]));
                    ConfigStore.Save(_cfg);
                    ApplyThemeAndRepaint(true);
                    break;
                case "setting":
                    if (m.ContainsKey("stopMirror"))
                        _cfg.StopMirrorOnWindowClose = Convert.ToBoolean(m["stopMirror"]);
                    if (m.ContainsKey("audioOutput"))
                    {
                        string ao = Convert.ToString(m["audioOutput"]);
                        if (_cfg.AudioOutputs.Contains(ao)) _cfg.AudioOutput = ao;
                    }
                    ConfigStore.Save(_cfg);
                    break;
                case "add":
                    AddDevice();
                    break;
                case "connect":
                    if (card != null) PromptConnect(card.Rt, card.Cfg);
                    break;
                case "rename":
                    if (card != null) RenameDevice(card);
                    break;
                case "details":
                    if (card != null) DeviceDetails(card.Rt, card.Cfg);
                    break;
                case "qa":
                    if (card != null) OpenAudioQuality(card);
                    break;
                case "qv":
                    if (card != null) OpenVideoQuality(card);
                    break;
                case "mini":
                    ToggleMini();
                    break;
                case "histconnect":
                    if (cfg != null && !string.IsNullOrEmpty(cfg.Address))
                        ConnectHistory(cfg.Address);
                    else if (m.ContainsKey("address"))
                        ConnectHistory(Convert.ToString(m["address"]));
                    break;
                case "histremove":
                    if (m.ContainsKey("key"))
                    {
                        string hk = Convert.ToString(m["key"]);
                        _cfg.History.RemoveAll(delegate(HistoryEntry h) { return h.Key == hk; });
                        ConfigStore.Save(_cfg);
                    }
                    break;
                case "paircode":
                    PairCodeOnly();
                    break;
                case "qrpair":
                    PairQrPayload(m.ContainsKey("payload") ? Convert.ToString(m["payload"]) : "");
                    break;
            }
        }

        DeviceConfig FindCfgByKey(string key)
        {
            foreach (DeviceConfig c in _cfg.Devices) if (c.Key == key) return c;
            return null;
        }

        DeviceCard FindCardByKey(string key)
        {
            foreach (DeviceCard c in _cards.Values)
                if (c.Cfg != null && c.Cfg.Key == key) return c;
            return null;
        }

        static string AccentKey(string color)
        {
            switch ((color ?? "").ToLowerInvariant())
            {
                case "blue": case "#4c8dff": return "blue";
                case "green": case "#2fbf8f": return "green";
                case "purple": case "#9b7bff": return "purple";
                case "orange": case "#f09a3e": return "orange";
                case "red": case "#f26d6d": return "red";
                default: return "blue";
            }
        }

        bool RecordHistory(DeviceRuntime d, DeviceConfig c)
        {
            string key = c.Key;
            if (string.IsNullOrEmpty(key)) return false;
            HistoryEntry h = null;
            foreach (HistoryEntry e in _cfg.History)
                if (e.Key == key) { h = e; break; }

            DateTime now = DateTime.Now;
            string stamp = now.ToString("yyyy-MM-dd HH:mm:ss");
            bool usbNow = !string.IsNullOrEmpty(d.UsbSerial) &&
                (c.Transport == "usb" || c.Transport == "auto");
            string addr = usbNow ? "USB" : (!string.IsNullOrEmpty(c.Address) ? c.Address : (d.Ip ?? ""));
            bool isNew = h == null;
            bool changed = false;
            if (isNew)
            {
                h = new HistoryEntry();
                h.Key = key;
                h.Count = 0;
                _cfg.History.Add(h);
                changed = true;
            }
            if (h.Name != c.Name || h.Model != c.Model || h.Emoji != c.Emoji ||
                h.Address != addr || h.Transport != c.Transport)
            {
                h.Name = c.Name;
                h.Model = c.Model;
                h.Emoji = c.Emoji;
                h.Address = addr;
                h.Transport = c.Transport;
                changed = true;
            }
            DateTime old;
            bool countNow = isNew || !DateTime.TryParse(h.LastSeen, out old) ||
                (now - old).TotalMinutes >= 10;
            if (countNow)
            {
                h.Count++;
                h.LastSeen = stamp;
                changed = true;
            }
            if (_cfg.History.Count > 40)
            {
                _cfg.History.Sort(delegate(HistoryEntry a, HistoryEntry b)
                {
                    return string.Compare(b.LastSeen, a.LastSeen, StringComparison.Ordinal);
                });
                _cfg.History.RemoveRange(40, _cfg.History.Count - 40);
                changed = true;
            }
            return changed;
        }

        void PairCodeOnly()
        {
            DeviceConfig temp = new DeviceConfig();
            temp.Key = "pair-temp";
            temp.Name = "无线调试设备";
            temp.Model = "";
            temp.Transport = "pair";
            Task t = PairWireless(temp);
        }

        async void PairQrPayload(string payload)
        {
            QrPairing.Data data;
            string err;
            if (!QrPairing.Parse(payload, out data, out err))
            {
                MessageBox.Show(DialogOwner, err, "二维码配对", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            BeginBusy("正在解析二维码的 mDNS 服务…", Ui.Accent);
            string endpoint = "";
            try
            {
                endpoint = await Task.Run<string>(delegate
                {
                    return QrPairing.FindService(data.Service, "_adb-tls-pairing._tcp");
                });
            }
            catch { }
            if (string.IsNullOrEmpty(endpoint))
            {
                EndBusy();
                MessageBox.Show(DialogOwner,
                    "没有找到配对服务。请在手机上保持「使用二维码配对设备」界面打开，并确认手机和电脑在同一网络。",
                    "二维码配对", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SetStatus("二维码配对服务：" + endpoint + "，正在配对…", Ui.Accent);
            try
            {
                string r = await Task.Run<string>(delegate
                {
                    return Adb.Run("pair " + endpoint + " " + data.Code, 12000);
                });
                bool paired = r.IndexOf("Successfully paired", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              r.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!paired)
                {
                    SetStatus("二维码配对失败：" + r.Trim(), Ui.Warn);
                    MessageBox.Show(DialogOwner, "配对失败：\r\n" + r.Trim(), "二维码配对",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string connect = "";
                try
                {
                    connect = await Task.Run<string>(delegate { return QrPairing.FindConnectService(); });
                    if (!string.IsNullOrEmpty(connect))
                        await Task.Run<string>(delegate { return Adb.Run("connect " + connect, 8000); });
                }
                catch { }
                SetStatus("二维码配对成功" + (connect.Length > 0 ? "，已连接 " + connect : "，等待 mDNS 发现"), Ui.Accent);
            }
            catch (Exception ex)
            {
                SetStatus("二维码配对失败：" + ex.Message, Ui.Err);
            }
            finally
            {
                EndBusy();
            }
            RefreshNow();
        }

        async void ConnectHistory(string addr)
        {            addr = (addr ?? "").Trim();
            if (addr.Length == 0 || addr == "USB")
            {
                SetStatus("这条历史记录没有可用的网络地址，请插 USB 或重新配对。", Ui.Warn);
                return;
            }
            BeginBusy("正在连接历史设备 " + addr + "…", Ui.Accent);
            try
            {
                string r = await Task.Run<string>(delegate { return Adb.Run("connect " + addr, 8000); });
                SetStatus("连接 " + addr + "：" + r.Trim(), Ui.Accent);
            }
            catch (Exception ex)
            {
                SetStatus("连接失败：" + ex.Message, Ui.Err);
            }
            finally
            {
                EndBusy();
            }
            RefreshNow();
        }

        async void ScanLanNow()
        {
            List<NetIface> interfaces = new List<NetIface>(_net.Interfaces);
            if (interfaces.Count == 0)
            {
                SetStatus("没有可扫描的局域网网卡。", Ui.Warn);
                return;
            }
            BeginBusy("正在扫描局域网 5555 端口…", Ui.Accent);
            int found = 0;
            try
            {
                List<string> hits = await Task.Run<List<string>>(delegate
                {
                    return LanScan.FindAdbTcp(interfaces);
                });
                foreach (string ip in hits)
                {
                    string ep = ip + ":" + LanScan.AdbTcpPort;
                    await Task.Run<string>(delegate { return Adb.Run("connect " + ep, 2500); });
                    found++;
                }
                SetStatus(found > 0
                    ? "局域网扫描完成，发现 " + found + " 个 5555 端口；请刷新设备列表。"
                    : "局域网扫描完成，没有发现 5555 端口。无线调试随机端口请用 mDNS 或配对。", Ui.Accent);
            }
            catch (Exception ex)
            {
                SetStatus("局域网扫描失败：" + ex.Message, Ui.Err);
            }
            finally
            {
                EndBusy();
            }
            RefreshNow();
        }

        void MaybeShowNotice()
        {
            if (HasArg("--no-notice")) return;
            if (_cfg.NoticeVersion == AppVersion) return;
            ShowNotice(false);
        }

        void ShowNotice(bool force)
        {
            if (!force && _cfg.NoticeVersion == AppVersion) return;
            using (WelcomeForm f = new WelcomeForm(AppVersion))
            {
                f.ShowDialog(DialogOwner);
                if (f.Accepted)
                {
                    _cfg.NoticeVersion = AppVersion;
                    ConfigStore.Save(_cfg);
                }
            }
        }

        static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        void BuildUi()
        {
            _side = new Panel();
            _side.Dock = DockStyle.Left;
            _side.Width = 196;
            _side.BackColor = Ui.Sidebar;
            _side.Paint += SidebarPaint;
            _side.MouseClick += delegate(object s, MouseEventArgs e) { SidebarClick(e.Y); };

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Ui.Bg;
            Controls.Add(content);
            Controls.Add(_side);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 84;
            header.BackColor = Ui.Bg;
            header.Paint += HeaderPaint;
            content.Controls.Add(header);

            _lblNet = new Label();
            _lblNet.AutoSize = false;
            _lblNet.Location = new Point(28, 52);
            _lblNet.Size = new Size(620, 22);
            _lblNet.ForeColor = Ui.Dim;
            _lblNet.BackColor = Ui.Bg;
            _lblNet.Font = new Font("Microsoft YaHei UI", 9f);
            _lblNet.Text = "📶 正在检测网络…";
            header.Controls.Add(_lblNet);

            _btnRefresh = Ui.MakeButton("⟳ 刷新", 80, 30);
            _btnRefresh.Click += delegate { RefreshNow(); };
            header.Controls.Add(_btnRefresh);

            _btnAdd = Ui.MakeButton("＋ 添加", 80, 30);
            _btnAdd.Click += delegate { AddDevice(); };
            header.Controls.Add(_btnAdd);

            _btnMini = Ui.MakeButton("▣ 小窗", 80, 30);
            _btnMini.Click += delegate { ToggleMini(); };
            header.Controls.Add(_btnMini);

            _btnAllOn = Ui.MakeButton("全部开启", 80, 30);
            _btnAllOn.Click += delegate { SetAll(true); };
            header.Controls.Add(_btnAllOn);

            _btnAllOff = Ui.MakeButton("全部关闭", 80, 30);
            _btnAllOff.Click += delegate { SetAll(false); };
            header.Controls.Add(_btnAllOff);

            _btnGuide = Ui.MakeButton("连接指引", 80, 30);
            _btnGuide.Click += delegate { ShowConnectionGuide(); };
            header.Controls.Add(_btnGuide);

            header.Resize += delegate { LayoutHeader(header); };

            _pageDevice = new Panel();
            _pageDevice.Dock = DockStyle.Fill;
            _pageDevice.BackColor = Ui.Bg;
            content.Controls.Add(_pageDevice);

            _diagram = new DiagramPanel();
            _diagram.Dock = DockStyle.Top;
            _diagram.Height = 176;
            _pageDevice.Controls.Add(_diagram);
            _diagram.RenameRequested += delegate(DeviceRuntime d)
            {
                DeviceConfig c = FindCfg(d);
                if (c != null) RenameConfig(d, c);
            };
            _diagram.SettingsRequested += delegate(DeviceRuntime d)
            {
                DeviceConfig c = FindCfg(d);
                if (c != null) DeviceDetails(d, c);
            };
            _diagram.DeviceActivated += delegate(DeviceRuntime d)
            {
                DeviceConfig c = FindCfg(d);
                if (c != null) DeviceDetails(d, c);
            };
            _diagram.AudioSettingsRequested += delegate { ManageAudioOutputs(); };
            _diagram.PcRenameRequested += delegate { RenamePc(); };
            _diagram.PcSettingsRequested += delegate { SetPage(2); };

            Panel dragBar = new Panel();
            dragBar.Dock = DockStyle.Top;
            dragBar.Height = 24;
            dragBar.BackColor = Ui.Bg;
            Label dragLabel = new Label();
            dragLabel.AutoSize = false;
            dragLabel.Location = new Point(28, 3);
            dragLabel.Size = new Size(300, 18);
            dragLabel.Text = "↔ 拖动节点可自由调整布局";
            dragLabel.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            dragLabel.ForeColor = Ui.Accent;
            dragLabel.BackColor = Ui.Bg;
            dragBar.Controls.Add(dragLabel);
            _pageDevice.Controls.Add(dragBar);

            _list = new FlowLayoutPanel();
            _list.Dock = DockStyle.Fill;
            _list.FlowDirection = FlowDirection.TopDown;
            _list.WrapContents = false;
            _list.AutoScroll = true;
            _list.BackColor = Ui.Bg;
            _list.Padding = new Padding(20, 6, 20, 6);
            _list.Resize += delegate { RelayoutCards(); LayoutVScroll(); };
            _list.HandleCreated += delegate
            {
                Ui.HideVerticalScroll(_list);
                Ui.ApplyScrollTheme(_list);
                LayoutVScroll();
            };
            _list.Scroll += delegate { Ui.ApplyScrollTheme(_list); LayoutVScroll(); };
            _list.Layout += delegate { Ui.ApplyScrollTheme(_list); LayoutVScroll(); };
            _pageDevice.Controls.Add(_list);

            _vscroll = new DarkScrollBar(_list);
            _pageDevice.Controls.Add(_vscroll);
            _pageDevice.Resize += delegate { LayoutVScroll(); };

            _loadingCard = new LoadingCard();
            _loadingCard.Width = Math.Max(300, _list.ClientSize.Width - 30);
            _loadingCard.Visible = false;
            _list.Controls.Add(_loadingCard);

            _pageAbout = new Panel();
            _pageAbout.Dock = DockStyle.Fill;
            _pageAbout.BackColor = Ui.Bg;
            _pageAbout.Visible = false;
            _pageAbout.Paint += AboutPaint;
            Button btnNotice = Ui.MakeButton("开源声明与 README", 160, 32);
            btnNotice.Location = new Point(30, 318);
            btnNotice.Click += delegate { ShowNotice(true); };
            _pageAbout.Controls.Add(btnNotice);
            Button btnFeedback = Ui.MakeButton("反馈与崩溃日志", 150, 32);
            btnFeedback.Location = new Point(200, 318);
            btnFeedback.Click += delegate { CrashReporter.ShowFeedback(this); };
            _pageAbout.Controls.Add(btnFeedback);
            content.Controls.Add(_pageAbout);

            _pageSettings = new Panel();
            _pageSettings.Dock = DockStyle.Fill;
            _pageSettings.BackColor = Ui.Bg;
            _pageSettings.Visible = false;
            _pageSettings.Paint += SettingsPaint;
            content.Controls.Add(_pageSettings);
            BuildSettings();

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 58;
            footer.BackColor = Ui.Bg;
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Ui.CardBorder))
                    e.Graphics.DrawLine(p, 24, 0, ((Control)s).Width - 24, 0);
            };

            _lblSteps = new Label();
            _lblSteps.AutoSize = false;
            _lblSteps.Location = new Point(28, 8);
            _lblSteps.Size = new Size(900, 20);
            _lblSteps.ForeColor = Ui.Dim;
            _lblSteps.BackColor = Color.Transparent;
            _lblSteps.Font = new Font("Microsoft YaHei UI", 8.5f);

            _lblStatus = new Label();
            _lblStatus.AutoSize = false;
            _lblStatus.Location = new Point(28, 30);
            _lblStatus.Size = new Size(900, 22);
            _lblStatus.ForeColor = Ui.Accent;
            _lblStatus.BackColor = Color.Transparent;
            _lblStatus.Font = new Font("Microsoft YaHei UI", 9f);
            _lblStatus.Text = "准备就绪";

            _statusSpinner = new LoadingSpinner();
            _statusSpinner.Size = new Size(14, 14);
            _statusSpinner.Location = new Point(6, 32);
            footer.Controls.Add(_statusSpinner);

            footer.Controls.Add(_lblSteps);
            footer.Controls.Add(_lblStatus);
            footer.Resize += delegate
            {
                _lblSteps.Width = footer.Width - 56;
                _lblStatus.Width = footer.Width - 56;
            };
            content.Controls.Add(footer);

            content.Controls.Clear();
            content.Controls.Add(_pageDevice);
            content.Controls.Add(_pageAbout);
            content.Controls.Add(_pageSettings);
            content.Controls.Add(footer);
            content.Controls.Add(header);

            _pageDevice.Controls.Clear();
            _pageDevice.Controls.Add(_list);
            _pageDevice.Controls.Add(_diagram);
            _pageDevice.Controls.Add(dragBar);
            _pageDevice.Controls.Add(_vscroll);
            _vscroll.BringToFront();
            LayoutVScroll();

            LayoutHeader(header);

            _btnTheme = Ui.MakeButton(Ui.Dark ? "☀ 浅色模式" : "☾ 深色模式", 160, 32);
            _btnTheme.Location = new Point(14, Math.Max(0, _side.Height - 78));
            _btnTheme.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _btnTheme.ForeColor = Ui.ButtonFg;
            _btnTheme.BackColor = Ui.ButtonBg;
            _btnTheme.Click += delegate
            {
                _cfg.ThemeMode = Ui.Dark ? "light" : "dark";
                ConfigStore.Save(_cfg);
                ApplyThemeAndRepaint(true);
            };
            _side.Controls.Add(_btnTheme);
            _side.Resize += delegate
            {
                if (_btnTheme != null)
                    _btnTheme.Location = new Point(14, Math.Max(0, _side.Height - 78));
            };
        }

        void LayoutHeader(Panel header)
        {
            if (_btnRefresh == null || _btnAllOff == null) return;
            int y = 16;
            int x = header.Width - 24;
            _btnRefresh.Location = new Point(x - _btnRefresh.Width, y); x -= _btnRefresh.Width + 8;
            _btnAdd.Location = new Point(x - _btnAdd.Width, y); x -= _btnAdd.Width + 8;
            _btnMini.Location = new Point(x - _btnMini.Width, y); x -= _btnMini.Width + 8;
            _btnAllOn.Location = new Point(x - _btnAllOn.Width, y); x -= _btnAllOn.Width + 8;
            _btnAllOff.Location = new Point(x - _btnAllOff.Width, y); x -= _btnAllOff.Width + 8;
            _btnGuide.Location = new Point(x - _btnGuide.Width, y);
            if (_lblNet != null) _lblNet.Width = Math.Max(220, header.Width - 480);
        }

        void SidebarPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Control c = (Control)sender;
            using (SolidBrush b = new SolidBrush(Ui.Sidebar)) g.FillRectangle(b, 0, 0, c.Width, c.Height);
            using (Pen p = new Pen(Ui.CardBorder)) g.DrawLine(p, c.Width - 1, 0, c.Width - 1, c.Height);

            Rectangle tile = new Rectangle(18, 18, 60, 60);
            using (GraphicsPath p = Ui.Round(tile, 16))
            using (SolidBrush b = new SolidBrush(Ui.HeaderBg)) g.FillPath(b, p);
            if (_logo != null)
            {
                int lw = 44;
                int lh = (int)((double)_logo.Height / _logo.Width * lw);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_logo, new Rectangle(tile.X + (tile.Width - lw) / 2, tile.Y + (tile.Height - lh) / 2, lw, lh));
            }

            using (Font f = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Ui.Text))
                g.DrawString("AudioHub", f, b, 88, 30);
            using (Font f = new Font("Microsoft YaHei UI", 8f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
                g.DrawString("多设备音频汇聚", f, b, 89, 52);

            NavItem(g, 104, "🎛", "设备", _page == 0);
            NavItem(g, 152, "ℹ", "关于", _page == 1);
            NavItem(g, 200, "⚙", "设置", _page == 2);

            using (Font f = new Font("Microsoft YaHei UI", 7.5f))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(186, 190, 200)))
                g.DrawString(AppVersion + " · scrcpy 4.1", f, b, 20, c.Height - 26);
        }

        void NavItem(Graphics g, int y, string emoji, string text, bool active)
        {
            Rectangle r = new Rectangle(14, y, _side.Width - 28, 38);
            if (active)
            {
                using (GraphicsPath p = Ui.Round(r, 10))
                using (SolidBrush b = new SolidBrush(Ui.AccentSoft)) g.FillPath(b, p);
                using (SolidBrush b = new SolidBrush(Ui.Accent)) g.FillRectangle(b, 14, y + 10, 4, 18);
            }
            using (Font f = new Font("Segoe UI Emoji", 11f))
            using (SolidBrush b = new SolidBrush(active ? Ui.Accent : Ui.Dim))
                g.DrawString(emoji, f, b, 26, y + 8);
            using (Font f = new Font("Microsoft YaHei UI", 10f, active ? FontStyle.Bold : FontStyle.Regular))
            using (SolidBrush b = new SolidBrush(active ? Ui.Text : Ui.Dim))
                g.DrawString(text, f, b, 56, y + 9);
        }

        void SidebarClick(int y)
        {
            if (y >= 104 && y <= 142) SetPage(0);
            else if (y >= 152 && y <= 190) SetPage(1);
            else if (y >= 200 && y <= 238) SetPage(2);
        }

        void SetPage(int p)
        {
            _page = p;
            _pageDevice.Visible = (p == 0);
            _pageAbout.Visible = (p == 1);
            _pageSettings.Visible = (p == 2);
            _side.Invalidate();
            Invalidate(true);
        }

        void AboutPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Control c = (Control)sender;
            using (SolidBrush b = new SolidBrush(Ui.Bg)) g.FillRectangle(b, 0, 0, c.Width, c.Height);

            Rectangle tile = new Rectangle(28, 16, 320, 108);
            Ui.Shadow(g, tile, 18);
            using (GraphicsPath p = Ui.Round(tile, 18))
            using (SolidBrush b = new SolidBrush(Ui.HeaderBg)) g.FillPath(b, p);
            if (_logo != null)
            {
                int lw = 240;
                int lh = (int)((double)_logo.Height / _logo.Width * lw);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_logo, new Rectangle(tile.X + (tile.Width - lw) / 2, tile.Y + (tile.Height - lh) / 2, lw, lh));
            }

            using (Font f = new Font("Microsoft YaHei UI", 9f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
            {
                g.DrawString("AudioHub · 多设备音频汇聚", f, b, 30, 146);
                g.DrawString("把手机、平板的声音通过 Wi-Fi 或 USB 汇聚到电脑，再输出给蓝牙耳机。", f, b, 30, 174);
                g.DrawString("版本 " + AppVersion + " · scrcpy 4.1 · adb 37.0.0", f, b, 30, 202);
                g.DrawString("作者 YakuYo · Apache-2.0 · 开源软件", f, b, 30, 230);
                g.DrawString("配置与日志：AudioHubData\\config.json", f, b, 30, 258);
                g.DrawString("测试反馈群 QQ：" + CrashReporter.FeedbackQQ + " · 邮箱：" + CrashReporter.FeedbackEmail, f, b, 30, 286);
            }
        }

        void ToggleMini()
        {
            if (_mini != null && !_mini.IsDisposed)
            {
                _mini.Close();
                _mini = null;
                return;
            }
            _mini = new MiniForm(this);
            _mini.Show(this);
        }

        public List<MiniDevice> MiniSnapshot()
        {
            List<MiniDevice> list = new List<MiniDevice>();
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig c = FindCfg(d);
                if (c == null) continue;
                MiniDevice m = new MiniDevice();
                m.Key = c.Key;
                m.Name = c.Name;
                m.Emoji = c.Emoji;
                m.Volume = c.Volume;
                m.Enabled = c.Enabled;
                m.Running = IsRunning(c.Key);
                m.Transport = c.Transport;
                DeviceCard card;
                if (_cards.TryGetValue(c.Key, out card)) m.Busy = card.Busy;
                list.Add(m);
            }
            return list;
        }

        DeviceRuntime FindRuntime(string key)
        {
            foreach (DeviceRuntime d in _devices) if (d.Key == key) return d;
            foreach (DeviceRuntime d in _devices) if (d.Model == key) return d;
            return null;
        }

        public void MiniBecameInvisible(MiniForm f)
        {
            if (_mini == f) _mini = null;
            try { f.Close(); } catch { }
            SetStatus("小窗已隐藏，可点「小窗」重新打开", Ui.Dim);
        }

        public void MiniSetEnabled(string key, bool on)        {
            DeviceConfig c = FindCfg(key);
            if (c == null) return;
            c.Enabled = on;
            ConfigStore.Save(_cfg);
            if (on)
            {
                DeviceRuntime d = FindRuntime(key);
                if (d != null) EnsureStarted(d, c);
            }
            else StopDevice(key);
            foreach (DeviceCard card in _cards.Values) card.RefreshState();
        }

        public void MiniSetVolume(string key, double v)
        {
            DeviceConfig c = FindCfg(key);
            if (c == null) return;
            c.Volume = v;
            ConfigStore.Save(_cfg);
            ApplyVolume(c);
        }

        void HeaderPaint(object sender, PaintEventArgs e)
        {
            Control c = (Control)sender;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Ui.Bg)) g.FillRectangle(b, 0, 0, c.Width, c.Height);
            using (Font f = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Ui.Text))
                g.DrawString(_page == 0 ? "设备" : (_page == 1 ? "关于" : "设置"), f, b, 26, 14);

        }
        void BuildSettings()
        {
            string[] modes = new string[] { "light", "dark", "system" };
            string[] names = new string[] { "浅色", "深色", "跟随系统" };
            int x = 30;
            for (int i = 0; i < modes.Length; i++)
            {
                Button b = Ui.MakeButton(names[i], 100, 34);
                b.Location = new Point(x, 96);
                b.Tag = "mode:" + modes[i];
                b.Click += delegate(object s, EventArgs e)
                {
                    _cfg.ThemeMode = ((string)((Button)s).Tag).Substring(5);
                    ConfigStore.Save(_cfg);
                    ApplyThemeAndRepaint(true);
                };
                _pageSettings.Controls.Add(b);
                x += 108;
            }

            string[] keys = new string[] { "pink", "blue", "green", "purple", "orange", "red" };
            x = 30;
            foreach (string key in keys)
            {
                Button sw = new Button();
                sw.Size = new Size(40, 40);
                sw.Location = new Point(x, 210);
                sw.FlatStyle = FlatStyle.Flat;
                sw.FlatAppearance.BorderSize = 2;
                sw.FlatAppearance.BorderColor = Ui.CardBorder;
                sw.BackColor = Ui.AccentOf(key);
                sw.Tag = "accent:" + key;
                sw.Click += delegate(object s, EventArgs e)
                {
                    _cfg.Accent = ((string)((Button)s).Tag).Substring(7);
                    ConfigStore.Save(_cfg);
                    ApplyThemeAndRepaint(true);
                };
                _pageSettings.Controls.Add(sw);
                x += 50;
            }

            Button audio = Ui.MakeButton("管理音频输出", 160, 34);
            audio.Location = new Point(30, 374);
            audio.Click += delegate { ManageAudioOutputs(); };
            _pageSettings.Controls.Add(audio);

            CheckBox stopMirror = new CheckBox();
            stopMirror.Text = "关闭投屏窗口后结束投屏（默认开）";
            stopMirror.Location = new Point(30, 30);
            stopMirror.AutoSize = true;
            stopMirror.BackColor = Ui.Bg;
            stopMirror.ForeColor = Ui.Text;
            stopMirror.Font = new Font("Microsoft YaHei UI", 9f);
            stopMirror.Checked = _cfg.StopMirrorOnWindowClose;
            stopMirror.CheckedChanged += delegate
            {
                _cfg.StopMirrorOnWindowClose = stopMirror.Checked;
                ConfigStore.Save(_cfg);
                SetStatus(stopMirror.Checked ? "已开启：关闭投屏窗口后结束投屏" : "已关闭：关闭投屏窗口后保留状态",
                    Ui.Dim);
            };
            _pageSettings.Controls.Add(stopMirror);
        }

        void ManageAudioOutputs()
        {
            using (Form f = new Form())
            {
                f.Text = "音频输出";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(540, 390);

                Label tip = new Label();
                tip.Text = "音频输出名称（仅影响显示；实际播放跟随 Windows 默认输出）";
                tip.Location = new Point(20, 16);
                tip.AutoSize = true;
                tip.ForeColor = Ui.Dim;
                f.Controls.Add(tip);

                ListBox lb = new ListBox();
                lb.Location = new Point(20, 48);
                lb.Size = new Size(496, 170);
                lb.BackColor = Ui.Card;
                lb.ForeColor = Ui.Text;
                lb.BorderStyle = BorderStyle.FixedSingle;
                foreach (string s in _cfg.AudioOutputs) lb.Items.Add(s);
                int sel = _cfg.AudioOutputs.IndexOf(_cfg.AudioOutput);
                if (sel >= 0) lb.SelectedIndex = sel;
                f.Controls.Add(lb);

                Label nl = new Label();
                nl.Text = "名称";
                nl.Location = new Point(20, 230);
                nl.AutoSize = true;
                nl.ForeColor = Ui.Dim;
                f.Controls.Add(nl);

                TextBox txt = new TextBox();
                txt.Location = new Point(20, 252);
                txt.Width = 300;
                txt.Text = _cfg.AudioOutput;
                txt.BackColor = Color.FromArgb(34, 39, 49);
                txt.ForeColor = Ui.Text;
                txt.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(txt);

                MethodInvoker refresh = delegate
                {
                    int keep = lb.SelectedIndex;
                    lb.Items.Clear();
                    foreach (string s in _cfg.AudioOutputs) lb.Items.Add(s);
                    if (keep >= 0 && keep < lb.Items.Count) lb.SelectedIndex = keep;
                    else if (lb.Items.Count > 0) lb.SelectedIndex = 0;
                };
                lb.SelectedIndexChanged += delegate
                {
                    if (lb.SelectedIndex >= 0) txt.Text = (string)lb.Items[lb.SelectedIndex];
                };

                Button add = Ui.MakeButton("添加", 76, 32);
                add.Location = new Point(20, 300);
                add.Click += delegate
                {
                    string n = txt.Text.Trim();
                    if (n.Length == 0) return;
                    if (!_cfg.AudioOutputs.Contains(n)) _cfg.AudioOutputs.Add(n);
                    ConfigStore.Save(_cfg);
                    refresh();
                    lb.SelectedIndex = lb.Items.IndexOf(n);
                };
                f.Controls.Add(add);

                Button rename = Ui.MakeButton("重命名", 76, 32);
                rename.Location = new Point(104, 300);
                rename.Click += delegate
                {
                    if (lb.SelectedIndex < 0) return;
                    string n = txt.Text.Trim();
                    if (n.Length == 0) return;
                    string old = (string)lb.Items[lb.SelectedIndex];
                    if (old == n) return;
                    if (_cfg.AudioOutputs.Contains(n)) return;
                    int idx = _cfg.AudioOutputs.IndexOf(old);
                    if (idx < 0) return;
                    _cfg.AudioOutputs[idx] = n;
                    if (_cfg.AudioOutput == old) _cfg.AudioOutput = n;
                    ConfigStore.Save(_cfg);
                    refresh();
                    lb.SelectedIndex = idx;
                };
                f.Controls.Add(rename);

                Button del = Ui.MakeButton("删除", 66, 32);
                del.Location = new Point(188, 300);
                del.Click += delegate
                {
                    if (lb.SelectedIndex < 0) return;
                    string n = (string)lb.Items[lb.SelectedIndex];
                    if (n == "Windows 默认输出" || _cfg.AudioOutputs.Count <= 1) return;
                    _cfg.AudioOutputs.Remove(n);
                    if (_cfg.AudioOutput == n) _cfg.AudioOutput = "Windows 默认输出";
                    ConfigStore.Save(_cfg);
                    refresh();
                };
                f.Controls.Add(del);

                Button use = Ui.MakeButton("设为当前", 90, 32);
                use.Location = new Point(262, 300);
                use.Click += delegate
                {
                    if (lb.SelectedIndex < 0) return;
                    _cfg.AudioOutput = (string)lb.Items[lb.SelectedIndex];
                    ConfigStore.Save(_cfg);
                    _diagram.AudioOutputName = _cfg.AudioOutput;
                    _diagram.AudioOutputSub = _cfg.AudioOutput == "Windows 默认输出"
                        ? "Windows 默认输出" : "音频输出显示名";
                    _diagram.Invalidate();
                    f.Invalidate();
                };
                f.Controls.Add(use);

                Button close = Ui.MakeButton("关闭", 76, 32);
                close.Location = new Point(440, 300);
                close.Click += delegate { f.Close(); };
                f.Controls.Add(close);

                f.Shown += delegate { Ui.ApplyScrollTheme(lb); };
                f.ShowDialog(DialogOwner);
            }
        }

        void SettingsPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Ui.Bg)) g.FillRectangle(b, 0, 0, ((Control)sender).Width, ((Control)sender).Height);
            using (Font f = new Font("Microsoft YaHei UI", 9f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
            {
                g.DrawString("主题模式", f, b, 30, 68);
                g.DrawString("主题色", f, b, 30, 182);
                g.DrawString("跟随系统会在 Windows 切换深浅色时自动跟随。", f, b, 30, 268);
                g.DrawString("音频输出", f, b, 30, 300);
                g.DrawString("当前：" + _cfg.AudioOutput, f, b, 30, 324);
                g.DrawString("实际播放跟随 Windows 默认输出；这里管理显示名称。", f, b, 30, 348);
            }
        }

        void ApplyThemeAndRepaint(bool repaint)
        {
            bool dark = _cfg.ThemeMode == "dark" || (_cfg.ThemeMode == "system" && IsSystemDark());
            Ui.ApplyTheme(dark, _cfg.Accent);
            if (!repaint) return;
            BackColor = Ui.Bg;
            UpdateColors(this);
            if (_lblNet != null) { _lblNet.BackColor = Ui.Bg; _lblNet.ForeColor = Ui.Dim; }
            if (_lblSteps != null) { _lblSteps.BackColor = Ui.Bg; _lblSteps.ForeColor = Ui.Dim; }
            if (_lblStatus != null) { _lblStatus.BackColor = Ui.Bg; }
            if (_side != null) { _side.BackColor = Ui.Sidebar; _side.Refresh(); }
            if (_list != null) _list.BackColor = Ui.Bg;
            if (_list != null) Ui.ApplyScrollTheme(_list);
            if (_diagram != null) _diagram.BackColor = Ui.Bg;
            if (_pageDevice != null) _pageDevice.BackColor = Ui.Bg;
            if (_pageAbout != null) _pageAbout.BackColor = Ui.Bg;
            if (_pageSettings != null) _pageSettings.BackColor = Ui.Bg;
            foreach (DeviceCard card in _cards.Values)
            {
                card.BackColor = Ui.Bg;
                card.Slider.BackColor = Ui.Card;
                card.Speaker.BackColor = Ui.Card;
                card.Speaker.ForeColor = Ui.Dim;
                card.TxtVol.BackColor = Ui.Card;
                card.TxtVol.ForeColor = Ui.Text;
                card.LblPct.BackColor = Ui.Card;
                card.LblPct.ForeColor = Ui.Dim;
                card.Invalidate();
            }
            if (_loadingCard != null) _loadingCard.Invalidate();
            UpdateThemeButtons();
            if (_btnTheme != null)
            {
                _btnTheme.Text = Ui.Dark ? "☀ 浅色模式" : "☾ 深色模式";
                _btnTheme.BackColor = Ui.ButtonBg;
                _btnTheme.ForeColor = Ui.ButtonFg;
                _btnTheme.Invalidate();
            }
            Invalidate(true);
            if (_side != null) { _side.Invalidate(true); _side.Refresh(); }
            if (_diagram != null) _diagram.Invalidate();
        }

        void UpdateColors(Control root)
        {
            foreach (Control c in root.Controls)
            {
                if (c is ToggleSwitch || c is FlatSlider) c.BackColor = Ui.Card;
                else if (c is Label) c.BackColor = Ui.Bg;
                else if (c is CheckBox) { c.BackColor = Ui.Bg; c.ForeColor = Ui.Text; }
                else if (c is Button)
                {
                    string tg = c.Tag as string;
                    if (tg == null || !tg.StartsWith("accent:"))
                    {
                        c.BackColor = Ui.ButtonBg;
                        c.ForeColor = Ui.ButtonFg;
                    }
                }
                else if (c is Panel || c is FlowLayoutPanel) c.BackColor = Ui.Bg;
                UpdateColors(c);
            }
        }

        void UpdateThemeButtons()
        {
            if (_pageSettings == null) return;
            foreach (Control c in _pageSettings.Controls)
            {
                Button b = c as Button;
                if (b == null) continue;
                string tag = b.Tag as string;
                if (tag == null) continue;
                if (tag.StartsWith("mode:"))
                {
                    bool active = tag.Substring(5) == _cfg.ThemeMode;
                    b.BackColor = active ? Ui.AccentSoft : Ui.ButtonBg;
                    b.ForeColor = active ? Ui.Accent : Ui.ButtonFg;
                }
            }
        }

        bool IsSystemDark()
        {
            try
            {
                object v = Microsoft.Win32.Registry.GetValue(
                    "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize",
                    "AppsUseLightTheme", 1);
                return Convert.ToInt32(v) == 0;
            }
            catch { return false; }
        }

        void ShowConnectionGuide()
        {            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string[] paths = new string[]
            {
                Path.Combine(exeDir, "连接指引.md"),
                Path.Combine(exeDir, "github", "连接指引.md"),
                Path.Combine(AppPaths.BaseDir, "连接指引.md"),
                Path.Combine(AppPaths.BaseDir, "github", "连接指引.md")
            };
            foreach (string p in paths)
            {
                if (!File.Exists(p)) continue;
                DocViewer.Show(this, "连接指引", p);
                return;
            }
            MessageBox.Show(this, "未找到 连接指引.md。请查看 README 的 Wi-Fi 章节。",
                "连接指引", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        void ApplyDebugHooks()
        {
            string pg = Environment.GetEnvironmentVariable("AUDIOHUB_PAGE");
            if (pg == "settings") SetPage(2);
            else if (pg == "about") SetPage(1);
            string th = Environment.GetEnvironmentVariable("AUDIOHUB_THEME");
            if (th == "dark" || th == "light")
            {
                _cfg.ThemeMode = th;
                ApplyThemeAndRepaint(true);
            }
        }

        void SetStatus(string text, Color color)
        {
            _lblStatus.Text = text;
            _lblStatus.ForeColor = color;
        }

        void BeginBusy(string text, Color color)
        {
            _busyCount++;
            SetStatus(text, color);
            if (_statusSpinner != null) _statusSpinner.Start();
            if (_btnRefresh != null)
            {
                _btnRefresh.Text = "刷新中";
                _btnRefresh.Enabled = false;
            }
        }

        void EndBusy()
        {
            if (_busyCount > 0) _busyCount--;
            if (_busyCount == 0)
            {
                if (_statusSpinner != null) _statusSpinner.Stop();
                if (_btnRefresh != null)
                {
                    _btnRefresh.Text = "⟳ 刷新";
                    _btnRefresh.Enabled = true;
                }
            }
        }

        void ShowScanCard(bool loading, string title, string sub)
        {
            if (_loadingCard == null) return;
            _loadingCard.Width = Math.Max(300, _list.ClientSize.Width - 30);
            _loadingCard.SetState(loading, title, sub);
            _loadingCard.Visible = true;
        }

        void HideScanCard()
        {
            if (_loadingCard == null) return;
            _loadingCard.Visible = false;
            _loadingCard.SetState(false, "", "");
        }

        async void RefreshNow()
        {
            await RefreshCore(true);
        }

        async void RefreshAsync()
        {
            await RefreshCore(false);
        }

        async Task RefreshCore(bool manual)
        {
            if (_refreshing)
            {
                if (manual) SetStatus("正在刷新，请稍候…", Ui.Dim);
                return;
            }
            _refreshing = true;
            DeviceScanner.Boot("refresh-start");
            bool showBusy = manual || _devices.Count == 0;
            if (showBusy) BeginBusy("正在扫描设备… 首次启动 ADB 服务约需 5–10 秒", Ui.Dim);
            if (_devices.Count == 0)
            {
                ShowScanCard(true, "正在扫描设备…", "首次启动 ADB 服务约需 5–10 秒；之后每 5 秒自动刷新");
                if (_lblNet != null) { _lblNet.Text = "📶 正在检测网络…"; _lblNet.ForeColor = Ui.Dim; }
            }
            else if (manual && _lblNet != null)
            {
                _lblNet.Text = "📶 正在检测网络…";
                _lblNet.ForeColor = Ui.Dim;
            }
            try
            {
                List<DeviceRuntime> devs = await Task.Run<List<DeviceRuntime>>(delegate { return DeviceScanner.Scan(); });
                NetInfo net = await Task.Run<NetInfo>(delegate { return Net.Get(); });
                _devices = devs;
                _net = net;
                Apply();
                if (devs.Count == 0)
                {
                    string note = DeviceScanner.LastNote;
                    if (string.IsNullOrEmpty(note)) note = "确认 USB 调试/无线调试已开启，或点右上角「刷新」重试";
                    ShowScanCard(false, "没有发现设备", note);
                    SetStatus("没有发现设备：" + note, Ui.Warn);
                }
                else
                {
                    HideScanCard();
                }
            }
            catch (Exception ex)
            {
                SetStatus("刷新失败：" + ex.Message, Ui.Err);
                if (_devices.Count == 0) ShowScanCard(false, "扫描失败", ex.Message);
            }
            finally
            {
                _refreshing = false;
                EndBusy();
                // 历史地址重连放到后台，避免多个失效地址各等 5 秒拖慢首次显示。
                if (!_savedConnected)
                {
                    _savedConnected = true;
                    List<DeviceConfig> saved = new List<DeviceConfig>(_cfg.Devices);
                    Task savedTask = Task.Run(delegate { TrySavedConnections(saved); });
                }
            }
        }

        void Apply()
        {
            bool hotspot = false;
            foreach (DeviceRuntime d in _devices)
            {
                NetIface ni = _net.BestFor(d.Ip);
                d.IsHotspotHost = ni != null && ni.Gateway.Length > 0 && d.Ip == ni.Gateway;
                if (d.IsHotspotHost) hotspot = true;
            }

            foreach (DeviceRuntime d in _devices)
            {
                if (FindCfg(d) == null)
                {
                    DeviceConfig c = new DeviceConfig();
                    c.Key = d.Key;
                    c.Model = d.Model;
                    c.Name = d.Market != null && d.Market.Length > 0 ? d.Market : d.Model;
                    c.Emoji = d.Emoji;
                    if (!string.IsNullOrEmpty(d.TcpSerial)) c.Address = d.TcpSerial;
                    _cfg.Devices.Add(c);
                    ConfigStore.Save(_cfg);
                }
            }

            // 每次实际看到设备时更新“连接历史”，按硬件 Key 去重；只在变化时落盘。
            bool historyChanged = false;
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig hc = FindCfg(d);
                if (hc != null) historyChanged |= RecordHistory(d, hc);
            }
            if (historyChanged) ConfigStore.Save(_cfg);

            // 先建卡片，EnsureStarted 才能找到卡片并显示“启动中”进度
            SyncCards();
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig c = FindCfg(d);
                if (c != null && c.Enabled) EnsureStarted(d, c);
            }
            SyncCards();
            ApplyVolumes();

            _diagram.Devices = _devices;
            _diagram.Height = Math.Max(176, 26 + _devices.Count * 66);
            _diagram.Network = _net;
            _diagram.NetStatus = BuildNetworkSummary();
            _diagram.SpeedText = BuildTotalSpeed();
            _diagram.HotspotMode = hotspot;
            _diagram.AudioOutputName = string.IsNullOrEmpty(_cfg.AudioOutput) ? "Windows 默认输出" : _cfg.AudioOutput;
            _diagram.AudioOutputSub = _diagram.AudioOutputName == "Windows 默认输出"
                ? "Windows 默认输出" : "音频输出显示名";
            _diagram.PcName = string.IsNullOrEmpty(_cfg.PcName) ? "电脑" : _cfg.PcName;
            _diagram.Invalidate();
            LayoutVScroll();

            string ssid = _net.Ssid.Length > 0 ? _net.Ssid : "未连接 Wi-Fi";
            string band = _net.Band.Length > 0 ? _net.Band : "";
            if (_net.Interfaces.Count > 1)
            {
                List<string> parts = new List<string>();
                foreach (NetIface f in _net.Interfaces)
                {
                    string nm = f.Ssid.Length > 0 ? f.Ssid : (f.Wireless ? "Wi-Fi" : "以太网");
                    parts.Add(nm + " " + f.LocalIp);
                }
                _lblNet.Text = "📶 " + string.Join("  |  ", parts.ToArray())
                    + (hotspot ? " · 热点" : "");
            }
            else if (_net.Ssid.Length > 0)
            {
                _lblNet.Text = string.Format("📶 {0}   {1}    {2}  →  {3}   {4}",
                    ssid, band, _net.LocalIp, _net.Gateway, hotspot ? "· 手机热点模式" : "");
            }
            else
            {
                _lblNet.Text = string.Format("📶 {0} {1}  →  {2}   {3}",
                    _net.Primary != null && !_net.Primary.Wireless ? "以太网" : "网络",
                    _net.LocalIp, _net.Gateway, hotspot ? "· 手机热点模式" : "");
            }
            _lblNet.ForeColor = hotspot ? Ui.Accent : Ui.Dim;

            int running = 0;
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig rc = FindCfg(d);
                if (rc != null && IsRunning(rc.Key)) running++;
            }
            if (_devices.Count > 0)
            {
                bool needPick = false;
                foreach (DeviceRuntime d in _devices)
                {
                    DeviceConfig cc = FindCfg(d);
                    if (cc != null && string.IsNullOrEmpty(cc.Transport))
                    {
                        SetStatus("检测到 " + cc.Name + "：点卡片上的「连接方式」选择怎么连", Ui.Warn);
                        needPick = true;
                        break;
                    }
                }
                if (!needPick && (_lblStatus.Text.StartsWith("正在扫描") || _lblStatus.Text.StartsWith("没有发现设备")))
                    SetStatus(string.Format("在线 {0} 台 · 转发中 {1} 路", _devices.Count, running), Ui.Dim);
            }
            _lblSteps.Text = BuildSteps(running, hotspot);
            string subnetWarn = BuildSubnetWarning();
            if (subnetWarn.Length > 0) SetStatus(subnetWarn, Ui.Warn);
        }

        string BuildSteps(int running, bool hotspot)
        {
            string net;
            if (_net.Ssid.Length > 0) net = "Wi-Fi " + _net.Ssid + " · 本机 " + (_net.LocalIp.Length > 0 ? _net.LocalIp : "?");
            else if (_net.LocalIp.Length > 0) net = "网络 " + _net.LocalIp;
            else net = "未检测到网络";

            if (_devices.Count == 0)
            {
                return "步骤  ① 手机与电脑连同一 Wi-Fi（或 USB）   ② 开启无线调试/USB 调试   ③ 连接或刷新   ④ 打开通道         " + net;
            }

            if (hotspot)
            {
                return string.Format("已发现 {0} 台 · 手机热点模式 · 可先 USB 切 adb tcpip，或手动 IP:端口    · 在线 {1} 台 / 转发 {2} 路",
                    _devices.Count, _devices.Count, running);
            }

            return string.Format("已发现 {0} 台 · {1}    · 点卡片「连接」选择 自动 / USB / Wi-Fi / 手动    · 在线 {2} 台 / 转发 {3} 路",
                _devices.Count, net, _devices.Count, running);
        }

        static Image LoadLogo()
        {
            try
            {
                using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("logo.png"))
                {
                    if (s == null) return null;
                    using (Image tmp = Image.FromStream(s)) return new Bitmap(tmp);
                }
            }
            catch { return null; }
        }

        DeviceConfig FindCfg(DeviceRuntime d)
        {
            if (d == null) return null;
            foreach (DeviceConfig c in _cfg.Devices)
                if (c.Key == d.Key) return c;

            // 手工添加的占位配置：按地址合并
            foreach (DeviceConfig c in _cfg.Devices)
            {
                if (string.IsNullOrEmpty(c.Address)) continue;
                if ((!string.IsNullOrEmpty(d.TcpSerial) &&
                     string.Equals(c.Address, d.TcpSerial, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(d.Ip) &&
                     string.Equals(c.Address, d.Ip, StringComparison.OrdinalIgnoreCase)))
                {
                    MigrateConfig(c, d);
                    return c;
                }
            }

            // 旧版本以 model 作为 key：只迁移一次
            foreach (DeviceConfig c in _cfg.Devices)
            {
                if (string.Equals(c.Key, d.Model, StringComparison.OrdinalIgnoreCase) ||
                    (string.Equals(c.Model, d.Model, StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(c.Key, c.Model, StringComparison.OrdinalIgnoreCase)))
                {
                    MigrateConfig(c, d);
                    return c;
                }
            }
            return null;
        }

        void MigrateConfig(DeviceConfig c, DeviceRuntime d)
        {
            bool changed = false;
            if (c.Key != d.Key) { c.Key = d.Key; changed = true; }
            if (string.IsNullOrEmpty(c.Model)) { c.Model = d.Model; changed = true; }
            if (string.IsNullOrEmpty(c.Name) || c.Name == "未知设备" || c.Name == "新设备" ||
                c.Name == "手动设备 " + c.Address || c.Name == d.Model)
            {
                if (!string.IsNullOrEmpty(d.Market) && c.Name != d.Market)
                {
                    c.Name = d.Market;
                    changed = true;
                }
            }
            if (string.IsNullOrEmpty(c.Address) && !string.IsNullOrEmpty(d.TcpSerial))
            {
                c.Address = d.TcpSerial;
                changed = true;
            }
            if (changed) ConfigStore.Save(_cfg);
        }

        DeviceConfig FindCfg(string key)
        {
            foreach (DeviceConfig c in _cfg.Devices) if (c.Key == key) return c;
            foreach (DeviceConfig c in _cfg.Devices) if (c.Model == key) return c;
            return null;
        }

        bool IsRunning(string key)
        {
            Process p;
            return _procs.TryGetValue(key, out p) && p != null && !p.HasExited;
        }

        QualityOptions BuildQuality(DeviceRuntime d, DeviceConfig c)
        {
            QualityOptions q = new QualityOptions();
            bool ownVideo = c != null && !string.IsNullOrEmpty(c.QualityPreset);
            bool ownAudio = c != null && !string.IsNullOrEmpty(c.AudioPreset);

            string vcodec = ownVideo && !string.IsNullOrEmpty(c.VideoCodec) ? c.VideoCodec : _cfg.VideoCodec;
            q.VideoCodec = vcodec == "h265" ? "h265" : "h264";
            q.HighQualityMode = ownVideo ? c.HighQualityMode : _cfg.HighQualityMode;

            q.AudioCodec = ownAudio && !string.IsNullOrEmpty(c.AudioCodec) ? c.AudioCodec
                : (string.IsNullOrEmpty(_cfg.AudioCodec) ? "opus" : _cfg.AudioCodec);
            q.AudioBitrateKbps = ownAudio ? c.AudioBitrateKbps : _cfg.AudioBitrateKbps;
            if (q.AudioBitrateKbps <= 0 && q.AudioCodec != "flac" && q.AudioCodec != "raw")
                q.AudioBitrateKbps = 128;
            q.AudioHighQualityMode = ownAudio ? c.AudioHighQualityMode : _cfg.HighQualityMode;

            string preset = ownVideo ? c.QualityPreset : _cfg.QualityPreset;
            if (string.IsNullOrEmpty(preset)) preset = "auto";
            int res = 0, fps = 0, br = 0;
            switch (preset)
            {
                case "low": res = 360; fps = 30; br = 500; break;
                case "legacy": res = 1280; fps = 0; br = 8000; break;
                case "standard": res = 480; fps = 30; br = 1000; break;
                case "hd": res = 720; fps = 60; br = 2500; break;
                case "uhd": res = 1080; fps = 60; br = 5000; break;
                case "bluray": res = 1440; fps = 60; br = 10000; break;
                case "4k": res = 2160; fps = 60; br = 20000; break;
                case "source": res = 0; fps = 60; br = 32000; break;
                case "custom":
                    int.TryParse(ownVideo && !string.IsNullOrEmpty(c.VideoResolution)
                        ? c.VideoResolution : _cfg.VideoResolution, out res);
                    fps = ownVideo ? c.VideoFps : _cfg.VideoFps;
                    br = ownVideo ? c.VideoBitrateKbps : _cfg.VideoBitrateKbps;
                    break;
                default:
                    bool usb = c != null && (c.Transport == "usb" ||
                        (string.IsNullOrEmpty(d.TcpSerial) && !string.IsNullOrEmpty(d.UsbSerial)));
                    if (d.IsHotspotHost) { res = 720; fps = 30; br = 3000; }
                    else if (usb) { res = 1080; fps = 60; br = 8000; }
                    else { res = 720; fps = 60; br = 4000; }
                    break;
            }
            q.MaxSize = res;
            q.Fps = fps;
            q.VideoBitrateKbps = br;
            return q;
        }

        void EnsureStarted(DeviceRuntime d, DeviceConfig c)
        {
            if (d == null || c == null) return;
            if (IsRunning(c.Key)) return;
            DeviceCard card;
            _cards.TryGetValue(c.Key, out card);
            if (d.State != "device")
            {
                if (card != null) card.SetBusy("等待设备就绪…", 3000);
                SetStatus("设备未就绪：请先确认 USB 调试已授权", Ui.Warn);
                return;
            }
            if (!d.Booted)
            {
                if (card != null) card.SetBusy("等待设备启动…", 3000);
                SetStatus("设备正在启动，启动完成后会自动开始", Ui.Warn);
                return;
            }
            string serial = ChooseSerial(d, c);
            if (string.IsNullOrEmpty(serial))
            {
                if (card != null) card.SetBusy("等待连接…", 3000);
                SetStatus("没有可用连接：点卡片「连接」选择 自动 / USB / Wi-Fi / 手动", Ui.Warn);
                return;
            }
            if (card != null) card.SetBusy(c.Mirror ? "投屏启动中…" : "投音启动中…", 3200);
            try
            {
                Process p = Streams.Start(serial, c.Mirror, BuildQuality(d, c));
                _procs[c.Key] = p;
                d.Proc = p;
                if (card != null)
                {
                    card.Rt = d;
                    card.RefreshState();
                }
                SetStatus(string.Format("已开启通道：{0}", c.Name), Ui.Accent);
            }
            catch (Exception ex)
            {
                if (card != null) card.ClearBusy();
                SetStatus("启动失败：" + ex.Message, Ui.Err);
            }
        }

        string ChooseSerial(DeviceRuntime d, DeviceConfig c)
        {
            if (d == null) return null;
            string mode = c == null || string.IsNullOrEmpty(c.Transport) ? "auto" : c.Transport;
            bool usb = !string.IsNullOrEmpty(d.UsbSerial);
            bool tcp = !string.IsNullOrEmpty(d.TcpSerial);

            if (mode == "usb") return usb ? d.UsbSerial : null;
            if (mode == "manual")
            {
                if (tcp && !string.IsNullOrEmpty(c.Address) &&
                    string.Equals(d.TcpSerial, c.Address, StringComparison.OrdinalIgnoreCase)) return d.TcpSerial;
                return string.IsNullOrEmpty(c.Address) ? null : c.Address;
            }
            if (mode == "tcpip" || mode == "pair" || mode == "wifi")
            {
                return tcp ? d.TcpSerial : null;
            }

            // auto：USB 优先；没有 USB 才走已建立的 Wi-Fi/无线调试
            if (usb) return d.UsbSerial;
            if (tcp) return d.TcpSerial;
            if (!string.IsNullOrEmpty(c == null ? null : c.Address)) return c.Address;
            return d.Serial;
        }

        void StopDevice(string key)
        {
            Process p;
            if (_procs.TryGetValue(key, out p) && p != null)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.Kill();
                        p.WaitForExit(4000);
                    }
                }
                catch { }
            }
            _procs.Remove(key);
            _speedSamples.Remove(key);
            DeviceCard card;
            if (_cards.TryGetValue(key, out card))
            {
                card.ClearBusy();
                card.Invalidate();
            }
        }

        void Shutdown()
        {
            _timer.Stop();
            if (_speedTimer != null) _speedTimer.Stop();
            if (_statusSpinner != null) _statusSpinner.Stop();
            List<string> keys = new List<string>(_procs.Keys);
            foreach (string k in keys) StopDevice(k);
        }

        void SyncCards()
        {
            HashSet<string> alive = new HashSet<string>();
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig c = FindCfg(d);
                if (c != null) alive.Add(c.Key);
            }

            List<string> gone = new List<string>();
            foreach (KeyValuePair<string, DeviceCard> kv in _cards)
                if (!alive.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (string k in gone)
            {
                DeviceCard old = _cards[k];
                _list.Controls.Remove(old);
                _cards.Remove(k);
                old.Dispose();
            }

            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig c = FindCfg(d);
                if (c == null) continue;
                DeviceCard card;
                if (!_cards.TryGetValue(c.Key, out card))
                {
                    card = new DeviceCard(c);
                    card.Width = Math.Max(240, _list.ClientSize.Width - 30);
                    HookCard(card);
                    _cards[c.Key] = card;
                    _list.Controls.Add(card);
                }
                card.Cfg = c;
                card.Rt = d;
                d.DisplayName = c.Name;
                d.ModelName = string.IsNullOrEmpty(c.Model) ? c.Key : c.Model;
                d.Transport = c.Transport;
                if (!string.IsNullOrEmpty(c.Emoji)) d.Emoji = c.Emoji;
                card.NetText = BuildNetLine(d, c);
                Process p;
                if (_procs.TryGetValue(c.Key, out p) && p != null && !p.HasExited) d.Proc = p;
                else d.Proc = null;
                card.RefreshState();
            }
            LayoutVScroll();
        }

        void RelayoutCards()
        {
            int w = Math.Max(240, _list.ClientSize.Width - 30);
            foreach (DeviceCard card in _cards.Values) card.Width = w;
            if (_loadingCard != null) _loadingCard.Width = Math.Max(300, w);
            LayoutVScroll();
        }

        void LayoutVScroll()
        {
            if (_layoutScrollBusy) return;
            if (_vscroll == null || _list == null || _pageDevice == null) return;
            _layoutScrollBusy = true;
            try
            {
                int top = (_diagram != null ? _diagram.Height : 0) + 24;
                int h = Math.Max(0, _pageDevice.ClientSize.Height - top);
                _vscroll.Bounds = new Rectangle(
                    Math.Max(0, _pageDevice.ClientSize.Width - 10), top, 10, h);
                bool overflow = _list.DisplayRectangle.Height > _list.ClientSize.Height + 2;
                _vscroll.Visible = overflow && h > 20;
                if (_vscroll.Visible) _vscroll.BringToFront();
                Ui.HideVerticalScroll(_list);
                _vscroll.Invalidate();
            }
            finally { _layoutScrollBusy = false; }
        }

        void HookCard(DeviceCard card)
        {
            card.VolumeChanged += delegate
            {
                if (card.Cfg == null) return;
                card.Cfg.Volume = card.Slider.Value;
                ConfigStore.Save(_cfg);
                ApplyVolume(card.Cfg);
            };

            card.VolumeCommitted += delegate
            {
                if (card.Cfg == null) return;
                card.Cfg.Volume = card.Slider.Value;
                ConfigStore.Save(_cfg);
                ApplyVolume(card.Cfg);
                card.SetVolumeValue(card.Cfg.Volume, true);
            };

            card.MirrorClicked += delegate { SetDeviceMode(card, true); };
            card.AudioClicked += delegate { SetDeviceMode(card, false); };
            card.AudioQualityClicked += delegate { OpenAudioQuality(card); };
            card.VideoQualityClicked += delegate { OpenVideoQuality(card); };

            card.ConnectClicked += delegate { PromptConnect(card.Rt, card.Cfg); };
            card.RenameClicked += delegate { RenameDevice(card); };
            card.SettingsClicked += delegate { DeviceDetails(card.Rt, card.Cfg); };
            card.RemoveClicked += delegate { RemoveDevice(card); };
        }

        void OpenAudioQuality(DeviceCard card)
        {
            if (card == null || card.Cfg == null) return;
            using (DeviceAudioQualityForm f = new DeviceAudioQualityForm(_cfg, card.Cfg))
            {
                if (f.ShowDialog(DialogOwner) != DialogResult.OK) return;
                RestartCardStream(card);
                SetStatus("已更新投音音质：" + card.Cfg.Name, Ui.Accent);
            }
        }

        void OpenVideoQuality(DeviceCard card)
        {
            if (card == null || card.Cfg == null) return;
            using (DeviceVideoQualityForm f = new DeviceVideoQualityForm(_cfg, card.Cfg))
            {
                if (f.ShowDialog(DialogOwner) != DialogResult.OK) return;
                RestartCardStream(card);
                SetStatus("已更新投屏画质：" + card.Cfg.Name, Ui.Accent);
            }
        }

        async void RestartCardStream(DeviceCard card)
        {
            if (card == null || card.Cfg == null || card.Rt == null) return;
            if (!IsRunning(card.Cfg.Key)) return;
            DeviceConfig c = card.Cfg;
            string key = c.Key;
            // scrcpy 被杀掉后，设备端音频采集/服务不会瞬间释放；立刻重启
            // 会出现“有画面没声音”。留一小段清理时间再拉起新进程。
            StopDevice(key);
            c.Enabled = true;
            ConfigStore.Save(_cfg);
            card.SetBusy("应用设置，重启音频/画面…", 8000);
            try
            {
                await Task.Delay(1200);
            }
            catch { }
            if (card.IsDisposed) return;
            DeviceRuntime d = FindRuntime(key);
            if (d != null) card.Rt = d;
            if (card.Rt == null) return;
            EnsureStarted(card.Rt, c);
        }

        async void SetDeviceMode(DeviceCard card, bool mirror)
        {
            if (card == null || card.Cfg == null) return;
            if (card.Busy)
            {
                SetStatus("正在启动/切换，请稍候…", Ui.Dim);
                return;
            }
            if (card.Rt == null)
            {
                SetStatus("设备不在线，无法开启", Ui.Warn);
                return;
            }
            DeviceConfig c = card.Cfg;
            bool same = c.Mirror == mirror;
            if (same && c.Enabled)
            {
                card.SetBusy("关闭中…", 3000);
                c.Enabled = false;
                ConfigStore.Save(_cfg);
                StopDevice(c.Key);
                card.RefreshState();
                SetStatus("已关闭：" + c.Name, Ui.Dim);
                return;
            }
            bool wasRunning = IsRunning(c.Key);
            c.Mirror = mirror;
            c.Enabled = true;
            ConfigStore.Save(_cfg);
            if (wasRunning)
            {
                StopDevice(c.Key);
                card.SetBusy("切换音频/画面，等待旧流释放…", 8000);
                await Task.Delay(1200);
                if (card.IsDisposed) return;
            }
            EnsureStarted(card.Rt, c);
            card.RefreshState();
            SetStatus(mirror ? "投屏：画面 + 声音" : "投音：仅音频流转", Ui.Accent);
        }

        void ApplyVolume(DeviceConfig c)
        {
            Process p;
            if (!_procs.TryGetValue(c.Key, out p) || p == null || p.HasExited) return;
            AudioMixer.SetVolume(p.Id, (float)Math.Max(0, Math.Min(1, c.Volume)));
        }

        void ApplyVolumes()
        {
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig c = FindCfg(d);
                if (c != null) ApplyVolume(c);
            }
        }

        string BuildNetLine(DeviceRuntime d, DeviceConfig c)
        {
            if (d == null) return "";
            string mode = c == null || string.IsNullOrEmpty(c.Transport) ? "auto" : c.Transport;
            bool usb = !string.IsNullOrEmpty(d.UsbSerial) &&
                       (mode == "usb" || mode == "auto");
            if (usb) return "USB 直连";
            NetIface same = _net.SameLanFor(d.Ip);
            NetIface ni = same != null ? same : _net.BestFor(d.Ip);
            if (same == null && ni != null && !string.IsNullOrEmpty(d.Ip))
                return "⚠ 不同网段：设备 " + d.Ip + " / 电脑 " + ni.LocalIp;
            if (same != null && _net.SameLanCount(d.Ip) > 1)
                return "⚠ 同网段双网卡，ADB 可能走错：" + d.Ip;
            string net = "Wi-Fi";
            if (ni != null)
            {
                if (ni.Ssid.Length > 0) net += " " + ni.Ssid;
                if (ni.Band.Length > 0) net += " " + ni.Band;
                if (ni.Signal.Length > 0) net += " · 信号 " + ni.Signal;
            }
            return net;
        }

        string BuildSubnetWarning()
        {
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig c = FindCfg(d);
                string mode = c == null || string.IsNullOrEmpty(c.Transport) ? "auto" : c.Transport;
                bool useUsb = !string.IsNullOrEmpty(d.UsbSerial) && (mode == "usb" || mode == "auto");
                if (useUsb || string.IsNullOrEmpty(d.Ip)) continue;
                if (_net.SameLanFor(d.Ip) != null)
                {
                    if (_net.SameLanCount(d.Ip) > 1)
                        return "⚠ 电脑有多块网卡在同一网段，ADB 可能走错：请临时禁用一块，或把移动 WiFi 的 LAN 改成不同网段";
                    continue;
                }
                NetIface ni = _net.BestFor(d.Ip);
                string dn = !string.IsNullOrEmpty(d.DisplayName) ? d.DisplayName
                    : (!string.IsNullOrEmpty(d.Market) ? d.Market : d.Model);
                return "⚠ " + dn + " 与电脑不在同一网段：设备 " + d.Ip
                    + (ni != null ? " / 电脑 " + ni.LocalIp : "") + "，请连同一 WiFi";
            }
            return "";
        }

        string BuildNetworkSummary()
        {
            if (_devices.Count == 0) return "";
            bool anyWifi = false, anyUsb = false, mismatch = false, ambiguous = false;
            HashSet<string> wifiNames = new HashSet<string>();
            foreach (DeviceRuntime d in _devices)
            {
                DeviceConfig c = FindCfg(d);
                string mode = c == null || string.IsNullOrEmpty(c.Transport) ? "auto" : c.Transport;
                bool useUsb = !string.IsNullOrEmpty(d.UsbSerial) &&
                    (mode == "usb" || mode == "auto");
                if (useUsb) anyUsb = true;
                else if (!string.IsNullOrEmpty(d.TcpSerial) ||
                         mode == "tcpip" || mode == "pair" || mode == "wifi" || mode == "manual")
                {
                    anyWifi = true;
                    if (_net.SameLanFor(d.Ip) == null) mismatch = true;
                    if (_net.SameLanCount(d.Ip) > 1) ambiguous = true;
                    NetIface ni = _net.BestFor(d.Ip);
                    if (ni != null) wifiNames.Add(ni.Ssid.Length > 0 ? ni.Ssid : ni.LocalIp);
                }
            }
            if (!anyWifi && anyUsb) return "USB 直连";
            if (wifiNames.Count > 1)
                return "Wi-Fi " + string.Join(" + ", new List<string>(wifiNames).ToArray())
                    + (mismatch ? " · 有设备不同网段" : "") + (ambiguous ? " · 双网卡同网段" : "");
            string s = "Wi-Fi";
            if (_net.Ssid.Length > 0) s += " " + _net.Ssid;
            if (_net.Band.Length > 0) s += " " + _net.Band;
            if (_net.Signal.Length > 0) s += " · 信号 " + _net.Signal;
            if (mismatch) s += " · 有设备不同网段";
            if (ambiguous) s += " · 双网卡同网段";
            return s;
        }

        string BuildTotalSpeed()
        {
            double total = 0;
            foreach (DeviceRuntime d in _devices) if (d.SpeedBps > 0) total += d.SpeedBps;
            if (total <= 0) return "";
            return "传输 " + FormatSpeed(total);
        }

        string FormatSpeed(double bps)
        {
            if (bps >= 1024 * 1024) return (bps / 1024 / 1024).ToString("0.0") + " MB/s";
            if (bps >= 1024) return (bps / 1024).ToString("0") + " KB/s";
            return ((int)bps) + " B/s";
        }

        void UpdateSpeeds()
        {
            DateTime now = DateTime.UtcNow;
            List<string> exited = new List<string>();
            foreach (KeyValuePair<string, Process> kv in _procs)
            {
                Process p = kv.Value;
                if (p == null) continue;
                try
                {
                    if (p.HasExited)
                    {
                        _speedSamples.Remove(kv.Key);
                        DeviceRuntime gone = FindRuntime(kv.Key);
                        if (gone != null) { gone.SpeedBps = 0; gone.Proc = null; }
                        DeviceConfig c = FindCfg(kv.Key);
                        if (c != null && c.Enabled && c.Mirror && _cfg.StopMirrorOnWindowClose)
                        {
                            c.Enabled = false;
                            ConfigStore.Save(_cfg);
                            DeviceCard card;
                            if (_cards.TryGetValue(c.Key, out card)) card.RefreshState();
                            if (_diagram != null) _diagram.Invalidate();
                            SetStatus("投屏窗口已关闭，已结束投屏：" + c.Name, Ui.Dim);
                        }
                        exited.Add(kv.Key);
                        continue;
                    }
                    IO_COUNTERS io;
                    if (!GetProcessIoCounters(p.Handle, out io)) continue;
                    ulong total = io.ReadTransferCount + io.WriteTransferCount;
                    SpeedSample s;
                    if (_speedSamples.TryGetValue(kv.Key, out s) && s.At < now)
                    {
                        double sec = (now - s.At).TotalSeconds;
                        double bps = total >= s.Bytes ? (total - s.Bytes) / Math.Max(0.2, sec) : 0;
                        DeviceRuntime d = FindRuntime(kv.Key);
                        if (d != null) d.SpeedBps = bps;
                    }
                    _speedSamples[kv.Key] = new SpeedSample { Bytes = total, At = now };
                }
                catch { }
            }
            foreach (string k in exited) _procs.Remove(k);
            foreach (DeviceCard card in _cards.Values) card.Invalidate();
            if (_diagram != null)
            {
                _diagram.SpeedText = BuildTotalSpeed();
                _diagram.NetStatus = BuildNetworkSummary();
                _diagram.Invalidate();
            }
        }

        void RenamePc()
        {
            using (Form f = new Form())
            {
                f.Text = "重命名电脑";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(420, 140);

                TextBox t = new TextBox();
                t.Location = new Point(20, 40);
                t.Width = 380;
                t.Text = _cfg.PcName;
                t.BackColor = Color.FromArgb(34, 39, 49);
                t.ForeColor = Ui.Text;
                t.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(t);

                Button ok = Ui.MakeButton("保存", 80, 30);
                ok.Location = new Point(240, 90);
                ok.DialogResult = DialogResult.OK;
                f.Controls.Add(ok);
                Button cancel = Ui.MakeButton("取消", 80, 30);
                cancel.Location = new Point(328, 90);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(cancel);
                f.AcceptButton = ok;
                if (f.ShowDialog(DialogOwner) != DialogResult.OK) return;
                string n = t.Text.Trim();
                if (n.Length == 0) return;
                _cfg.PcName = n;
                ConfigStore.Save(_cfg);
                _diagram.PcName = n;
                _diagram.Invalidate();
            }
        }

        void RenameConfig(DeviceRuntime d, DeviceConfig c)
        {            using (Form f = new Form())
            {
                f.Text = "重命名设备";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(440, 150);

                Label l = new Label();
                l.Text = "设备名称";
                l.Location = new Point(20, 16);
                l.AutoSize = true;
                l.ForeColor = Ui.Dim;
                f.Controls.Add(l);

                TextBox t = new TextBox();
                t.Location = new Point(20, 40);
                t.Width = 400;
                t.Text = c.Name;
                t.BackColor = Color.FromArgb(34, 39, 49);
                t.ForeColor = Ui.Text;
                t.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(t);

                Button ok = Ui.MakeButton("保存", 80, 30);
                ok.Location = new Point(260, 96);
                ok.DialogResult = DialogResult.OK;
                f.Controls.Add(ok);
                Button cancel = Ui.MakeButton("取消", 80, 30);
                cancel.Location = new Point(348, 96);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(cancel);
                f.AcceptButton = ok;
                if (f.ShowDialog(DialogOwner) != DialogResult.OK) return;

                string n = t.Text.Trim();
                if (n.Length == 0) return;
                c.Name = n;
                ConfigStore.Save(_cfg);
                if (d != null)
                {
                    d.DisplayName = n;
                    DeviceCard card;
                    if (_cards.TryGetValue(c.Key, out card)) card.Invalidate();
                }
                _diagram.Invalidate();
                SetStatus("已重命名为：" + n, Ui.Accent);
            }
        }

        void DeviceDetails(DeviceRuntime d, DeviceConfig c)
        {
            if (d == null || c == null) return;
            using (Form f = new Form())
            {
                f.Text = "设备详细配置";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(540, 430);

                Label nameLabel = new Label();
                nameLabel.Text = "名称";
                nameLabel.Location = new Point(20, 18);
                nameLabel.AutoSize = true;
                nameLabel.ForeColor = Ui.Dim;
                f.Controls.Add(nameLabel);

                TextBox name = new TextBox();
                name.Location = new Point(20, 40);
                name.Width = 300;
                name.Text = c.Name;
                name.BackColor = Color.FromArgb(34, 39, 49);
                name.ForeColor = Ui.Text;
                name.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(name);

                Label model = new Label();
                model.Text = "型号：" + (string.IsNullOrEmpty(c.Model) ? c.Key : c.Model);
                model.Location = new Point(340, 42);
                model.AutoSize = true;
                model.ForeColor = Ui.Dim;
                f.Controls.Add(model);

                Label info = new Label();
                info.Text = "设备 IP：" + (d.Ip ?? "") + "    序列号：" + (d.Key ?? "")
                    + "\r\nUSB：" + (d.UsbSerial ?? "—") + "    TCP：" + (d.TcpSerial ?? "—");
                info.Location = new Point(20, 76);
                info.Size = new Size(500, 40);
                info.ForeColor = Ui.Dim;
                f.Controls.Add(info);

                Label modeLabel = new Label();
                modeLabel.Text = "连接方式";
                modeLabel.Location = new Point(20, 130);
                modeLabel.AutoSize = true;
                modeLabel.ForeColor = Ui.Dim;
                f.Controls.Add(modeLabel);

                ComboBox mode = Ui.DarkCombo(new string[] { "自动", "USB 直连", "adb tcpip 无线", "无线调试配对", "手动 IP" });
                mode.DropDownStyle = ComboBoxStyle.DropDownList;
                mode.Location = new Point(20, 152);
                mode.Width = 220;
                mode.BackColor = Ui.Card;
                mode.ForeColor = Ui.Text;
                mode.Items.Clear();
                mode.Items.AddRange(new object[] { "自动", "USB 直连", "adb tcpip 无线", "无线调试配对", "手动 IP" });
                string mt = string.IsNullOrEmpty(c.Transport) ? "auto" : c.Transport;
                mode.SelectedIndex = mt == "usb" ? 1 : (mt == "tcpip" ? 2 : (mt == "pair" || mt == "wifi" ? 3 : (mt == "manual" ? 4 : 0)));
                f.Controls.Add(mode);

                Label addrLabel = new Label();
                addrLabel.Text = "手动地址（可选，IP:端口）";
                addrLabel.Location = new Point(260, 130);
                addrLabel.AutoSize = true;
                addrLabel.ForeColor = Ui.Dim;
                f.Controls.Add(addrLabel);

                TextBox addr = new TextBox();
                addr.Location = new Point(260, 152);
                addr.Width = 260;
                addr.Text = c.Address;
                addr.BackColor = Color.FromArgb(34, 39, 49);
                addr.ForeColor = Ui.Text;
                addr.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(addr);

                Label volLabel = new Label();
                volLabel.Text = "音量（0–100）";
                volLabel.Location = new Point(20, 200);
                volLabel.AutoSize = true;
                volLabel.ForeColor = Ui.Dim;
                f.Controls.Add(volLabel);

                NumericUpDown vol = new NumericUpDown();
                vol.Location = new Point(20, 222);
                vol.Width = 90;
                vol.Minimum = 0;
                vol.Maximum = 100;
                vol.Value = (decimal)Math.Max(0, Math.Min(100, Math.Round(c.Volume * 100)));
                vol.BackColor = Ui.Card;
                vol.ForeColor = Ui.Text;
                f.Controls.Add(vol);

                Button connect = Ui.MakeButton("连接设置…", 120, 32);
                connect.Location = new Point(20, 280);
                connect.Click += delegate
                {
                    DeviceConfig cc = c;
                    PromptConnect(d, cc);
                };
                f.Controls.Add(connect);

                Button save = Ui.MakeButton("保存", 90, 32);
                save.Location = new Point(340, 360);
                save.BackColor = Ui.Accent;
                save.ForeColor = Color.White;
                save.Click += delegate
                {
                    string n = name.Text.Trim();
                    if (n.Length > 0) c.Name = n;
                    c.Address = addr.Text.Trim();
                    string[] modes = new string[] { "auto", "usb", "tcpip", "pair", "manual" };
                    c.Transport = modes[Math.Max(0, Math.Min(modes.Length - 1, mode.SelectedIndex))];
                    c.Volume = (double)vol.Value / 100.0;
                    ConfigStore.Save(_cfg);
                    ApplyVolume(c);
                    SyncCards();
                    _diagram.Invalidate();
                    f.Close();
                    SetStatus("已保存设备配置：" + c.Name, Ui.Accent);
                };
                f.Controls.Add(save);

                Button cancel = Ui.MakeButton("取消", 80, 32);
                cancel.Location = new Point(440, 360);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(cancel);
                f.AcceptButton = save;
                f.CancelButton = cancel;
                f.ShowDialog(DialogOwner);
            }
        }

        void RenameDevice(DeviceCard card)
        {
            if (card.Cfg == null) return;
            using (Form f = new Form())
            {
                f.Text = "重命名设备";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(380, 130);

                TextBox t = new TextBox();
                t.Text = card.Cfg.Name;
                t.Location = new Point(20, 30);
                t.Width = 340;
                t.BackColor = Color.FromArgb(34, 39, 49);
                t.ForeColor = Ui.Text;
                t.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(t);

                Button ok = Ui.MakeButton("确定", 80, 30);
                ok.DialogResult = DialogResult.OK;
                ok.Location = new Point(200, 80);
                f.Controls.Add(ok);

                Button cancel = Ui.MakeButton("取消", 80, 30);
                cancel.DialogResult = DialogResult.Cancel;
                cancel.Location = new Point(288, 80);
                f.Controls.Add(cancel);

                f.AcceptButton = ok;
                if (f.ShowDialog(DialogOwner) == DialogResult.OK)
                {
                    string n = t.Text.Trim();
                    if (n.Length > 0)
                    {
                        card.Cfg.Name = n;
                        ConfigStore.Save(_cfg);
                        card.Invalidate();
                        SetStatus("已重命名为：" + n, Ui.Accent);
                    }
                }
            }
        }

        void RemoveDevice(DeviceCard card)
        {
            if (card.Cfg == null) return;
            if (MessageBox.Show(this, "确定移除「" + card.Cfg.Name + "」吗？", "移除设备",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            StopDevice(card.Cfg.Key);
            _cfg.Devices.Remove(card.Cfg);
            ConfigStore.Save(_cfg);
            _cards.Remove(card.Cfg.Key);
            _list.Controls.Remove(card);
            card.Dispose();
            SetStatus("已移除设备", Ui.Dim);
        }

        async void AddDevice()
        {
            string addr = "";
            using (Form f = new Form())
            {
                f.Text = "添加设备";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(440, 160);

                Label l = new Label();
                l.Text = "设备地址（手机 IP:端口）";
                l.Location = new Point(20, 14);
                l.AutoSize = true;
                l.ForeColor = Ui.Dim;
                f.Controls.Add(l);

                TextBox t = new TextBox();
                t.Location = new Point(20, 40);
                t.Width = 400;
                t.BackColor = Color.FromArgb(34, 39, 49);
                t.ForeColor = Ui.Text;
                t.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(t);

                Label hint = new Label();
                hint.Text = "输入手机 IP:端口；端口可省略，默认 5555。已配对的设备也会自动出现。";
                hint.Location = new Point(20, 70);
                hint.AutoSize = true;
                hint.ForeColor = Ui.Dim;
                f.Controls.Add(hint);

                Button ok = Ui.MakeButton("连接", 80, 30);
                ok.DialogResult = DialogResult.OK;
                ok.Location = new Point(260, 110);
                f.Controls.Add(ok);

                Button cancel = Ui.MakeButton("取消", 80, 30);
                cancel.DialogResult = DialogResult.Cancel;
                cancel.Location = new Point(348, 110);
                f.Controls.Add(cancel);

                f.AcceptButton = ok;
                if (f.ShowDialog(DialogOwner) == DialogResult.OK) addr = t.Text.Trim();
            }

            if (addr.Length == 0) return;
            if (addr.IndexOf(':') < 0)
            {
                int portOnly;
                if (int.TryParse(addr, out portOnly))
                {
                    MessageBox.Show(this,
                        "只填端口无法连接。\r\n\r\n请填完整的 IP:端口，例如：\r\n172.19.0.1:36641\r\n或 192.168.1.23:5555",
                        "添加设备", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                addr += ":5555";
            }
            if (addr.StartsWith(":"))
            {
                MessageBox.Show(this, "地址缺少 IP，请填完整的 IP:端口。", "添加设备",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            BeginBusy("正在连接 " + addr + "…", Ui.Accent);
            string r;
            try
            {
                r = await Task.Run<string>(delegate { return Adb.Run("connect " + addr, 8000); });
            }
            catch (Exception ex)
            {
                r = ex.Message;
            }
            EndBusy();
            bool connected = r.IndexOf("connected", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             r.IndexOf("already", StringComparison.OrdinalIgnoreCase) >= 0;
            SetStatus("连接 " + addr + "：" + r.Trim(), connected ? Ui.Accent : Ui.Warn);
            if (connected)
            {
                EnsureManualConfig(addr);
                RefreshNow();
            }
        }

        void EnsureManualConfig(string addr)
        {
            foreach (DeviceConfig c in _cfg.Devices)
            {
                if (string.Equals(c.Address, addr, StringComparison.OrdinalIgnoreCase)) return;
            }
            foreach (DeviceRuntime d in _devices)
            {
                if ((!string.IsNullOrEmpty(d.TcpSerial) &&
                     string.Equals(d.TcpSerial, addr, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(d.Ip) &&
                     string.Equals(d.Ip, addr, StringComparison.OrdinalIgnoreCase)))
                {
                    DeviceConfig existing = FindCfg(d);
                    if (existing != null)
                    {
                        existing.Address = addr;
                        ConfigStore.Save(_cfg);
                        return;
                    }
                }
            }
            DeviceConfig nc = new DeviceConfig();
            nc.Key = "manual:" + addr;
            nc.Model = "";
            nc.Name = "手动设备 " + addr;
            nc.Address = addr;
            nc.Transport = "manual";
            _cfg.Devices.Add(nc);
            ConfigStore.Save(_cfg);
            DeviceScanner.Boot("manual-add " + addr);
        }

        void TrySavedConnections(List<DeviceConfig> list)
        {
            HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DeviceConfig c in list)
            {
                if (string.IsNullOrEmpty(c.Address)) continue;
                if (c.Address.IndexOf(':') < 0) continue;
                if (!done.Add(c.Address)) continue;
                try
                {
                    string r = Adb.Run("connect " + c.Address, 3000);
                    DeviceScanner.Boot("saved-connect " + c.Address + " -> " + r.Trim());
                }
                catch { }
            }
        }

        OptionRow MakeRow(string title, string desc, string info, bool enabled, bool recommended)
        {
            OptionRow r = new OptionRow();
            r.Title = title;
            r.Desc = desc;
            r.InfoText = info;
            r.EnabledOption = enabled;
            r.Recommended = recommended;
            return r;
        }

        async void PromptConnect(DeviceRuntime d, DeviceConfig c)
        {
            if (d == null || c == null) return;
            bool hasUsb = !string.IsNullOrEmpty(d.UsbSerial);
            bool hasTcp = !string.IsNullOrEmpty(d.TcpSerial);

            string infoAuto = "自动模式的顺序：\r\n\r\n1. 有 USB 且已授权 → USB 直连\r\n2. 没有 USB → 使用已建立的 Wi-Fi ADB 连接（无线调试 / mDNS / 手动连接）\r\n3. 都没有 → 先点「刷新」，或用下面的方式连一次\r\n\r\n自动模式不会修改手机设置。";
            string infoTcpip = "adb tcpip 的原理：\r\n\r\n通过 USB 让手机里的 adbd 重新监听 5555 端口，之后电脑在同一局域网内直接 adb connect 手机IP:5555。不需要数据线，也不需要配对码。\r\n\r\n适合 Wi-Fi 已通、但没有无线调试，或手机开热点（热点下无线调试可能被系统禁用）的场景。\r\n\r\n注意：手机重启后 5555 会关闭，需要再插一次 USB 执行一次。";
            string infoPair = "无线调试配对的原理：\r\n\r\nAndroid 11+ 自带功能。手机和电脑在同一 Wi-Fi 下，用 6 位配对码建立 TLS 连接，端口随机。\r\n\r\n需要两个地址：\r\n· 配对地址：手机「无线调试 → 使用配对码配对设备」里显示\r\n· 连接地址：无线调试主界面的「IP 地址和端口」\r\n\r\n不需要数据线；手机开热点时该功能可能被禁用，此时用 adb tcpip 或手动 IP。";
            string infoUsb = "USB 直连的原理：\r\n\r\nscrcpy 直接通过 USB 上的 adb 通道传输音视频，不经过 Wi-Fi。\r\n\r\n优点：延迟最低、最稳定，不受网络干扰。\r\n缺点：数据线必须一直插着。";
            string infoManual = "手动 IP:端口的用途：\r\n\r\n当 mDNS 被路由器屏蔽、无线调试不自动出现，或你已知手机地址时，直接执行 adb connect。\r\n\r\n端口来源：\r\n· adb tcpip 通常是 5555\r\n· 无线调试是系统显示的随机端口\r\n\r\n连过一次后，可把连接方式设为「自动」或「手动」，以后启动会自动复用。";

            OptionRow rAuto = MakeRow("自动选择",
                "USB 优先；没有 USB 时使用已建立的 Wi-Fi/无线调试",
                infoAuto, true, !d.IsHotspotHost);
            OptionRow rTcp = MakeRow("adb tcpip 无线",
                hasUsb ? "借 USB 切一次，之后可拔线" : "需要先插 USB 才能切换",
                infoTcpip, hasUsb || hasTcp, d.IsHotspotHost && hasUsb);
            OptionRow rPair = MakeRow("无线调试配对",
                hasTcp ? "已配对，直接走 Wi-Fi" : "输入配对码，建立 Wi-Fi 连接",
                infoPair, true, hasTcp && !d.IsHotspotHost);
            OptionRow rUsb = MakeRow("USB 直连",
                hasUsb ? "线不能拔，最稳定、延迟最低" : "需要插 USB 线",
                infoUsb, hasUsb, false);
            OptionRow rManual = MakeRow("手动 IP:端口",
                "已知手机地址；适合 mDNS 被路由器屏蔽",
                infoManual, true, false);

            int mode = 0;
            string t = c.Transport == null ? "auto" : c.Transport;
            if (t == "usb") mode = 3;
            else if (t == "pair" || t == "wifi") mode = 2;
            else if (t == "tcpip") mode = 1;
            else if (t == "manual") mode = 4;
            else mode = 0;

            bool ok = false;
            string manual = c.Address == null ? "" : c.Address;
            using (Form f = new Form())
            {
                f.Text = "连接方式";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(540, 560);

                Label title = new Label();
                title.Text = "选择连接方式：" + c.Name;
                title.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
                title.Location = new Point(20, 14);
                title.AutoSize = true;
                f.Controls.Add(title);

                string cur = hasUsb && hasTcp ? "USB + Wi-Fi" : (hasUsb ? "USB 数据线" : (hasTcp ? "无线 ADB" : "尚未连接"));
                NetIface dni = _net.BestFor(d.Ip);
                string network = dni != null
                    ? (dni.Ssid.Length > 0
                        ? "电脑 Wi-Fi：" + dni.Ssid + " · 本机 " + dni.LocalIp
                        : "电脑网络：" + dni.LocalIp + "（" + dni.Name + "）")
                    : "电脑网络：未检测到";
                string devIp = d.Ip != null && d.Ip.Length > 0 ? d.Ip : "未获取";
                Label sub = new Label();
                sub.Text = "当前：" + cur + "    ·    设备 IP：" + devIp + "    ·    " + network;
                sub.Location = new Point(20, 46);
                sub.Size = new Size(500, 24);
                sub.AutoSize = false;
                sub.AutoEllipsis = true;
                sub.ForeColor = Ui.Dim;
                f.Controls.Add(sub);

                OptionRow[] rows = new OptionRow[] { rAuto, rTcp, rPair, rUsb, rManual };
                for (int i = 0; i < rows.Length; i++)
                {
                    rows[i].Location = new Point(20, 78 + i * 68);
                    rows[i].Width = 500;
                    rows[i].Tag = i;
                    f.Controls.Add(rows[i]);
                }

                Label ml = new Label();
                ml.Text = "手动地址（选「手动 IP:端口」时使用）";
                ml.Location = new Point(20, 422);
                ml.AutoSize = true;
                ml.ForeColor = Ui.Dim;
                f.Controls.Add(ml);

                TextBox mb = new TextBox();
                mb.Location = new Point(20, 444);
                mb.Width = 400;
                mb.Text = manual;
                mb.BackColor = Color.FromArgb(34, 39, 49);
                mb.ForeColor = Ui.Text;
                mb.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(mb);

                Label mh = new Label();
                mh.Text = "提示：无线调试的配对端口和连接端口通常不同，两个都要填。";
                mh.Location = new Point(20, 470);
                mh.AutoSize = true;
                mh.ForeColor = Ui.Dim;
                f.Controls.Add(mh);

                EventHandler pick = delegate(object sender, EventArgs args)
                {
                    OptionRow r = (OptionRow)sender;
                    mode = (int)r.Tag;
                    foreach (OptionRow x in rows)
                    {
                        x.Selected = (x == r);
                        x.Invalidate();
                    }
                };
                foreach (OptionRow x in rows)
                {
                    x.Picked += pick;
                    x.InfoClicked += delegate(object sender, EventArgs args)
                    {
                        MessageBox.Show(f, ((OptionRow)sender).InfoText, "原理说明",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    };
                }
                foreach (OptionRow x in rows) x.Selected = ((int)x.Tag == mode);

                Button okBtn = Ui.MakeButton("确定", 90, 32);
                okBtn.Location = new Point(430, 500);
                okBtn.Click += delegate { ok = true; manual = mb.Text.Trim(); f.Close(); };
                f.Controls.Add(okBtn);

                Button cancelBtn = Ui.MakeButton("取消", 80, 32);
                cancelBtn.Location = new Point(340, 500);
                cancelBtn.Click += delegate { f.Close(); };
                f.Controls.Add(cancelBtn);
                f.AcceptButton = okBtn;

                f.ShowDialog(DialogOwner);
            }

            if (!ok) return;
            c.Confirmed = true;
            manual = manual.Trim();

            if (mode == 0)
            {
                c.Transport = "auto";
                c.Address = manual;
                ConfigStore.Save(_cfg);
                SetStatus("自动连接：USB 优先，其次已建立的 Wi-Fi；点刷新重试", Ui.Accent);
                RefreshNow();
            }
            else if (mode == 1)
            {
                c.Transport = "tcpip";
                c.Address = manual;
                ConfigStore.Save(_cfg);
                if (!hasTcp)
                {
                    MakeWireless(d);
                }
                else
                {
                    SetStatus("已选择 adb tcpip 无线：" + c.Name, Ui.Accent);
                    RefreshNow();
                }
            }
            else if (mode == 2)
            {
                c.Transport = "pair";
                c.Address = manual;
                ConfigStore.Save(_cfg);
                await PairWireless(c);
            }
            else if (mode == 3)
            {
                c.Transport = "usb";
                ConfigStore.Save(_cfg);
                SetStatus("已选择 USB 直连：" + c.Name, Ui.Accent);
                RefreshNow();
            }
            else
            {
                if (manual.Length == 0)
                {
                    MessageBox.Show(this, "请填写手机 IP:端口，例如 adb tcpip 的 5555 端口。", "连接方式",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                c.Transport = "manual";
                c.Address = manual;
                ConfigStore.Save(_cfg);
                await ConnectManual(c, manual);
            }
        }

        async Task PairWireless(DeviceConfig c)
        {
            string pairAddr = c.Address == null ? "" : c.Address;
            string code = "";
            string connectAddr = "";
            using (Form f = new Form())
            {
                f.Text = "无线调试配对";
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = Ui.PanelBg;
                f.ForeColor = Ui.Text;
                f.ClientSize = new Size(540, 300);

                Label l1 = new Label();
                l1.Text = "配对地址（无线调试 → 使用配对码配对设备）";
                l1.Location = new Point(20, 16);
                l1.AutoSize = true;
                l1.ForeColor = Ui.Dim;
                f.Controls.Add(l1);

                TextBox t1 = new TextBox();
                t1.Location = new Point(20, 40);
                t1.Width = 480;
                t1.Text = pairAddr;
                t1.BackColor = Color.FromArgb(34, 39, 49);
                t1.ForeColor = Ui.Text;
                f.Controls.Add(t1);

                Label l2 = new Label();
                l2.Text = "6 位配对码";
                l2.Location = new Point(20, 78);
                l2.AutoSize = true;
                l2.ForeColor = Ui.Dim;
                f.Controls.Add(l2);

                TextBox t2 = new TextBox();
                t2.Location = new Point(20, 102);
                t2.Width = 180;
                t2.BackColor = Color.FromArgb(34, 39, 49);
                t2.ForeColor = Ui.Text;
                f.Controls.Add(t2);

                Label l3 = new Label();
                l3.Text = "连接地址（无线调试主界面的 IP:端口，可留空）";
                l3.Location = new Point(20, 140);
                l3.AutoSize = true;
                l3.ForeColor = Ui.Dim;
                f.Controls.Add(l3);

                TextBox t3 = new TextBox();
                t3.Location = new Point(20, 164);
                t3.Width = 480;
                t3.Text = "";
                t3.BackColor = Color.FromArgb(34, 39, 49);
                t3.ForeColor = Ui.Text;
                f.Controls.Add(t3);

                Label hint = new Label();
                hint.Text = "配对成功后，AudioHub 会尝试连接上面的连接地址；留空则等待 mDNS 自动发现。";
                hint.Location = new Point(20, 198);
                hint.AutoSize = true;
                hint.ForeColor = Ui.Dim;
                f.Controls.Add(hint);

                bool ok = false;
                Button okBtn = Ui.MakeButton("开始配对", 100, 32);
                okBtn.Location = new Point(400, 240);
                okBtn.Click += delegate
                {
                    pairAddr = t1.Text.Trim();
                    code = t2.Text.Trim();
                    connectAddr = t3.Text.Trim();
                    ok = true;
                    f.Close();
                };
                f.Controls.Add(okBtn);

                Button cancel = Ui.MakeButton("取消", 80, 32);
                cancel.Location = new Point(310, 240);
                cancel.Click += delegate { f.Close(); };
                f.Controls.Add(cancel);
                f.AcceptButton = okBtn;
                f.ShowDialog(DialogOwner);
                if (!ok) return;
            }

            if (pairAddr.Length == 0 || code.Length == 0)
            {
                MessageBox.Show(this, "请填写配对地址和 6 位配对码。", "无线调试配对",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            BeginBusy("正在无线配对…", Ui.Accent);
            try
            {
                string r = await Task.Run<string>(delegate { return Adb.Run("pair " + pairAddr + " " + code, 12000); });
                bool paired = r.IndexOf("Successfully paired", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              r.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0;
                string cr = "";
                if (paired && connectAddr.Length > 0)
                {
                    cr = await Task.Run<string>(delegate { return Adb.Run("connect " + connectAddr, 8000); });
                    c.Address = connectAddr;
                }
                if (paired)
                {
                    c.Transport = "pair";
                    ConfigStore.Save(_cfg);
                }
                SetStatus(paired
                    ? "配对成功" + (connectAddr.Length > 0 ? "；连接：" + cr.Trim() : "；请刷新或填写连接地址")
                    : "配对失败：" + r.Trim(), paired ? Ui.Accent : Ui.Warn);
            }
            catch (Exception ex)
            {
                SetStatus("配对失败：" + ex.Message, Ui.Err);
            }
            finally
            {
                EndBusy();
            }
            RefreshNow();
        }

        async Task ConnectManual(DeviceConfig c, string addr)
        {
            BeginBusy("正在连接 " + addr + "…", Ui.Accent);
            try
            {
                string r = await Task.Run<string>(delegate { return Adb.Run("connect " + addr, 8000); });
                SetStatus("连接 " + addr + "：" + r.Trim(), Ui.Accent);
            }
            catch (Exception ex)
            {
                SetStatus("连接失败：" + ex.Message, Ui.Err);
            }
            finally
            {
                EndBusy();
            }
            RefreshNow();
        }


        void MakeWireless(DeviceRuntime d)
        {
            if (d == null || string.IsNullOrEmpty(d.UsbSerial) || string.IsNullOrEmpty(d.Ip))
            {
                SetStatus("没有可用的 USB 连接，无法切换无线", Ui.Warn);
                return;
            }
            string usb = d.UsbSerial;
            string ip = d.Ip;
            DeviceConfig cfg = FindCfg(d);
            string cardKey = cfg != null ? cfg.Key : d.Key;
            DeviceCard card;
            _cards.TryGetValue(cardKey, out card);
            if (card != null) card.SetBusy("切换无线中…", 20000);
            BeginBusy("正在切换为无线…（约 5 秒）", Ui.Warn);
            Task.Run(delegate
            {
                string r;
                try
                {
                    Adb.Run("-s " + usb + " tcpip 5555", 8000);
                    System.Threading.Thread.Sleep(2500);
                    r = Adb.Run("connect " + ip + ":5555", 8000);
                }
                catch (Exception ex)
                {
                    r = ex.Message;
                }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (cfg != null)
                        {
                            cfg.Address = ip + ":5555";
                            cfg.Transport = "tcpip";
                            ConfigStore.Save(_cfg);
                        }
                        if (card != null) card.ClearBusy();
                        EndBusy();
                        SetStatus("无线连接：" + r.Trim(), Ui.Accent);
                        RefreshNow();
                    }));
                }
                catch { }
            });
        }
        async void SetAll(bool on)
        {
            BeginBusy(on ? "正在开启全部通道…" : "正在关闭全部通道…", Ui.Dim);
            await Task.Yield();
            try
            {
                foreach (DeviceConfig c in _cfg.Devices) c.Enabled = on;
                ConfigStore.Save(_cfg);
                if (!on)
                {
                    List<string> keys = new List<string>(_procs.Keys);
                    foreach (string k in keys) StopDevice(k);
                }

                foreach (DeviceRuntime d in _devices)
                {
                    DeviceConfig c = FindCfg(d);
                    if (c != null && c.Enabled) EnsureStarted(d, c);
                }
                foreach (DeviceCard card in _cards.Values) card.RefreshState();
            }
            finally
            {
                EndBusy();
            }
            SetStatus(on ? "已全部开启" : "已全部关闭", on ? Ui.Accent : Ui.Dim);
        }
    }
}
