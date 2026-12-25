using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AudioHub
{
    public class MiniDevice
    {
        public string Key;
        public string Name;
        public string Emoji;
        public string Transport;
        public bool Running;
        public bool Enabled;
        public bool Busy;
        public double Volume;
    }

    public class PinButton : Control
    {
        public bool Pinned;
        public event EventHandler PinnedChanged;

        public PinButton()
        {
            Size = new Size(30, 30);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnClick(EventArgs e)
        {
            Pinned = !Pinned;
            Invalidate();
            if (PinnedChanged != null) PinnedChanged(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = Pinned ? Ui.Accent : Color.FromArgb(200, 208, 222);
            Rectangle head = new Rectangle(10, 5, 10, 10);
            if (Pinned)
            {
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.FillEllipse(b, head);
                    g.FillPolygon(b, new Point[] {
                        new Point(13, 15), new Point(17, 15), new Point(16, 23), new Point(14, 23)
                    });
                }
            }
            else
            {
                using (Pen p = new Pen(c, 1.7f))
                {
                    g.DrawEllipse(p, head);
                    g.DrawLine(p, 15, 15, 15, 22);
                    g.DrawLine(p, 11, 24, 19, 24);
                }
                using (SolidBrush b = new SolidBrush(c))
                    g.FillEllipse(b, 13, 11, 4, 4);
            }
        }
    }

    public class MiniForm : Form
    {
        MainForm _main;
        Panel _header;
        Panel _body;
        Panel _footer;
        FlatSlider _opacity;
        Label _lblOpacity;
        Timer _timer;
        string _sig = "";
        bool _pinned = true;
        bool _dragging;
        Point _drag;
        ToolTip _tip;
        Button _settingsBtn;
        Timer _leaveTimer;
        bool _compact;
        Color _accent;
        Rectangle _pinRect;

        [StructLayout(LayoutKind.Sequential)]
        struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("user32.dll")]
        static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        Dictionary<string, ToggleSwitch> _sw = new Dictionary<string, ToggleSwitch>();
        Dictionary<string, FlatSlider> _sl = new Dictionary<string, FlatSlider>();
        Dictionary<string, Label> _lbl = new Dictionary<string, Label>();
        Dictionary<string, LoadingSpinner> _spin = new Dictionary<string, LoadingSpinner>();
        Dictionary<string, MiniDevice> _data = new Dictionary<string, MiniDevice>();
        Dictionary<string, Panel> _rowsMap = new Dictionary<string, Panel>();

        public MiniForm(MainForm main)
        {
            _main = main;
            _pinned = true;
            _accent = ResolveAccent();
            Text = "音频控制台";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(360, 300);
            BackColor = Color.Black;
            Opacity = Math.Max(0.2, Math.Min(1.0, _main.Config.MiniOverallOpacity));

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 28, wa.Top + 90);

            BuildUi();

            _leaveTimer = new Timer();
            _leaveTimer.Interval = 700;
            _leaveTimer.Tick += delegate
            {
                _leaveTimer.Stop();
                if (!_pinned || !_main.Config.MiniPinCollapse) return;
                if (!Bounds.Contains(Cursor.Position)) SetCompact(true);
            };
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.Oemcomma) OpenSettings();
            };

            _timer = new Timer();
            _timer.Interval = 1500;
            _timer.Tick += delegate { RefreshState(); };
            _timer.Start();

            RefreshState();
        }

        void OpenSettings()
        {
            try
            {
                using (MiniSettingsForm f = new MiniSettingsForm(_main, this))
                    f.ShowDialog(this);
            }
            catch (Exception ex)
            {
                try { System.IO.File.AppendAllText(System.IO.Path.Combine(AppPaths.BaseDir, "mini-settings-error.txt"), ex.ToString()); } catch { }
            }
        }

        Color ResolveAccent()
        {
            string v = _main.Config.MiniThemeMode == "custom" ? _main.Config.MiniAccent : _main.Config.Accent;
            if (string.IsNullOrEmpty(v)) return Ui.Accent;
            if (v.StartsWith("#", StringComparison.Ordinal))
            {
                try { return ColorTranslator.FromHtml(v); } catch { return Ui.Accent; }
            }
            switch (v.ToLowerInvariant())
            {
                case "green": return Color.FromArgb(47, 191, 143);
                case "purple": return Color.FromArgb(155, 123, 255);
                case "orange": return Color.FromArgb(240, 154, 62);
                case "red": return Color.FromArgb(242, 109, 109);
                default: return Ui.Accent;
            }
        }

        static Color Mix(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public void ApplySettings()
        {
            _accent = ResolveAccent();
            Opacity = Math.Max(0.2, Math.Min(1.0, _main.Config.MiniOverallOpacity));
            ApplyAcrylic();
            if (!_main.Config.MiniPinCollapse) SetCompact(false);
            Invalidate(true);
            foreach (Panel row in _rowsMap.Values) row.Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyAcrylic();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyAcrylic();
        }

        void ApplyAcrylic()
        {
            if (!IsHandleCreated) return;
            try
            {
                double a = Math.Max(0.02, Math.Min(1.0, _main.Config.MiniBackgroundOpacity));
                int alpha = (int)Math.Round(a * 255);
                Color tint = Mix(Color.Black, _accent, 0.18);
                int gradient = (alpha << 24) | (tint.B << 16) | (tint.G << 8) | tint.R;
                AccentPolicy policy = new AccentPolicy();
                policy.AccentState = 4; // ACCENT_ENABLE_ACRYLICBLURBEHIND
                policy.AccentFlags = 2;
                policy.GradientColor = gradient;
                int size = Marshal.SizeOf(policy);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                Marshal.StructureToPtr(policy, ptr, false);
                WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                data.Attribute = 19; // WCA_ACCENT_POLICY
                data.Data = ptr;
                data.SizeOfData = size;
                SetWindowCompositionAttribute(Handle, ref data);
                Marshal.FreeHGlobal(ptr);
            }
            catch { }
        }

        void BuildUi()
        {
            _header = new Panel();
            _header.Dock = DockStyle.Top;
            _header.Height = 44;
            _header.BackColor = Color.Transparent;
            _header.Paint += HeaderPaint;
            _header.MouseDown += delegate(object s, MouseEventArgs e) { _dragging = true; _drag = e.Location; };
            _header.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_dragging) Location = new Point(Location.X + e.X - _drag.X, Location.Y + e.Y - _drag.Y);
            };
            _header.MouseUp += delegate { _dragging = false; };
            _header.MouseEnter += delegate { _leaveTimer.Stop(); };
            _header.MouseLeave += delegate { if (_pinned) _leaveTimer.Start(); };
            Controls.Add(_header);

            Button close = new Button();
            close.Text = "✕";
            close.FlatStyle = FlatStyle.Flat;
            close.FlatAppearance.BorderSize = 0;
            close.BackColor = Color.Transparent;
            close.ForeColor = Color.FromArgb(210, 214, 224);
            close.Font = new Font("Microsoft YaHei UI", 10f);
            close.Size = new Size(34, 28);
            close.Location = new Point(Width - 36, 7);
            close.Click += delegate { Close(); };
            close.TabStop = false;
            _header.Controls.Add(close);

            _settingsBtn = new Button();
            _settingsBtn.Text = "⚙";
            _settingsBtn.FlatStyle = FlatStyle.Flat;
            _settingsBtn.FlatAppearance.BorderSize = 0;
            _settingsBtn.BackColor = Color.Transparent;
            _settingsBtn.ForeColor = Color.FromArgb(210, 214, 224);
            _settingsBtn.Font = new Font("Segoe UI Symbol", 10f);
            _settingsBtn.Size = new Size(30, 28);
            _settingsBtn.Location = new Point(Width - 104, 7);
            _settingsBtn.Click += delegate { OpenSettings(); };
            _settingsBtn.TabStop = false;
            _header.Controls.Add(_settingsBtn);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("小窗设置", null, delegate { OpenSettings(); });
            menu.Items.Add("隐藏小窗", null, delegate { Hide(); });
            ContextMenuStrip = menu;
            _header.ContextMenuStrip = menu;

            PinButton pin = new PinButton();
            pin.Pinned = true;
            pin.Location = new Point(Width - 70, 7);
            pin.PinnedChanged += delegate
            {
                if (_compact)
                {
                    SetCompact(false);
                    pin.Pinned = false;
                    _pinned = false;
                    TopMost = false;
                    return;
                }
                _pinned = pin.Pinned;
                TopMost = _pinned;
                if (!_pinned) SetCompact(false);
            };
            pin.TabStop = false;
            _header.Controls.Add(pin);
            _tip = new ToolTip();
            _tip.SetToolTip(pin, "置顶 / 取消置顶；固定后移开自动收起");
            _tip.SetToolTip(_settingsBtn, "小窗设置");

            _footer = new Panel();
            _footer.Dock = DockStyle.Bottom;
            _footer.Height = 96;
            _footer.BackColor = Color.Transparent;
            _footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(70, Ui.CardBorder))) e.Graphics.DrawLine(p, 14, 0, ((Control)s).Width - 14, 0);
                using (Font f = new Font("Microsoft YaHei UI", 8.5f))
                using (SolidBrush b = new SolidBrush(Ui.Dim))
                    e.Graphics.DrawString("背景透明度", f, b, 16, 10);
                using (Font f = new Font("Microsoft YaHei UI", 7.5f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(150, 156, 170)))
                    e.Graphics.DrawString("整体透明度在「⚙ 设置」里", f, b, 16, 74);
            };
            Controls.Add(_footer);

            _opacity = new FlatSlider();
            _opacity.Value = Math.Max(0, Math.Min(1, _main.Config.MiniBackgroundOpacity));
            _opacity.Maximum = 1.0;
            _opacity.BackColor = Color.Transparent;
            _opacity.Location = new Point(16, 32);
            _opacity.Width = Width - 96;            _opacity.ValueChanged += delegate
            {
                _main.Config.MiniBackgroundOpacity = _opacity.Value;
                _main.SaveConfig();
                ApplyAcrylic();
                _lblOpacity.Text = ((int)Math.Round(_opacity.Value * 100)) + "%";
            };
            _footer.Controls.Add(_opacity);

            _lblOpacity = new Label();
            _lblOpacity.AutoSize = false;
            _lblOpacity.TextAlign = ContentAlignment.MiddleRight;
            _lblOpacity.Location = new Point(Width - 74, 28);
            _lblOpacity.Size = new Size(56, 24);
            _lblOpacity.ForeColor = Ui.Dim;
            _lblOpacity.BackColor = Color.Transparent;
            _lblOpacity.Font = new Font("Microsoft YaHei UI", 8.5f);
            _lblOpacity.Text = ((int)Math.Round(_opacity.Value * 100)) + "%";
            _footer.Controls.Add(_lblOpacity);

            _body = new Panel();
            _body.Dock = DockStyle.Fill;
            _body.BackColor = Color.Transparent;
            _body.Padding = new Padding(8, 4, 8, 4);
            _body.AutoScroll = true;
            _body.MouseEnter += delegate { _leaveTimer.Stop(); };
            _body.MouseLeave += delegate { if (_pinned && _main.Config.MiniPinCollapse) _leaveTimer.Start(); };
            Controls.Clear();
            Controls.Add(_body);
            Controls.Add(_header);
            Controls.Add(_footer);
            _footer.MouseEnter += delegate { _leaveTimer.Stop(); };
            _footer.MouseLeave += delegate { if (_pinned && _main.Config.MiniPinCollapse) _leaveTimer.Start(); };
            MouseEnter += delegate { _leaveTimer.Stop(); };
            MouseLeave += delegate { if (_pinned && _main.Config.MiniPinCollapse) _leaveTimer.Start(); };
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath p = Ui.Round(new Rectangle(0, 0, Width, Height), 16))
                Region = new Region(p);
        }

        void HeaderPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Control c = (Control)sender;
            using (Font f = new Font("Segoe UI Emoji", 10f))
            using (SolidBrush b = new SolidBrush(_accent))
                g.DrawString("🎧", f, b, 14, 12);
            using (Font f = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Color.White))
            {
                if (_compact)
                {
                    int run = 0;
                    foreach (MiniDevice d in _data.Values) if (d.Running) run++;
                    g.DrawString("AudioHub · " + _data.Count + " 台 / " + run + " 路", f, b, 42, 14);
                }
                else
                {
                    g.DrawString("音频控制台", f, b, 42, 14);
                }
            }
            _pinRect = new Rectangle(Width - 70, 7, 30, 30);
        }

        void SetCompact(bool compact)
        {
            if (_compact == compact) return;
            _compact = compact;
            _body.Visible = !compact;
            _footer.Visible = !compact;
            _settingsBtn.Visible = !compact;
            foreach (Control c in _header.Controls) if (c is Button && c != _settingsBtn && c.Text == "✕") c.Visible = !compact;
            Height = compact ? 44 : Math.Max(220, Height);
            if (!compact) FitHeight();
            Invalidate(true);
            _header.Invalidate();
        }

        void FitHeight()
        {
            int n = _data.Count;
            int desired = 44 + 96 + Math.Max(1, n) * 86 + 40;
            Height = Math.Min(600, Math.Max(280, desired));
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTTRANSPARENT = -1;
            if (m.Msg == WM_NCHITTEST && _compact)
            {
                Point p = new Point(m.LParam.ToInt32() & 0xFFFF, (m.LParam.ToInt32() >> 16) & 0xFFFF);
                p = PointToClient(p);
                if (!_pinRect.Contains(p))
                {
                    m.Result = (IntPtr)HTTRANSPARENT;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        void RefreshState()
        {
            List<MiniDevice> devs = _main.MiniSnapshot();
            if (_main.Config.MiniDetailMode == "simple")
            {
                List<MiniDevice> active = new List<MiniDevice>();
                foreach (MiniDevice d in devs) if (d.Running || d.Enabled) active.Add(d);
                devs = active;
            }
            if (_main.Config.MiniThemeMode != "custom")
            {
                Color a = ResolveAccent();
                if (a != _accent) { _accent = a; ApplySettings(); }
            }
            List<string> keys = new List<string>();
            foreach (MiniDevice d in devs) keys.Add(d.Key);
            string sig = string.Join("|", keys.ToArray());
            if (sig != _sig)
            {
                _sig = sig;
                BuildRows(devs);
            }
            _data.Clear();
            foreach (MiniDevice d in devs) _data[d.Key] = d;

            foreach (MiniDevice d in devs)
            {
                ToggleSwitch sw;
                if (_sw.TryGetValue(d.Key, out sw) && sw.Checked != d.Enabled) sw.Checked = d.Enabled;
                FlatSlider sl;
                if (_sl.TryGetValue(d.Key, out sl) && Math.Abs(sl.Value - d.Volume) > 0.01) sl.Value = d.Volume;
                Label l;
                if (_lbl.TryGetValue(d.Key, out l)) l.Text = ((int)Math.Round(d.Volume * 100)) + "%";
                LoadingSpinner sp;
                if (_spin.TryGetValue(d.Key, out sp))
                {
                    if (d.Busy) { if (!sp.Running) sp.Start(); }
                    else sp.Stop();
                }
                Panel row;
                if (_rowsMap.TryGetValue(d.Key, out row)) row.Invalidate();
            }
            _lblOpacity.Text = ((int)Math.Round(Opacity * 100)) + "%";
        }

        void BuildRows(List<MiniDevice> devs)
        {
            foreach (LoadingSpinner old in _spin.Values) old.Dispose();
            _spin.Clear();
            _body.Controls.Clear();
            _sw.Clear();
            _sl.Clear();
            _lbl.Clear();
            _rowsMap.Clear();
            _data.Clear();

            int y = 4;
            foreach (MiniDevice d in devs)
            {
                MiniDevice dd = d;
                _data[d.Key] = d;

                Panel row = new Panel();
                row.Location = new Point(8, y);
                row.Size = new Size(Width - 40, 80);
                row.BackColor = Color.Transparent;
                row.Tag = d.Key;
                row.Paint += delegate(object s, PaintEventArgs e)
                {
                    Panel pnl = (Panel)s;
                    string k = (string)pnl.Tag;
                    MiniDevice md;
                    if (!_data.TryGetValue(k, out md)) return;
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle rr = new Rectangle(0, 0, pnl.Width - 1, pnl.Height - 1);
                    using (GraphicsPath p = Ui.Round(rr, 12))
                    using (Pen pen = new Pen(md.Running ? _accent : Color.FromArgb(90, _accent), md.Running ? 1.6f : 1.2f))
                        g.DrawPath(pen, p);
                    Color dot = md.Running ? Ui.Ok : (md.Enabled ? Ui.Warn : Color.FromArgb(196, 198, 208));
                    bool busy = md.Busy;
                    if (!busy)
                    {
                        using (SolidBrush b = new SolidBrush(dot))
                            g.FillEllipse(b, 13, 32, 8, 8);
                    }
                    string st = md.Busy ? "启动中" : (md.Running ? "转发中" : (md.Enabled ? "已开启" : "已关闭"));
                    string tp = md.Transport == "usb" ? "USB"
                        : (md.Transport == "auto" ? "自动"
                        : (md.Transport == "manual" ? "手动 IP" : "Wi-Fi"));
                    using (Font f = new Font("Microsoft YaHei UI", 8f))
                    using (SolidBrush b = new SolidBrush(Ui.Dim))
                        g.DrawString(st + "  ·  " + tp, f, b, 27, 28);
                };
                _body.Controls.Add(row);
                _rowsMap[d.Key] = row;

                Label name = new Label();
                name.Text = d.Name;
                name.AutoSize = false;
                name.AutoEllipsis = true;
                name.Location = new Point(10, 2);
                name.Size = new Size(row.Width - 72, 24);
                name.BackColor = Color.Transparent;
                name.ForeColor = Color.White;
                name.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
                row.Controls.Add(name);

                LoadingSpinner sp = new LoadingSpinner();
                sp.Size = new Size(14, 14);
                sp.Location = new Point(8, 29);
                sp.BackColor = Color.Transparent;
                row.Controls.Add(sp);
                _spin[d.Key] = sp;

                ToggleSwitch sw = new ToggleSwitch();
                sw.Size = new Size(46, 23);
                sw.Location = new Point(row.Width - 56, 9);
                sw.BackColor = Color.Transparent;
                sw.Checked = d.Enabled;
                sw.CheckedChanged += delegate { _main.MiniSetEnabled(dd.Key, sw.Checked); };
                row.Controls.Add(sw);
                _sw[d.Key] = sw;

                FlatSlider sl = new FlatSlider();
                sl.Maximum = 1.0;
                sl.Location = new Point(14, 52);
                sl.Width = row.Width - 80;
                sl.BackColor = Color.Transparent;
                sl.Value = d.Volume;
                sl.ValueChanged += delegate
                {
                    _main.MiniSetVolume(dd.Key, sl.Value);
                    Label ll;
                    if (_lbl.TryGetValue(dd.Key, out ll)) ll.Text = ((int)Math.Round(sl.Value * 100)) + "%";
                };
                row.Controls.Add(sl);
                _sl[d.Key] = sl;

                Label l = new Label();
                l.AutoSize = false;
                l.TextAlign = ContentAlignment.MiddleRight;
                l.Location = new Point(row.Width - 62, 48);
                l.Size = new Size(50, 22);
                l.ForeColor = Ui.Dim;
                l.BackColor = Color.Transparent;
                l.Font = new Font("Microsoft YaHei UI", 8f);
                l.Text = ((int)Math.Round(d.Volume * 100)) + "%";
                row.Controls.Add(l);
                _lbl[d.Key] = l;

                y += 86;
            }

            if (devs.Count == 0)
            {
                Label empty = new Label();
                empty.Text = "没有可控制的设备";
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.ForeColor = Ui.Dim;
                empty.BackColor = Color.Transparent;
                empty.Font = new Font("Microsoft YaHei UI", 9f);
                empty.Location = new Point(12, 24);
                empty.Size = new Size(Width - 44, 50);
                _body.Controls.Add(empty);
            }
            _body.AutoScrollMinSize = new Size(0, y);
            FitHeight();
        }
    }
}
