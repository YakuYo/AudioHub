using System;
using System.Drawing;
using System.Windows.Forms;

namespace AudioHub
{
    /// <summary>
    /// 画质/帧率/码率与音质的自由组合。
    /// 说明：scrcpy 的音频采样率/位深由 Android 采集端决定，本页可调的是码率、编码和缓冲。
    /// </summary>
    public class QualityForm : Form
    {
        readonly AppConfig _cfg;
        bool _loading;

        ComboBox _preset, _mode, _res, _fps, _bitrate, _codec, _audio;
        Label _summary;

        static readonly string[] PresetKeys = { "auto", "low", "standard", "hd", "uhd", "bluray", "4k", "source", "custom" };
        static readonly string[] PresetNames = { "自动 · 按连接方式", "省流 · 360p", "标清 · 480p", "高清 · 720p", "超清 · 1080p", "蓝光 · 2K", "4K · 2160p", "原画 · 源画质", "自定义" };
        static readonly string[] ResKeys = { "auto", "360", "480", "720", "1080", "1440", "2160", "source" };
        static readonly string[] ResNames = { "自动", "360p", "480p", "720p", "1080p", "2K 1440p", "4K 2160p", "源画质" };
        static readonly int[] FpsKeys = { 0, 30, 60, 90, 120 };
        static readonly string[] FpsNames = { "自动", "30 fps", "60 fps", "90 fps", "120 fps" };
        static readonly int[] BitrateKeys = { 0, 500, 1000, 1500, 2500, 4000, 5000, 8000, 12000, 20000, 32000, 40000 };
        static readonly string[] BitrateNames = { "自动", "0.5 Mbps", "1 Mbps", "1.5 Mbps", "2.5 Mbps", "4 Mbps", "5 Mbps", "8 Mbps", "12 Mbps", "20 Mbps", "32 Mbps", "40 Mbps" };
        static readonly string[] AudioKeys = { "voice", "standard", "high", "ultra", "hifi", "lossless" };
        static readonly string[] AudioNames = { "流畅 · 64K Opus", "标准 · 96K Opus", "高清 · 128K Opus", "超清 · 192K Opus", "高解析 · 256K Opus", "无损 · FLAC" };

        public QualityForm(AppConfig cfg)
        {
            _cfg = cfg;
            Text = "画质 / 音质";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Ui.PanelBg;
            ForeColor = Ui.Text;
            ClientSize = new Size(620, 560);

            AddLabel("画质预设", 20, 18);
            _preset = AddCombo(PresetNames, 20, 40, 260);
            _preset.SelectedIndexChanged += delegate { if (!_loading) ApplyPreset(); };

            AddLabel("延迟模式", 310, 18);
            _mode = AddCombo(new string[] { "低延迟（默认）", "高质量（高缓冲）" }, 310, 40, 280);
            _mode.SelectedIndex = _cfg.HighQualityMode ? 1 : 0;

            AddLabel("分辨率（按长边限制）", 20, 92);
            _res = AddCombo(ResNames, 20, 114, 180);
            _res.SelectedIndexChanged += delegate { MarkCustom(); };

            AddLabel("帧率", 220, 92);
            _fps = AddCombo(FpsNames, 220, 114, 130);
            _fps.SelectedIndexChanged += delegate { MarkCustom(); };

            AddLabel("视频码率", 370, 92);
            _bitrate = AddCombo(BitrateNames, 370, 114, 220);
            _bitrate.SelectedIndexChanged += delegate { MarkCustom(); };

            AddLabel("视频编码", 20, 162);
            _codec = AddCombo(new string[] { "H.264（兼容优先）", "H.265（省带宽）" }, 20, 184, 220);
            _codec.SelectedIndex = _cfg.VideoCodec == "h265" ? 1 : 0;
            _codec.SelectedIndexChanged += delegate { MarkCustom(); };

            AddLabel("音质", 270, 162);
            _audio = AddCombo(AudioNames, 270, 184, 320);
            _audio.SelectedIndexChanged += delegate { UpdateSummary(); };

            _summary = new Label();
            _summary.Location = new Point(20, 246);
            _summary.Size = new Size(580, 70);
            _summary.ForeColor = Ui.Dim;
            _summary.Font = new Font("Microsoft YaHei UI", 9f);
            Controls.Add(_summary);

            Label note = new Label();
            note.Text = "视频：分辨率按长边限制，竖屏/平板会保持比例；90/120 fps 取决于设备和编码器。\r\n"
                + "音频：scrcpy 的采样率/位深由 Android 采集端固定，本页调整码率、编码（Opus/FLAC）和缓冲。\r\n"
                + "自动档按连接方式选择：USB 1080p60 / Wi-Fi 720p60 / 热点 720p30；高码率在弱网下可能卡顿。";
            note.Location = new Point(20, 330);
            note.Size = new Size(580, 92);
            note.ForeColor = Ui.Dim;
            note.Font = new Font("Microsoft YaHei UI", 8.5f);
            Controls.Add(note);

            Button save = Ui.MakeButton("保存", 90, 32);
            save.Location = new Point(400, 500);
            save.BackColor = Ui.Accent;
            save.ForeColor = Color.White;
            save.Click += delegate { Save(); };
            Controls.Add(save);

            Button cancel = Ui.MakeButton("取消", 80, 32);
            cancel.Location = new Point(500, 500);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            Button reset = Ui.MakeButton("恢复默认", 100, 32);
            reset.Location = new Point(20, 500);
            reset.Click += delegate { ResetDefaults(); };
            Controls.Add(reset);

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
            _preset.SelectedIndex = IndexOf(PresetKeys, _cfg.QualityPreset);
            _res.SelectedIndex = IndexOf(ResKeys, _cfg.VideoResolution);
            _fps.SelectedIndex = IndexOf(FpsKeys, _cfg.VideoFps);
            _bitrate.SelectedIndex = IndexOf(BitrateKeys, _cfg.VideoBitrateKbps);
            _codec.SelectedIndex = _cfg.VideoCodec == "h265" ? 1 : 0;
            _mode.SelectedIndex = _cfg.HighQualityMode ? 1 : 0;
            _audio.SelectedIndex = IndexOf(AudioKeys, _cfg.AudioPreset);
            _loading = false;
            UpdateSummary();
        }

