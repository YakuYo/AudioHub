using System;
using System.Drawing;
using System.Windows.Forms;

namespace AudioHub
{
    /// <summary>单台设备的投屏画质设置。</summary>
    public class DeviceVideoQualityForm : Form
    {
        readonly AppConfig _app;
        readonly DeviceConfig _dev;
        bool _loading;

        ComboBox _preset, _res, _fps, _bitrate, _codec, _mode;
        Label _summary;

        static readonly string[] PresetKeys = { "auto", "legacy", "low", "standard", "hd", "uhd", "bluray", "4k", "source", "custom" };
        static readonly string[] PresetNames = { "自动 · 按连接方式", "旧版固定 · 1280/8M", "省流 · 360p", "标清 · 480p", "高清 · 720p", "超清 · 1080p", "蓝光 · 2K", "4K · 2160p", "原画 · 源画质", "自定义" };
        static readonly string[] ResKeys = { "auto", "360", "480", "720", "1080", "1440", "2160", "1280", "source" };
        static readonly string[] ResNames = { "自动", "360p", "480p", "720p", "1080p", "2K 1440p", "4K 2160p", "旧版 1280", "源画质" };
        static readonly int[] FpsKeys = { 0, 30, 60, 90, 120 };
        static readonly string[] FpsNames = { "自动", "30 fps", "60 fps", "90 fps", "120 fps" };
        static readonly int[] BitrateKeys = { 0, 500, 1000, 1500, 2500, 4000, 5000, 8000, 12000, 20000, 32000, 40000 };
        static readonly string[] BitrateNames = { "自动", "0.5 Mbps", "1 Mbps", "1.5 Mbps", "2.5 Mbps", "4 Mbps", "5 Mbps", "8 Mbps", "12 Mbps", "20 Mbps", "32 Mbps", "40 Mbps" };

        public DeviceVideoQualityForm(AppConfig app, DeviceConfig dev)
        {
            _app = app;
            _dev = dev;
            Text = "投屏画质 · " + dev.Name;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Ui.PanelBg;
            ForeColor = Ui.Text;
            ClientSize = new Size(600, 420);

            AddLabel("画质预设", 20, 16);
            _preset = AddCombo(PresetNames, 20, 38, 260);
            _preset.SelectedIndexChanged += delegate { if (!_loading) ApplyPreset(); };

            AddLabel("延迟模式", 310, 16);
            _mode = AddCombo(new string[] { "低延迟（默认）", "高质量（高缓冲）" }, 310, 38, 270);
            _mode.SelectedIndexChanged += delegate { UpdateSummary(); };

            AddLabel("分辨率（按长边限制）", 20, 88);
            _res = AddCombo(ResNames, 20, 110, 180);
            _res.SelectedIndexChanged += delegate { MarkCustom(); };

            AddLabel("帧率", 220, 88);
            _fps = AddCombo(FpsNames, 220, 110, 130);
            _fps.SelectedIndexChanged += delegate { MarkCustom(); };

            AddLabel("视频码率", 370, 88);
            _bitrate = AddCombo(BitrateNames, 370, 110, 210);
            _bitrate.SelectedIndexChanged += delegate { MarkCustom(); };

            AddLabel("视频编码", 20, 158);
            _codec = AddCombo(new string[] { "H.264（兼容优先）", "H.265（省带宽）" }, 20, 180, 220);
            _codec.SelectedIndexChanged += delegate { MarkCustom(); };

            _summary = new Label();
            _summary.Location = new Point(20, 230);
            _summary.Size = new Size(560, 60);
            _summary.ForeColor = Ui.Dim;
            _summary.Font = new Font("Microsoft YaHei UI", 9f);
            Controls.Add(_summary);

            Label note = new Label();
            note.Text = "只影响这台设备的投屏流。自动档：USB 1080p60 / Wi-Fi 720p60 / 热点 720p30。\r\n"
                + "分辨率按长边限制，竖屏/平板保持比例；90/120 fps 取决于设备编码器。\r\n"
                + "高分辨率/高码率在 Wi-Fi 弱网下可能卡顿，可随时切回低档。";
            note.Location = new Point(20, 296);
            note.Size = new Size(560, 58);
            note.ForeColor = Ui.Dim;
            note.Font = new Font("Microsoft YaHei UI", 8.5f);
            Controls.Add(note);

            Button save = Ui.MakeButton("保存并应用", 110, 32);
            save.Location = new Point(370, 370);
            save.BackColor = Ui.Accent;
            save.ForeColor = Color.White;
            save.Click += delegate { Save(); };
            Controls.Add(save);
            Button cancel = Ui.MakeButton("取消", 80, 32);
            cancel.Location = new Point(490, 370);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;

            LoadFromConfig();
        }

