using System;
using System.Drawing;
using System.Windows.Forms;

namespace AudioHub
{
    sealed class MiniSettingsForm : Form
    {
        readonly MainForm _main;
        readonly MiniForm _mini;
        FlatSlider _bg;
        FlatSlider _all;
        Label _bgVal;
        Label _allVal;
        ComboBox _theme;
        ComboBox _detail;
        CheckBox _collapse;
        string _custom = "";

        public MiniSettingsForm(MainForm main, MiniForm mini)
        {
            _main = main;
            _mini = mini;
            AppConfig c = main.Config;
            _custom = c.MiniAccent != null && c.MiniAccent.StartsWith("#") ? c.MiniAccent : "";

            Text = "小窗设置";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Ui.PanelBg;
            ForeColor = Ui.Text;
            ClientSize = new Size(430, 410);

            AddLabel("透明度", 20, 16, Ui.Dim, 9f, true);
            AddLabel("背景透明度", 20, 48, Ui.Dim, 8.5f, false);
            _bg = MakeSlider(20, 70, 300);
            _bg.Value = c.MiniBackgroundOpacity;
            _bg.ValueChanged += delegate { _bgVal.Text = Pct(_bg.Value); };
            _bgVal = AddLabel(Pct(c.MiniBackgroundOpacity), 336, 67, Ui.Text, 8.5f, false);

            AddLabel("整体透明度", 20, 104, Ui.Dim, 8.5f, false);
            _all = MakeSlider(20, 126, 300);
            _all.Value = c.MiniOverallOpacity;
            _all.ValueChanged += delegate { _allVal.Text = Pct(_all.Value); };
            _allVal = AddLabel(Pct(c.MiniOverallOpacity), 336, 123, Ui.Text, 8.5f, false);

            AddLabel("主题色", 20, 166, Ui.Dim, 8.5f, false);
            _theme = new ComboBox();
            _theme.DropDownStyle = ComboBoxStyle.DropDownList;
            _theme.FlatStyle = FlatStyle.Flat;
            _theme.BackColor = Ui.PanelBg2;
            _theme.ForeColor = Ui.Text;
            _theme.Location = new Point(20, 188);
            _theme.Width = 250;
            _theme.Items.AddRange(new object[] {
                "跟随软件主题色", "蓝色", "绿色", "紫色", "橙色", "红色", "自定义"
            });
            _theme.SelectedIndex = c.MiniThemeMode == "custom"
                ? (_custom.Length > 0 ? 6 : AccentIndex("custom", c.MiniAccent) + 1)
                : 0;
            Controls.Add(_theme);

            Button custom = Ui.MakeButton("选色", 70, 30);
            custom.Location = new Point(280, 186);
            custom.Click += delegate
            {
                using (ColorDialog d = new ColorDialog())
                {
                    d.FullOpen = true;
                    d.Color = _custom.Length > 0 ? ColorTranslator.FromHtml(_custom) : Ui.Accent;
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        _custom = string.Format("#{0:X2}{1:X2}{2:X2}", d.Color.R, d.Color.G, d.Color.B);
                        _theme.SelectedIndex = 6;
                    }
                }
            };
            Controls.Add(custom);

            AddLabel("显示内容", 20, 236, Ui.Dim, 8.5f, false);
            _detail = new ComboBox();
            _detail.DropDownStyle = ComboBoxStyle.DropDownList;
            _detail.FlatStyle = FlatStyle.Flat;
            _detail.BackColor = Ui.PanelBg2;
            _detail.ForeColor = Ui.Text;
            _detail.Location = new Point(20, 258);
            _detail.Width = 180;
            _detail.Items.AddRange(new object[] { "详细（全部设备）", "简略（仅开启/转发）" });
            _detail.SelectedIndex = c.MiniDetailMode == "simple" ? 1 : 0;
            Controls.Add(_detail);

            _collapse = new CheckBox();
            _collapse.Text = "固定后鼠标移开自动收起";
            _collapse.ForeColor = Ui.Text;
            _collapse.BackColor = Color.Transparent;
            _collapse.Location = new Point(20, 300);
            _collapse.AutoSize = true;
            _collapse.Checked = c.MiniPinCollapse;
            Controls.Add(_collapse);

            AddLabel("收起后只保留核心信息和固定按钮；点固定按钮恢复操作。", 20, 330, Ui.Dim, 8f, false);

            Button ok = Ui.MakeButton("保存", 100, 32);
            ok.Location = new Point(210, 366);
            ok.Click += delegate { SaveAndClose(); };
            Controls.Add(ok);

            Button cancel = Ui.MakeButton("取消", 80, 32);
            cancel.Location = new Point(320, 366);
            cancel.Click += delegate { Close(); };
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        void SaveAndClose()
        {
            AppConfig c = _main.Config;
            c.MiniBackgroundOpacity = Math.Round(_bg.Value, 2);
            c.MiniOverallOpacity = Math.Round(_all.Value, 2);
            c.MiniDetailMode = _detail.SelectedIndex == 1 ? "simple" : "detail";
            c.MiniPinCollapse = _collapse.Checked;
            if (_theme.SelectedIndex == 0)
            {
                c.MiniThemeMode = "sync";
            }
            else
            {
                c.MiniThemeMode = "custom";
                c.MiniAccent = _theme.SelectedIndex == 6 && _custom.Length > 0
                    ? _custom : AccentValue(_theme.SelectedIndex);
            }
            _main.SaveConfig();
            _mini.ApplySettings();
            Close();
        }

        static string Pct(double v) { return ((int)Math.Round(Math.Max(0, Math.Min(1, v)) * 100)) + "%"; }

        static string AccentValue(int index)
        {
            switch (index)
            {
                case 2: return "green";
                case 3: return "purple";
                case 4: return "orange";
                case 5: return "red";
                default: return "blue";
            }
        }

        static int AccentIndex(string mode, string value)
        {
            if (mode == "sync") return -1;
            switch ((value ?? "").ToLowerInvariant())
            {
                case "green": return 1;
                case "purple": return 2;
                case "orange": return 3;
                case "red": return 4;
                default: return 0;
            }
        }

        FlatSlider MakeSlider(int x, int y, int w)
        {
            FlatSlider s = new FlatSlider();
            s.Maximum = 1.0;
            s.Location = new Point(x, y);
            s.Width = w;
            s.BackColor = Ui.PanelBg;
            Controls.Add(s);
            return s;
        }

        Label AddLabel(string text, int x, int y, Color color, float size, bool bold)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.Font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            l.Location = new Point(x, y);
            Controls.Add(l);
            return l;
        }
    }
}