        void ApplyPreset()
        {
            if (_loading || _preset.SelectedIndex < 0) return;
            _loading = true;
            string key = PresetKeys[_preset.SelectedIndex];
            switch (key)
            {
                case "low": _res.SelectedIndex = 1; _fps.SelectedIndex = 1; _bitrate.SelectedIndex = 1; break;
                case "standard": _res.SelectedIndex = 2; _fps.SelectedIndex = 1; _bitrate.SelectedIndex = 2; break;
                case "hd": _res.SelectedIndex = 3; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 4; break;
                case "uhd": _res.SelectedIndex = 4; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 6; break;
                case "bluray": _res.SelectedIndex = 5; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 8; break;
                case "4k": _res.SelectedIndex = 6; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 9; break;
                case "source": _res.SelectedIndex = 7; _fps.SelectedIndex = 2; _bitrate.SelectedIndex = 10; break;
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
            string preset = _preset.SelectedIndex >= 0 ? PresetNames[_preset.SelectedIndex] : "自动";
            string res = _res.SelectedIndex >= 0 ? ResNames[_res.SelectedIndex] : "自动";
            string fps = _fps.SelectedIndex >= 0 ? FpsNames[_fps.SelectedIndex] : "自动";
            string br = _bitrate.SelectedIndex >= 0 ? BitrateNames[_bitrate.SelectedIndex] : "自动";
            string audio = _audio.SelectedIndex >= 0 ? AudioNames[_audio.SelectedIndex] : "标准";
            _summary.Text = "当前：" + preset + "\r\n"
                + "画面 " + res + " · " + fps + " · " + br
                + " · " + (_codec.SelectedIndex == 1 ? "H.265" : "H.264") + "\r\n"
                + "音频 " + audio + " · " + (_mode.SelectedIndex == 1 ? "高质量（高延迟缓冲）" : "低延迟");
        }

        void ResetDefaults()
        {
            _cfg.QualityPreset = "auto";
            _cfg.VideoResolution = "auto";
            _cfg.VideoFps = 0;
            _cfg.VideoBitrateKbps = 0;
            _cfg.VideoCodec = "h264";
            _cfg.HighQualityMode = false;
            _cfg.AudioPreset = "high";
            _cfg.AudioBitrateKbps = 128;
            _cfg.AudioCodec = "opus";
            _preset.SelectedIndex = 0;
            _res.SelectedIndex = 0;
            _fps.SelectedIndex = 0;
            _bitrate.SelectedIndex = 0;
            _codec.SelectedIndex = 0;
            _mode.SelectedIndex = 0;
            _audio.SelectedIndex = 2;
            UpdateSummary();
        }

        void Save()
        {
            if (_mode.SelectedIndex >= 0) _cfg.HighQualityMode = _mode.SelectedIndex == 1;
            if (_preset.SelectedIndex >= 0) _cfg.QualityPreset = PresetKeys[_preset.SelectedIndex];
            if (_res.SelectedIndex >= 0) _cfg.VideoResolution = ResKeys[_res.SelectedIndex];
            if (_fps.SelectedIndex >= 0) _cfg.VideoFps = FpsKeys[_fps.SelectedIndex];
            if (_bitrate.SelectedIndex >= 0) _cfg.VideoBitrateKbps = BitrateKeys[_bitrate.SelectedIndex];
            _cfg.VideoCodec = _codec.SelectedIndex == 1 ? "h265" : "h264";

            if (_audio.SelectedIndex >= 0)
            {
                string a = AudioKeys[_audio.SelectedIndex];
                _cfg.AudioPreset = a;
                switch (a)
                {
                    case "voice": _cfg.AudioBitrateKbps = 64; _cfg.AudioCodec = "opus"; break;
                    case "standard": _cfg.AudioBitrateKbps = 96; _cfg.AudioCodec = "opus"; break;
                    case "high": _cfg.AudioBitrateKbps = 128; _cfg.AudioCodec = "opus"; break;
                    case "ultra": _cfg.AudioBitrateKbps = 192; _cfg.AudioCodec = "opus"; break;
                    case "hifi": _cfg.AudioBitrateKbps = 256; _cfg.AudioCodec = "opus"; break;
                    case "lossless": _cfg.AudioBitrateKbps = 0; _cfg.AudioCodec = "flac"; break;
                }
            }
            ConfigStore.Save(_cfg);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