        void AddLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.AutoSize = true;
            l.ForeColor = Ui.Dim;
            Controls.Add(l);
        }

        ComboBox AddCombo(string[] items, int x, int y, int w)
        {
            ComboBox c = Ui.DarkCombo(items);
            c.Location = new Point(x, y);
            c.Width = w;
            Controls.Add(c);
            return c;
        }

        int IndexOf(string[] keys, string value)
        {
            int i = Array.IndexOf(keys, value);
            return i < 0 ? 0 : i;
        }

        int IndexOf(int[] keys, int value)
        {
            int i = Array.IndexOf(keys, value);
            return i < 0 ? 0 : i;
        }

        void LoadFromConfig()
        {
            _loading = true;
            string p = string.IsNullOrEmpty(_dev.QualityPreset) ? _app.QualityPreset : _dev.QualityPreset;
            string r = string.IsNullOrEmpty(_dev.VideoResolution) ? _app.VideoResolution : _dev.VideoResolution;
            int fps = _dev.VideoFps > 0 ? _dev.VideoFps : _app.VideoFps;
            int br = _dev.VideoBitrateKbps > 0 ? _dev.VideoBitrateKbps : _app.VideoBitrateKbps;
            string codec = string.IsNullOrEmpty(_dev.VideoCodec) ? _app.VideoCodec : _dev.VideoCodec;
            bool hq = string.IsNullOrEmpty(_dev.QualityPreset) ? _app.HighQualityMode : _dev.HighQualityMode;
            _preset.SelectedIndex = IndexOf(PresetKeys, p);
            _res.SelectedIndex = IndexOf(ResKeys, r);
            _fps.SelectedIndex = IndexOf(FpsKeys, fps);
            _bitrate.SelectedIndex = IndexOf(BitrateKeys, br);
            _codec.SelectedIndex = codec == "h265" ? 1 : 0;
            _mode.SelectedIndex = hq ? 1 : 0;
            _loading = false;
            UpdateSummary();
        }

        void ApplyPreset()
        {
            if (_loading || _preset.SelectedIndex < 0) return;
            _loading = true;
            switch (PresetKeys[_preset.SelectedIndex])
            {
                case "legacy": _res.SelectedIndex = IndexOf(ResKeys, "1280"); _fps.SelectedIndex = 0; _bitrate.SelectedIndex = IndexOf(BitrateKeys, 8000); _mode.SelectedIndex = 0; break;
                case "low": _res.SelectedIndex = 1; _fps.SelectedIndex = 1; _bitrate.SelectedIndex = 1; break;
                case "standard": _res.SelectedIndex = 2; _fps.SelectedIndex = 1; _bitrate.SelectedIndex = 2; break;
                case "hd": _res.SelectedIndex = 3; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 4; break;
                case "uhd": _res.SelectedIndex = 4; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 6; break;
                case "bluray": _res.SelectedIndex = 5; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 8; break;
                case "4k": _res.SelectedIndex = 6; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 9; break;
                case "source": _res.SelectedIndex = IndexOf(ResKeys, "source"); _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 10; break;
                case "auto": _res.SelectedIndex = 0; _fps.SelectedIndex = 0; _bitrate.SelectedIndex = 0; break;
            }
            _loading = false;
            UpdateSummary();
        }

        void MarkCustom()
        {
            if (_loading) return;
            _loading = true;
            _preset.SelectedIndex = PresetKeys.Length - 1;
            _loading = false;
            UpdateSummary();
        }

        void UpdateSummary()
        {
            if (_summary == null) return;
            string res = _res.SelectedIndex >= 0 ? ResNames[_res.SelectedIndex] : "自动";
            string fps = _fps.SelectedIndex >= 0 ? FpsNames[_fps.SelectedIndex] : "自动";
            string br = _bitrate.SelectedIndex >= 0 ? BitrateNames[_bitrate.SelectedIndex] : "自动";
            _summary.Text = "当前：" + PresetNames[_preset.SelectedIndex] + "\r\n"
                + "画面 " + res + " · " + fps + " · " + br
                + " · " + (_codec.SelectedIndex == 1 ? "H.265" : "H.264") + "\r\n"
                + (_mode.SelectedIndex == 1 ? "高质量：150ms 视频缓冲" : "低延迟：无视频缓冲");
        }

        void Save()
        {
            _dev.QualityPreset = PresetKeys[_preset.SelectedIndex];
            _dev.VideoResolution = ResKeys[_res.SelectedIndex];
            _dev.VideoFps = FpsKeys[_fps.SelectedIndex];
            _dev.VideoBitrateKbps = BitrateKeys[_bitrate.SelectedIndex];
            _dev.VideoCodec = _codec.SelectedIndex == 1 ? "h265" : "h264";
            _dev.HighQualityMode = _mode.SelectedIndex == 1;
            ConfigStore.Save(_app);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
