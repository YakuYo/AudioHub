using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AudioHub
{
    public static class Ui
    {
        public static Color Bg;
        public static Color Sidebar;
        public static Color Card;
        public static Color CardBorder;
        public static Color Text;
        public static Color Dim;
        public static Color Accent;
        public static Color AccentSoft;
        public static Color Warn;
        public static Color Err;
        public static Color Ok;
        public static Color HeaderBg;
        public static Color TrackOff;
        public static Color ButtonBg;
        public static Color ButtonFg;
        public static Color PanelBg;
        public static Color PanelBg2;
        public static Color Border;
        public static bool Dark;

        static Ui() { ApplyTheme(false, "pink"); }

        public static Color AccentOf(string key)
        {
            switch (key)
            {
                case "blue": return Color.FromArgb(76, 154, 255);
                case "green": return Color.FromArgb(62, 190, 140);
                case "purple": return Color.FromArgb(155, 123, 255);
                case "orange": return Color.FromArgb(245, 162, 93);
                case "red": return Color.FromArgb(239, 91, 107);
                default: return Color.FromArgb(245, 107, 168);
            }
        }

        static Color Blend(Color a, Color b, double t)
        {
            return Color.FromArgb(
                (int)(a.R * t + b.R * (1 - t)),
                (int)(a.G * t + b.G * (1 - t)),
                (int)(a.B * t + b.B * (1 - t)));
        }

        public static void ApplyTheme(bool dark, string accentKey)
        {
            Dark = dark;
            Accent = AccentOf(accentKey);
            if (dark)
            {
                Bg = Color.FromArgb(20, 22, 28);
                Sidebar = Color.FromArgb(27, 30, 38);
                Card = Color.FromArgb(34, 38, 47);
                CardBorder = Color.FromArgb(47, 52, 64);
                Text = Color.FromArgb(232, 236, 244);
                Dim = Color.FromArgb(150, 158, 174);
                HeaderBg = Color.FromArgb(14, 16, 21);
                PanelBg2 = Color.FromArgb(38, 43, 53);
                TrackOff = Color.FromArgb(58, 63, 76);
                ButtonBg = Color.FromArgb(42, 47, 58);
                ButtonFg = Color.FromArgb(170, 178, 194);
                AccentSoft = Blend(Accent, Card, 0.22);
            }
            else
            {
                Bg = Color.FromArgb(247, 246, 251);
                Sidebar = Color.White;
                Card = Color.White;
                CardBorder = Color.FromArgb(235, 233, 242);
                Text = Color.FromArgb(43, 47, 58);
                Dim = Color.FromArgb(140, 146, 160);
                HeaderBg = Color.FromArgb(27, 30, 38);
                PanelBg2 = Color.FromArgb(250, 249, 253);
                TrackOff = Color.FromArgb(226, 224, 234);
                ButtonBg = Color.FromArgb(244, 243, 248);
                ButtonFg = Color.FromArgb(140, 146, 160);
                AccentSoft = Blend(Accent, Color.White, 0.14);
            }
            PanelBg = Card;
            Border = CardBorder;
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Shadow(Graphics g, Rectangle r, int radius)
        {
            for (int i = 3; i >= 1; i--)
            {
                Rectangle rr = new Rectangle(r.X - i, r.Y - i + 1, r.Width + i * 2, r.Height + i * 2);
                using (GraphicsPath p = Round(rr, radius + i))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Dark ? 26 : 9, Dark ? 0 : 120, Dark ? 0 : 110, Dark ? 0 : 140)))
                    g.FillPath(b, p);
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("user32.dll")]
        static extern bool EnumChildWindows(IntPtr hWnd, EnumProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

        /// <summary>
        /// 让原生滚动条跟随深色/浅色主题（Win10 1809+ 的 DarkMode_Explorer）。
        /// </summary>
        [DllImport("user32.dll")]
        static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        public static ComboBox DarkCombo(string[] items)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = Card;
            c.ForeColor = Text;
            c.ItemHeight = 22;
            c.IntegralHeight = false;
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Card)) e.Graphics.FillRectangle(b, e.Bounds);
                if (e.Index < 0 || e.Index >= c.Items.Count) return;
                string text = c.Items[e.Index].ToString();
                Rectangle r = new Rectangle(e.Bounds.X + 5, e.Bounds.Y,
                    Math.Max(0, e.Bounds.Width - 24), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, c.Font, r, Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            c.HandleCreated += delegate { SetWindowTheme(c.Handle, "", ""); };
            c.Items.AddRange(items);
            c.SelectedIndex = 0;
            return c;
        }

        public static void HideVerticalScroll(Control c)
        {
            if (c == null || !c.IsHandleCreated) return;
            try { ShowScrollBar(c.Handle, 1, false); } catch { }
        }

        public static void ApplyScrollTheme(Control c)
        {
            if (c == null || !c.IsHandleCreated) return;
            try
            {
                string theme = Dark ? "DarkMode_Explorer" : "Explorer";
                SetWindowTheme(c.Handle, theme, null);
                SetWindowTheme(c.Handle, theme, "ScrollBar");
                EnumChildWindows(c.Handle, delegate(IntPtr h, IntPtr l)
                {
                    StringBuilder sb = new StringBuilder(64);
                    GetClassName(h, sb, 64);
                    string cls = sb.ToString();
                    if (cls.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0)
                        SetWindowTheme(h, theme, null);
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
        }

        public static Button MakeButton(string text, int w, int h)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = ButtonBg;
            b.ForeColor = ButtonFg;
            b.Font = new Font("Microsoft YaHei UI", 9f);
            b.Size = new Size(w, h);
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            return b;
        }
    }
    public class LoadingSpinner : Control
    {
        Timer _timer;
        float _angle;
        bool _running;

        public LoadingSpinner()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(16, 16);
            BackColor = Color.Transparent;
            Visible = false;
            _timer = new Timer();
            _timer.Interval = 30;
            _timer.Tick += delegate
            {
                _angle += 14f;
                if (_angle >= 360f) _angle -= 360f;
                Invalidate();
            };
        }

        public bool Running { get { return _running; } }

        public void Start()
        {
            if (_running) return;
            _running = true;
            Visible = true;
            _timer.Start();
            Invalidate();
        }

        public void Stop()
        {
            _running = false;
            _timer.Stop();
            Visible = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _timer.Stop(); _timer.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = Math.Min(Width, Height) - 4;
            if (d < 6) d = 6;
            Rectangle r = new Rectangle((Width - d) / 2, (Height - d) / 2, d, d);
            using (Pen track = new Pen(Color.FromArgb(55, Ui.Accent), 2f))
                g.DrawEllipse(track, r);
            using (Pen pen = new Pen(Ui.Accent, 2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, r, _angle, 110f);
            }
        }
    }

    public class LoadingCard : Panel
    {
        public LoadingSpinner Spinner;
        string _title = "";
        string _sub = "";
        bool _loading;
        float _phase;
        Timer _anim;

        public LoadingCard()
        {
            Height = 96;
            BackColor = Ui.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            Spinner = new LoadingSpinner();
            Spinner.Size = new Size(20, 20);
            Spinner.Location = new Point(24, 34);
            Controls.Add(Spinner);

            _anim = new Timer();
            _anim.Interval = 30;
            _anim.Tick += delegate
            {
                _phase += 10f;
                if (_phase >= 100f) _phase -= 100f;
                Invalidate();
            };
        }

        public void SetState(bool loading, string title, string sub)
        {
            _loading = loading;
            _title = title != null ? title : "";
            _sub = sub != null ? sub : "";
            if (loading) { Spinner.Start(); _anim.Start(); }
            else { Spinner.Stop(); _anim.Stop(); }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _anim.Stop(); _anim.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            Ui.Shadow(g, r, 16);
            using (GraphicsPath p = Ui.Round(r, 16))
            using (SolidBrush b = new SolidBrush(Ui.Card))
                g.FillPath(b, p);
            using (GraphicsPath p = Ui.Round(r, 16))
            using (Pen pen = new Pen(Ui.CardBorder, 1f))
                g.DrawPath(pen, p);

            if (!_loading)
            {
                using (Font f = new Font("Segoe UI Emoji", 15f))
                using (SolidBrush b = new SolidBrush(Ui.Dim))
                    g.DrawString("🔍", f, b, 24, 32);
            }
            using (Font f = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Ui.Text))
                g.DrawString(_title, f, b, 60, 21);
            using (Font f = new Font("Microsoft YaHei UI", 9f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
                g.DrawString(_sub, f, b, 60, 48);

            if (_loading)
            {
                Rectangle bar = new Rectangle(24, Height - 12, Width - 48, 3);
                using (GraphicsPath p = Ui.Round(bar, 1))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(40, Ui.Accent)))
                    g.FillPath(b, p);
                int seg = Math.Max(40, bar.Width / 4);
                int x = bar.X + (int)((bar.Width - seg) * (_phase / 100f));
                Rectangle run = new Rectangle(x, bar.Y, seg, bar.Height);
                using (GraphicsPath p = Ui.Round(run, 1))
                using (SolidBrush b = new SolidBrush(Ui.Accent))
                    g.FillPath(b, p);
            }
        }
    }

    public class ToggleSwitch : Control
    {
        bool _checked;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(52, 26);
            Cursor = Cursors.Hand;
            BackColor = Ui.Card;
        }

        public bool Checked
        {
            get { return _checked; }
            set { if (_checked != value) { _checked = value; Invalidate(); } }
        }

        public event EventHandler CheckedChanged;

        protected override void OnClick(EventArgs e)
        {
            _checked = !_checked;
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            Color track = _checked ? Ui.Accent : Ui.TrackOff;
            using (GraphicsPath p = Ui.Round(r, r.Height / 2))
            using (SolidBrush b = new SolidBrush(track))
                g.FillPath(b, p);
            int d = Height - 8;
            int x = _checked ? Width - d - 5 : 5;
            using (SolidBrush b = new SolidBrush(Color.White))
                g.FillEllipse(b, x, 4, d, d);
        }
    }

    public class FlatSlider : Control
    {
        double _v = 1.0;
        bool _drag;

        public double Maximum = 1.0;

        public FlatSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Height = 22;
            Cursor = Cursors.Hand;
            BackColor = Ui.Card;
        }

        public double Value
        {
            get { return _v; }
            set
            {
                double nv = Math.Max(0, Math.Min(Maximum, value));
                if (Math.Abs(nv - _v) > 0.0005) { _v = nv; Invalidate(); }
            }
        }

        public event EventHandler ValueChanged;
        public event EventHandler DragCompleted;

        void SetFromX(int x)
        {
            double nv = (double)(x - 8) / Math.Max(1, Width - 16) * Maximum;
            nv = Math.Max(0, Math.Min(Maximum, nv));
            if (Math.Abs(nv - _v) > 0.0005)
            {
                _v = nv;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e) { _drag = true; SetFromX(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) SetFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            _drag = false;
            if (DragCompleted != null) DragCompleted(this, EventArgs.Empty);
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int y = Height / 2;
            Rectangle track = new Rectangle(8, y - 3, Width - 16, 6);
            using (GraphicsPath p = Ui.Round(track, 3))
            using (SolidBrush b = new SolidBrush(Ui.TrackOff))
                g.FillPath(b, p);
            int w = (int)((Width - 16) * (_v / Math.Max(0.0001, Maximum)));
            if (w > 2)
            {
                Rectangle fill = new Rectangle(8, y - 3, w, 6);
                using (GraphicsPath p = Ui.Round(fill, 3))
                using (SolidBrush b = new SolidBrush(Ui.Accent))
                    g.FillPath(b, p);
            }
            int kx = 8 + w;
            using (SolidBrush b = new SolidBrush(Color.White))
                g.FillEllipse(b, kx - 7, y - 7, 14, 14);
            using (Pen pen = new Pen(Color.FromArgb(240, 215, 228), 1.2f))
                g.DrawEllipse(pen, kx - 7, y - 7, 14, 14);
        }
    }

    public class DeviceCard : Panel
    {
        public DeviceConfig Cfg;
        public DeviceRuntime Rt;
        public FlatSlider Slider;
        public Label Speaker;
        public Button BtnMirror;
        public Button BtnAudio;
        public Button BtnAudioQuality;
        public Button BtnVideoQuality;
        public Button BtnConnect;
        public Button BtnRename;
        public Button BtnRemove;
        public TextBox TxtVol;
        public Label LblPct;
        public bool Busy;
        public string BusyText = "";
        public string NetText = "";

        public event EventHandler VolumeChanged;
        public event EventHandler VolumeCommitted;
        public event EventHandler MirrorClicked;
        public event EventHandler AudioClicked;
        public event EventHandler AudioQualityClicked;
        public event EventHandler VideoQualityClicked;
        public event EventHandler ConnectClicked;
        public event EventHandler RenameClicked;
        public event EventHandler SettingsClicked;
        Rectangle _renameHit;
        Rectangle _settingsHit;
        public event EventHandler RemoveClicked;

        Timer _busyAnim;
        Timer _busyEnd;
        float _phase;
        ToolTip _tips;
        bool _silent;

        public DeviceCard(DeviceConfig cfg)
        {
            Cfg = cfg;
            Height = 154;
            BackColor = Ui.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BtnConnect = Ui.MakeButton("连接", 46, 30);
            BtnConnect.Click += delegate { if (ConnectClicked != null) ConnectClicked(this, EventArgs.Empty); };
            Controls.Add(BtnConnect);

            BtnAudio = Ui.MakeButton("○ 投音", 70, 30);
            BtnAudio.Click += delegate { if (AudioClicked != null) AudioClicked(this, EventArgs.Empty); };
            Controls.Add(BtnAudio);

            BtnMirror = Ui.MakeButton("○ 投屏", 70, 30);
            BtnMirror.Click += delegate { if (MirrorClicked != null) MirrorClicked(this, EventArgs.Empty); };
            Controls.Add(BtnMirror);

            BtnAudioQuality = Ui.MakeButton("音质设置", 70, 22);
            BtnAudioQuality.Click += delegate { if (AudioQualityClicked != null) AudioQualityClicked(this, EventArgs.Empty); };
            Controls.Add(BtnAudioQuality);

            BtnVideoQuality = Ui.MakeButton("画质设置", 70, 22);
            BtnVideoQuality.Click += delegate { if (VideoQualityClicked != null) VideoQualityClicked(this, EventArgs.Empty); };
            Controls.Add(BtnVideoQuality);

            BtnRename = Ui.MakeButton("✏", 28, 30);
            BtnRename.Click += delegate { if (RenameClicked != null) RenameClicked(this, EventArgs.Empty); };
            Controls.Add(BtnRename);

            BtnRemove = Ui.MakeButton("✕", 28, 30);
            BtnRemove.Click += delegate { if (RemoveClicked != null) RemoveClicked(this, EventArgs.Empty); };
            Controls.Add(BtnRemove);

            Slider = new FlatSlider();
            Slider.Maximum = 1.0;
            Slider.ValueChanged += delegate
            {
                if (_silent) return;
                UpdateVolText();
                if (VolumeChanged != null) VolumeChanged(this, EventArgs.Empty);
            };
            Slider.DragCompleted += delegate
            {
                if (!_silent && VolumeCommitted != null) VolumeCommitted(this, EventArgs.Empty);
            };
            Controls.Add(Slider);

            Speaker = new Label();
            Speaker.Text = "🔊";
            Speaker.Font = new Font("Segoe UI Emoji", 12f);
            Speaker.ForeColor = Ui.Dim;
            Speaker.BackColor = Ui.Card;
            Speaker.AutoSize = false;
            Speaker.TextAlign = ContentAlignment.MiddleCenter;
            Speaker.Size = new Size(24, 24);
            Speaker.TabStop = false;
            Controls.Add(Speaker);

            TxtVol = new TextBox();
            TxtVol.TextAlign = HorizontalAlignment.Right;
            TxtVol.BorderStyle = BorderStyle.FixedSingle;
            TxtVol.BackColor = Ui.Card;
            TxtVol.ForeColor = Ui.Text;
            TxtVol.Font = new Font("Microsoft YaHei UI", 9f);
            TxtVol.MaxLength = 4;
            TxtVol.KeyPress += delegate(object s, KeyPressEventArgs e)
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
            };
            TxtVol.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    CommitInput();
                }
            };
            TxtVol.Leave += delegate { CommitInput(); };
            Controls.Add(TxtVol);

            LblPct = new Label();
            LblPct.Text = "%";
            LblPct.AutoSize = true;
            LblPct.ForeColor = Ui.Dim;
            LblPct.BackColor = Ui.Card;
            LblPct.Font = new Font("Microsoft YaHei UI", 9f);
            Controls.Add(LblPct);

            Resize += delegate { LayoutChildren(); };
            LayoutChildren();

            _tips = new ToolTip();
            _tips.SetToolTip(BtnAudio, "投音（音频流转）：只转发声音，不显示画面。再点一次关闭。");
            _tips.SetToolTip(BtnMirror, "投屏：画面 + 声音。再点一次关闭。");
            _tips.SetToolTip(BtnAudioQuality, "只调整这台设备的投音音质");
            _tips.SetToolTip(BtnVideoQuality, "只调整这台设备的投屏画质");
            _tips.SetToolTip(BtnConnect, "选择连接方式 / 重新连接");
            _tips.SetToolTip(TxtVol, "可直接输入 0–100，回车确认");

            _busyAnim = new Timer();
            _busyAnim.Interval = 30;
            _busyAnim.Tick += delegate
            {
                _phase += 8f;
                if (_phase >= 100f) _phase -= 100f;
                Invalidate();
            };

            _busyEnd = new Timer();
            _busyEnd.Tick += delegate
            {
                _busyEnd.Stop();
                Busy = false;
                _busyAnim.Stop();
                Invalidate();
            };
        }

        void UpdateVolText()
        {
            if (TxtVol == null || TxtVol.Focused) return;
            TxtVol.Text = ((int)Math.Round(Slider.Value * 100)).ToString();
        }

        public void SetVolumeValue(double v, bool force)
        {
            if (Slider == null) return;
            _silent = true;
            Slider.Value = v;
            _silent = false;
            if (force || !TxtVol.Focused)
                TxtVol.Text = ((int)Math.Round(Slider.Value * 100)).ToString();
        }

        public void SetVolumeValue(double v) { SetVolumeValue(v, false); }

        void CommitInput()
        {
            if (Cfg == null || Slider == null) return;
            string s = (TxtVol.Text != null ? TxtVol.Text : "").Replace("%", "").Trim();
            double pct;
            if (!double.TryParse(s, out pct))
            {
                SetVolumeValue(Cfg.Volume, true);
                return;
            }
            pct = Math.Max(0, Math.Min(100, pct));
            SetVolumeValue(pct / 100.0, true);
            if (VolumeCommitted != null) VolumeCommitted(this, EventArgs.Empty);
        }

        public void SetBusy(string text, int ms)
        {
            BusyText = text != null ? text : "启动中…";
            Busy = true;
            _phase = 0;
            _busyAnim.Start();
            _busyEnd.Stop();
            _busyEnd.Interval = Math.Max(800, ms);
            _busyEnd.Start();
            Invalidate();
        }

        public void ClearBusy()
        {
            if (!Busy) return;
            Busy = false;
            _busyAnim.Stop();
            _busyEnd.Stop();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_busyAnim != null) { _busyAnim.Stop(); _busyAnim.Dispose(); }
                if (_busyEnd != null) { _busyEnd.Stop(); _busyEnd.Dispose(); }
                if (_tips != null) _tips.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (_renameHit.Contains(e.Location))
            {
                if (RenameClicked != null) RenameClicked(this, EventArgs.Empty);
                return;
            }
            if (_settingsHit.Contains(e.Location))
            {
                if (SettingsClicked != null) SettingsClicked(this, EventArgs.Empty);
                return;
            }
            base.OnMouseDown(e);
        }

        void LayoutChildren()
        {
            if (BtnMirror == null) return;
            int w = Width;
            int right = w - 18;
            BtnMirror.Location = new Point(right - BtnMirror.Width, 12);
            BtnAudio.Location = new Point(BtnMirror.Left - 8 - BtnAudio.Width, 12);
            BtnAudioQuality.Location = new Point(BtnAudio.Left, 46);
            BtnVideoQuality.Location = new Point(BtnMirror.Left, 46);
            BtnConnect.Location = new Point(BtnAudio.Left - 8 - BtnConnect.Width, 12);
            BtnRename.Location = new Point(BtnConnect.Left - 8 - BtnRename.Width, 12);
            BtnRemove.Location = new Point(BtnRename.Left - 8 - BtnRemove.Width, 12);

            int avail = Math.Max(180, w - 190);
            Slider.Location = new Point(76, 116);
            Slider.Width = Math.Max(140, avail / 2);
            Speaker.Location = new Point(Slider.Left - 28, 113);
            TxtVol.Location = new Point(Slider.Right + 8, 113);
            TxtVol.Size = new Size(42, 24);
            LblPct.Location = new Point(TxtVol.Right + 2, 116);
        }

        public void RefreshState()
        {
            if (Cfg == null) return;
            if (Slider != null && !Slider.Focused) SetVolumeValue(Cfg.Volume, false);
            bool mirrorActive = Cfg.Enabled && Cfg.Mirror;
            bool audioActive = Cfg.Enabled && !Cfg.Mirror;
            BtnMirror.Text = (mirrorActive ? "● " : "○ ") + "投屏";
            BtnMirror.BackColor = mirrorActive ? Ui.Accent : Ui.ButtonBg;
            BtnMirror.ForeColor = mirrorActive ? Color.White : Ui.Dim;
            BtnAudio.Text = (audioActive ? "● " : "○ ") + "投音";
            BtnAudio.BackColor = audioActive ? Ui.Accent : Ui.ButtonBg;
            BtnAudio.ForeColor = audioActive ? Color.White : Ui.Dim;
            bool needPick = string.IsNullOrEmpty(Cfg.Transport);
            BtnConnect.Text = needPick ? "连接方式" : "连接";
            BtnConnect.Width = needPick ? 72 : 46;
            BtnConnect.BackColor = needPick ? Ui.Accent : Ui.ButtonBg;
            BtnConnect.ForeColor = needPick ? Color.White : Ui.Dim;
            LayoutChildren();
            Invalidate();
        }

        static string FormatSpeed(double bps)
        {
            if (bps >= 1024 * 1024) return "↓ " + (bps / 1024 / 1024).ToString("0.0") + " MB/s";
            if (bps >= 1024) return "↓ " + (bps / 1024).ToString("0") + " KB/s";
            return "↓ " + ((int)bps) + " B/s";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            Ui.Shadow(g, r, 16);
            bool online = Rt != null;
            if (online)
            {
                for (int i = 2; i >= 1; i--)
                {
                    Rectangle gr = new Rectangle(r.X - i, r.Y - i, r.Width + i * 2, r.Height + i * 2);
                    using (GraphicsPath p = Ui.Round(gr, 16 + i))
                    using (Pen pen = new Pen(Color.FromArgb(24 * i, Ui.Accent), 1f))
                        g.DrawPath(pen, p);
                }
            }
            using (GraphicsPath p = Ui.Round(r, 16))
            using (SolidBrush b = new SolidBrush(Ui.Card))
                g.FillPath(b, p);
            using (GraphicsPath p = Ui.Round(r, 16))
            using (Pen pen = new Pen(online ? Ui.Accent : Ui.CardBorder, online ? 2f : 1f))
                g.DrawPath(pen, p);

            bool running = Rt != null && Rt.Proc != null && !Rt.Proc.HasExited;
            Color dot = Rt == null ? Ui.Err : (running ? Ui.Ok : Ui.Warn);

            using (SolidBrush b = new SolidBrush(Ui.AccentSoft))
                g.FillEllipse(b, 20, 24, 44, 44);
            using (Font f = new Font("Segoe UI Emoji", 17f))
            using (SolidBrush b = new SolidBrush(Ui.Text))
                g.DrawString(Cfg != null && Cfg.Emoji != null ? Cfg.Emoji : "📱", f, b, 26, 28);

            string dispName = Cfg != null && Cfg.Name != null ? Cfg.Name : "设备";
            string model = Cfg == null ? "" : (string.IsNullOrEmpty(Cfg.Model) ? Cfg.Key : Cfg.Model);
            using (Font f = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Ui.Text))
            {
                g.DrawString(dispName, f, b, 78, 14);
                float nw = g.MeasureString(dispName, f).Width;
                _renameHit = new Rectangle(78 + (int)nw + 4, 12, 21, 21);
                using (Font rf = new Font("Segoe UI", 10.5f))
                using (SolidBrush rb = new SolidBrush(Ui.Accent))
                    g.DrawString("✎", rf, rb, _renameHit.X + 2, _renameHit.Y - 1);

                if (!string.IsNullOrEmpty(model))
                {
                    int mx = _renameHit.Right + 4;
                    using (Font mf = new Font("Microsoft YaHei UI", 8.5f))
                    using (SolidBrush mb = new SolidBrush(Ui.Dim))
                    {
                        g.DrawString("型号 " + model, mf, mb, mx, 18);
                        float mw = g.MeasureString("型号 " + model, mf).Width;
                        _settingsHit = new Rectangle(mx + (int)mw + 4, 14, 21, 21);
                        using (Font sf = new Font("Segoe UI", 10.5f))
                        using (SolidBrush sb = new SolidBrush(Ui.Accent))
                            g.DrawString("⚙", sf, sb, _settingsHit.X + 1, _settingsHit.Y - 1);
                    }
                }
                else _settingsHit = Rectangle.Empty;
            }

            string transport = "未确认";
            if (Cfg != null)
            {
                if (Cfg.Transport == "usb") transport = "USB";
                else if (Cfg.Transport == "pair") transport = "Wi-Fi";
                else if (Cfg.Transport == "tcpip" || Cfg.Transport == "wifi") transport = "adb tcpip";
                else if (Cfg.Transport == "manual") transport = "手动 IP";
                else if (Cfg.Transport == "auto") transport = "自动";
            }
            string status;
            if (Rt == null) status = "离线";
            else if (Rt.State == "unauthorized") status = "待授权：请在手机上允许 USB 调试";
            else if (Busy) status = BusyText.Length > 0 ? BusyText : "启动中…";
            else if (running) status = (Cfg != null && Cfg.Mirror) ? "投屏中" : "投音中 · 音频流转";
            else if (Cfg != null && Cfg.Enabled) status = "已开启 · 等待启动";
            else status = "在线 · 已关闭";
            string ip = Rt != null && Rt.Ip != null && Rt.Ip.Length > 0 ? Rt.Ip : "未连接";
            string serial = "";
            if (Rt != null)
            {
                if (Cfg != null && Cfg.Transport == "usb" && !string.IsNullOrEmpty(Rt.UsbSerial)) serial = Rt.UsbSerial;
                else serial = Rt.Serial;
            }

            if (Busy)
            {
                Rectangle sr = new Rectangle(78, 79, 10, 10);
                using (Pen track = new Pen(Color.FromArgb(50, Ui.Accent), 1.6f))
                    g.DrawEllipse(track, sr);
                using (Pen pen = new Pen(Ui.Accent, 2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, sr, _phase * 3.6f, 110f);
                }
            }
            else
            {
                using (SolidBrush b = new SolidBrush(dot))
                    g.FillEllipse(b, 79, 80, 8, 8);
            }

            using (Font f = new Font("Microsoft YaHei UI", 9f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
                g.DrawString(status + "   " + transport + "   " + ip + "   " + serial, f, b, 93, 72);

            string net = NetText != null ? NetText : "";
            if (net.Length > 0)
            {
                using (Font f = new Font("Microsoft YaHei UI", 8.5f))
                using (SolidBrush b = new SolidBrush(Ui.Dim))
                    g.DrawString(net, f, b, 93, 90);
            }
            if (Rt != null && running)
            {
                string sp = Rt.SpeedBps > 0 ? FormatSpeed(Rt.SpeedBps) : "↓ —";
                using (Font f = new Font("Microsoft YaHei UI", 8.5f))
                using (SolidBrush b = new SolidBrush(Ui.Accent))
                {
                    float tw = g.MeasureString(sp, f).Width;
                    g.DrawString(sp, f, b, Width - 20 - tw, 90);
                }
            }

            if (Busy)
            {
                Rectangle bar = new Rectangle(20, Height - 8, Width - 40, 3);
                using (GraphicsPath p = Ui.Round(bar, 1))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(35, Ui.Accent)))
                    g.FillPath(b, p);
                int seg = Math.Max(50, bar.Width / 4);
                int x = bar.X + (int)((bar.Width - seg) * (_phase / 100f));
                Rectangle run = new Rectangle(x, bar.Y, seg, bar.Height);
                using (GraphicsPath p = Ui.Round(run, 1))
                using (SolidBrush b = new SolidBrush(Ui.Accent))
                    g.FillPath(b, p);
            }
        }
    }

    public class OptionRow : Panel
    {
        public string Title = "";
        public string Desc = "";
        public string InfoText = "";
        public bool Selected;
        public bool Recommended;
        public bool EnabledOption = true;
        public event EventHandler Picked;
        public event EventHandler InfoClicked;

        public OptionRow()
        {
            Height = 62;
            BackColor = Ui.Card;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!EnabledOption) return;
            if (e.X >= Width - 44 && e.X <= Width - 12 && e.Y >= 8 && e.Y <= 36)
            {
                if (InfoClicked != null) InfoClicked(this, EventArgs.Empty);
                return;
            }
            if (Picked != null) Picked(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = Selected ? Ui.AccentSoft : Ui.PanelBg2;
            Color border = Selected ? Ui.Accent : Ui.CardBorder;
            using (GraphicsPath p = Ui.Round(r, 12))
            using (SolidBrush b = new SolidBrush(bg))
                g.FillPath(b, p);
            using (GraphicsPath p = Ui.Round(r, 12))
            using (Pen pen = new Pen(border, Selected ? 1.6f : 1f))
                g.DrawPath(pen, p);

            Color ring = EnabledOption ? (Selected ? Ui.Accent : Color.FromArgb(180, 184, 196)) : Color.FromArgb(212, 214, 222);
            using (Pen pen = new Pen(ring, 1.6f))
                g.DrawEllipse(pen, 16, 22, 18, 18);
            if (Selected)
            {
                using (SolidBrush b = new SolidBrush(Ui.Accent))
                    g.FillEllipse(b, 21, 27, 8, 8);
            }

            Color fg = EnabledOption ? Ui.Text : Color.FromArgb(170, 174, 186);
            using (Font tf = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold))
            {
                g.DrawString(Title, tf, new SolidBrush(fg), 44, 9);
                if (Recommended)
                {
                    float tw = g.MeasureString(Title, tf).Width;
                    Rectangle chip = new Rectangle(44 + (int)tw + 8, 11, 40, 17);
                    using (GraphicsPath cp = Ui.Round(chip, 8))
                    using (SolidBrush cb = new SolidBrush(Color.FromArgb(255, 226, 239)))
                        g.FillPath(cb, cp);
                    using (Font cf = new Font("Microsoft YaHei UI", 7.5f, FontStyle.Bold))
                    using (SolidBrush cb = new SolidBrush(Ui.Accent))
                        g.DrawString("推荐", cf, cb, chip.X + 7, chip.Y + 2);
                }
            }

            using (Font df = new Font("Microsoft YaHei UI", 8.5f))
            using (SolidBrush db = new SolidBrush(EnabledOption ? Ui.Dim : Color.FromArgb(186, 190, 200)))
                g.DrawString(Desc, df, db, 44, 33);

            using (Pen pen = new Pen(EnabledOption ? Color.FromArgb(170, 174, 186) : Color.FromArgb(212, 214, 222), 1.3f))
                g.DrawEllipse(pen, Width - 38, 14, 19, 19);
            using (Font inf = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (SolidBrush ib = new SolidBrush(EnabledOption ? Ui.Dim : Color.FromArgb(200, 203, 212)))
                g.DrawString("i", inf, ib, Width - 33, 15);
        }
    }

    public class DarkScrollBar : Control
    {
        readonly ScrollableControl _target;
        bool _drag;
        int _dragOffset;

        public DarkScrollBar(ScrollableControl target)
        {
            _target = target;
            Width = 10;
            BackColor = Ui.Bg;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
        }

        int ThumbHeight()
        {
            int max = _target.VerticalScroll.Maximum;
            int min = _target.VerticalScroll.Minimum;
            int large = Math.Max(1, _target.VerticalScroll.LargeChange);
            int span = Math.Max(1, max - min + large);
            return Math.Max(24, (int)((double)large / span * (Height - 4)));
        }

        int ThumbTop()
        {
            int max = _target.VerticalScroll.Maximum;
            int min = _target.VerticalScroll.Minimum;
            int range = Math.Max(1, max - min);
            int thumb = ThumbHeight();
            int track = Math.Max(1, Height - 4 - thumb);
            return 2 + (int)((double)(_target.VerticalScroll.Value - min) / range * track);
        }

        void SetThumbTop(int top)
        {
            int max = _target.VerticalScroll.Maximum;
            int min = _target.VerticalScroll.Minimum;
            int range = Math.Max(1, max - min);
            int thumb = ThumbHeight();
            int track = Math.Max(1, Height - 4 - thumb);
            int y = Math.Max(0, Math.Min(track, top - 2));
            int value = min + (int)((double)y / track * range);
            try { _target.AutoScrollPosition = new Point(0, value); }
            catch { try { _target.VerticalScroll.Value = value; } catch { } }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (SolidBrush bg = new SolidBrush(Ui.Bg)) e.Graphics.FillRectangle(bg, 0, 0, Width, Height);
            int thumb = ThumbHeight();
            int top = ThumbTop();
            using (SolidBrush track = new SolidBrush(Ui.Dark ? Color.FromArgb(38, 42, 52) : Color.FromArgb(232, 231, 238)))
                e.Graphics.FillRectangle(track, 3, 2, 4, Height - 4);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(150, Ui.Accent)))
                e.Graphics.FillRectangle(b, 2, top, 6, thumb);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int thumb = ThumbHeight();
            int top = ThumbTop();
            if (e.Y >= top && e.Y <= top + thumb)
            {
                _drag = true;
                _dragOffset = e.Y - top;
            }
            else
            {
                _drag = true;
                _dragOffset = thumb / 2;
                SetThumbTop(e.Y - _dragOffset);
            }
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_drag) SetThumbTop(e.Y - _dragOffset);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _drag = false;
            Capture = false;
        }
    }

}
