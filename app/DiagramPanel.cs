using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AudioHub
{
    /// <summary>
    /// 动态设备拓扑：默认只有电脑和音频输出；手机/平板连接后才加入。
    /// 节点可拖动；设备名称后的 ✎ 改名，型号后的 ⚙ 打开详细配置。
    /// </summary>
    public class DiagramPanel : Panel
    {
        public List<DeviceRuntime> Devices = new List<DeviceRuntime>();
        public NetInfo Network;
        public bool HotspotMode;
        public string NetStatus = "";
        public string SpeedText = "";
        public string AudioOutputName = "Windows 默认输出";
        public string AudioOutputSub = "Windows 默认输出";
        public string PcName = "电脑";

        public event Action<DeviceRuntime> RenameRequested;
        public event Action<DeviceRuntime> SettingsRequested;
        public event Action<DeviceRuntime> DeviceActivated;
        public event Action AudioSettingsRequested;
        public event Action PcRenameRequested;
        public event Action PcSettingsRequested;

        const int NW = 196;
        const int NH = 58;
        const string PcKey = "__pc";
        const string OutKey = "__out";

        readonly Dictionary<string, Point> _pos = new Dictionary<string, Point>();
        readonly Dictionary<string, Rectangle> _renameHits = new Dictionary<string, Rectangle>();
        readonly Dictionary<string, Rectangle> _settingsHits = new Dictionary<string, Rectangle>();
        readonly Dictionary<string, Rectangle> _nodeHits = new Dictionary<string, Rectangle>();

        string _dragKey;
        Point _dragOffset;
        bool _moved;

        public DiagramPanel()
        {
            BackColor = Ui.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        DeviceRuntime FindDevice(string key)
        {
            foreach (DeviceRuntime d in Devices) if (d.Key == key) return d;
            return null;
        }

        Rectangle RectOf(string key)
        {
            Point p;
            if (!_pos.TryGetValue(key, out p)) p = new Point(18, 16);
            return new Rectangle(p, new Size(NW, NH));
        }

        void EnsurePositions()
        {
            if (Width < 240 || Height < 120) return;
            if (!_pos.ContainsKey(PcKey))
                _pos[PcKey] = new Point(Math.Max(230, Width / 2 - 210), Math.Max(12, (Height - NH) / 2));
            if (!_pos.ContainsKey(OutKey))
                _pos[OutKey] = new Point(Math.Max(280, Width - NW - 18), Math.Max(12, (Height - NH) / 2));

            int i = 0;
            foreach (DeviceRuntime d in Devices)
            {
                string key = d.Key;
                if (!_pos.ContainsKey(key))
                    _pos[key] = new Point(18, 16 + i * 66);
                i++;
            }
            ClampAll();
        }

        void ClampAll()
        {
            foreach (string key in new List<string>(_pos.Keys))
                _pos[key] = ClampPoint(_pos[key]);
        }

        Point ClampPoint(Point p)
        {
            return new Point(
                Math.Max(4, Math.Min(Math.Max(4, Width - NW - 4), p.X)),
                Math.Max(4, Math.Min(Math.Max(4, Height - NH - 4), p.Y)));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width < 240 || Height < 120) return;
            EnsurePositions();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            foreach (KeyValuePair<string, Rectangle> kv in _renameHits)
            {
                if (!kv.Value.Contains(e.Location)) continue;
                if (kv.Key == OutKey) { if (AudioSettingsRequested != null) AudioSettingsRequested(); }
                else if (kv.Key == PcKey) { if (PcRenameRequested != null) PcRenameRequested(); }
                else
                {
                    DeviceRuntime d = FindDevice(kv.Key);
                    if (d != null && RenameRequested != null) RenameRequested(d);
                }
                return;
            }
            foreach (KeyValuePair<string, Rectangle> kv in _settingsHits)
            {
                if (!kv.Value.Contains(e.Location)) continue;
                if (kv.Key == OutKey) { if (AudioSettingsRequested != null) AudioSettingsRequested(); }
                else if (kv.Key == PcKey) { if (PcSettingsRequested != null) PcSettingsRequested(); }
                else
                {
                    DeviceRuntime d = FindDevice(kv.Key);
                    if (d != null && SettingsRequested != null) SettingsRequested(d);
                }
                return;
            }
            foreach (KeyValuePair<string, Rectangle> kv in _nodeHits)
            {
                if (!kv.Value.Contains(e.Location)) continue;
                _dragKey = kv.Key;
                _dragOffset = new Point(e.X - kv.Value.X, e.Y - kv.Value.Y);
                _moved = false;
                Capture = true;
                Cursor = Cursors.SizeAll;
                return;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragKey != null)
            {
                _pos[_dragKey] = ClampPoint(new Point(e.X - _dragOffset.X, e.Y - _dragOffset.Y));
                _moved = true;
                Invalidate();
                return;
            }
            Cursor = HitIcon(e.Location) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        bool HitIcon(Point p)
        {
            foreach (Rectangle r in _renameHits.Values) if (r.Contains(p)) return true;
            foreach (Rectangle r in _settingsHits.Values) if (r.Contains(p)) return true;
            return false;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragKey != null)
            {
                string key = _dragKey;
                bool moved = _moved;
                _dragKey = null;
                _moved = false;
                Capture = false;
                Cursor = Cursors.Default;
                if (!moved)
                {
                    if (key == OutKey)
                    {
                        if (AudioSettingsRequested != null) AudioSettingsRequested();
                    }
                    else if (key == PcKey)
                    {
                        if (PcSettingsRequested != null) PcSettingsRequested();
                    }
                    else
                    {
                        DeviceRuntime d = FindDevice(key);
                        if (d != null && DeviceActivated != null) DeviceActivated(d);
                    }
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Ui.Bg)) g.FillRectangle(b, 0, 0, Width, Height);
            EnsurePositions();
            _renameHits.Clear();
            _settingsHits.Clear();
            _nodeHits.Clear();

            Rectangle pc = RectOf(PcKey);
            Rectangle output = RectOf(OutKey);
            foreach (DeviceRuntime d in Devices)
            {
                Rectangle dr = RectOf(d.Key);
                string label = d.Transport == "usb" ? "USB" : (d.IsHotspotHost ? "热点" : "Wi-Fi");
                Edge(g, dr, pc, label, true);
            }
            Edge(g, pc, output, "2.4G", true);

            foreach (DeviceRuntime d in Devices)
            {
                string name = !string.IsNullOrEmpty(d.DisplayName) ? d.DisplayName
                    : (!string.IsNullOrEmpty(d.Market) ? d.Market : d.Model);
                string model = !string.IsNullOrEmpty(d.ModelName) ? d.ModelName : d.Model;
                Node(g, RectOf(d.Key), d.Emoji, name, "型号 " + model, null, d.Key, true, true);
            }

            Node(g, pc, "🖥", PcName, string.IsNullOrEmpty(Network == null ? "" : Network.LocalIp) ? "本机" : Network.LocalIp,
                null, PcKey, true, true);
            Node(g, output, "🎧", AudioOutputName, AudioOutputSub, null, OutKey, true, true);

            using (Font f = new Font("Microsoft YaHei UI", 8f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
            {
                string hint = Devices.Count == 0
                    ? "默认：电脑 → 音频输出。连接手机/平板后自动加入设备区。"
                    : (HotspotMode ? "自动连线 · 手机热点模式 · 拖动节点可调整布局 · 点击节点配置"
                                   : "自动连线 · 拖动节点可调整布局 · 点击节点配置");
                g.DrawString(hint, f, b, 18, Height - 22);
            }

            string info = NetStatus;
            if (!string.IsNullOrEmpty(SpeedText))
                info = (info.Length > 0 ? info + " · " : "") + SpeedText;
            if (info.Length > 0)
            {
                using (Font f = new Font("Microsoft YaHei UI", 8f))
                using (SolidBrush b = new SolidBrush(Ui.Accent))
                {
                    float tw = g.MeasureString(info, f).Width;
                    g.DrawString(info, f, b, Width - 20 - tw, Height - 22);
                }
            }
        }

        void Edge(Graphics g, Rectangle from, Rectangle to, string label, bool active)
        {
            int sx = from.Right;
            int sy = from.Top + from.Height / 2;
            int ex = to.Left;
            int ey = to.Top + to.Height / 2;
            Color c = active ? Ui.Accent : Ui.Dim;
            using (Pen p = new Pen(c, 1.5f))
            {
                p.EndCap = LineCap.ArrowAnchor;
                g.DrawLine(p, sx, sy, ex, ey);
            }
            if (!string.IsNullOrEmpty(label))
            {
                float mx = (sx + ex) / 2f;
                float my = (sy + ey) / 2f - 14;
                using (Font f = new Font("Microsoft YaHei UI", 8f))
                using (SolidBrush b = new SolidBrush(Ui.Dim))
                    g.DrawString(label, f, b, mx - 12, my);
            }
        }

        void Node(Graphics g, Rectangle r, string emoji, string name, string sub,
                  string unused, string key, bool canRename, bool canSettings)
        {
            Ui.Shadow(g, r, 16);
            using (GraphicsPath p = Ui.Round(r, 16))
            using (SolidBrush b = new SolidBrush(Ui.Card)) g.FillPath(b, p);
            using (GraphicsPath p = Ui.Round(r, 16))
            using (Pen pen = new Pen(Ui.Accent, 1.2f)) g.DrawPath(pen, p);

            using (SolidBrush b = new SolidBrush(Ui.AccentSoft))
                g.FillEllipse(b, r.X + 12, r.Y + 15, 30, 30);
            using (Font f = new Font("Segoe UI Emoji", 13f))
            using (SolidBrush b = new SolidBrush(Ui.Text))
                g.DrawString(emoji, f, b, r.X + 17, r.Y + 20);

            int tx = r.X + 50;
            int ty = r.Y + 7;
            using (Font f = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Ui.Text))
            {
                g.DrawString(name, f, b, tx, ty);
                float nw = g.MeasureString(name, f).Width;
                if (canRename)
                {
                    Rectangle rr = new Rectangle(tx + (int)nw + 4, ty, 21, 21);
                    using (Font rf = new Font("Segoe UI", 10.5f))
                    using (SolidBrush rb = new SolidBrush(Ui.Accent))
                        g.DrawString("✎", rf, rb, rr.X + 2, rr.Y - 1);
                    _renameHits[key] = rr;
                }
            }

            using (Font f = new Font("Microsoft YaHei UI", 8f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
            {
                g.DrawString(sub, f, b, tx, r.Y + 29);
                float sw = g.MeasureString(sub, f).Width;
                if (canSettings)
                {
                    Rectangle sr = new Rectangle(tx + (int)sw + 4, r.Y + 26, 21, 21);
                    using (Font sf = new Font("Segoe UI", 10.5f))
                    using (SolidBrush sb = new SolidBrush(Ui.Accent))
                        g.DrawString("⚙", sf, sb, sr.X + 1, sr.Y - 1);
                    _settingsHits[key] = sr;
                }
            }

            using (Pen p = new Pen(Ui.Dim, 1.2f))
            {
                g.DrawLine(p, r.Right - 20, r.Y + 22, r.Right - 14, r.Y + 22);
                g.DrawLine(p, r.Right - 20, r.Y + 26, r.Right - 14, r.Y + 26);
                g.DrawLine(p, r.Right - 20, r.Y + 30, r.Right - 14, r.Y + 30);
            }
            _nodeHits[key] = r;
        }
    }
}
