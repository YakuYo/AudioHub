using System;
using System.Drawing;
using System.Windows.Forms;

namespace AudioHub
{
    /// <summary>单台设备的投音音质设置。</summary>
    public class DeviceAudioQualityForm : Form
    {
        readonly AppConfig _app;
        readonly DeviceConfig _dev;
        ComboBox _audio, _mode;

        static readonly string[] AudioKeys = { "voice", "standard", "high", "ultra", "hifi", "lossless" };
        static readonly string[] AudioNames = { "流畅 · 64K Opus", "标准 · 96K Opus", "高清 · 128K Opus", "超清 · 192K Opus", "高解析 · 256K Opus", "无损 · FLAC" };

        public DeviceAudioQualityForm(AppConfig app, DeviceConfig dev)
        {
            _app = app;
            _dev = dev;
            Text = "投音音质 · " + dev.Name;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Ui.PanelBg;
            ForeColor = Ui.Text;
            ClientSize = new Size(500, 300);

            Label l = new Label();
            l.Text = "音质档位（只影响这台设备的投音流）";
            l.Location = new Point(20, 18);
            l.AutoSize = true;
            l.ForeColor = Ui.Dim;
            Controls.Add(l);

            _audio = Ui.DarkCombo(AudioNames);
            _audio.Location = new Point(20, 42);
            _audio.Width = 440;
            Controls.Add(_audio);

            Label ml = new Label();
            ml.Text = "缓冲模式";
            ml.Location = new Point(20, 88);
            ml.AutoSize = true;
            ml.ForeColor = Ui.Dim;
            Controls.Add(ml);

            _mode = Ui.DarkCombo(new string[] { "低延迟（默认 50ms）", "高质量（150ms 缓冲）" });
            _mode.Location = new Point(20, 110);
            _mode.Width = 240;
            Controls.Add(_mode);

            Label note = new Label();
            note.Text = "scrcpy 的采样率/位深由 Android 采集端固定，本页调整的是码率、编码和缓冲。\r\n"
                + "无损 FLAC 体积更大，弱 Wi-Fi 下可能影响稳定性；H9/2.4G 仍是最终音质瓶颈。";
            note.Location = new Point(20, 154);
            note.Size = new Size(450, 54);
            note.ForeColor = Ui.Dim;
            note.Font = new Font("Microsoft YaHei UI", 8.5f);
            Controls.Add(note);

            string ap = string.IsNullOrEmpty(dev.AudioPreset) ? app.AudioPreset : dev.AudioPreset;
            int ai = Array.IndexOf(AudioKeys, ap);
            _audio.SelectedIndex = ai < 0 ? 2 : ai;
            bool hq = string.IsNullOrEmpty(dev.AudioPreset) ? app.HighQualityMode : dev.AudioHighQualityMode;
            _mode.SelectedIndex = hq ? 1 : 0;

            Button save = Ui.MakeButton("保存并应用", 110, 32);
            save.Location = new Point(270, 250);
            save.BackColor = Ui.Accent;
            save.ForeColor = Color.White;
            save.Click += delegate
            {
                int idx = _audio.SelectedIndex < 0 ? 2 : _audio.SelectedIndex;
                _dev.AudioPreset = AudioKeys[idx];
                switch (_dev.AudioPreset)
                {
                    case "voice": _dev.AudioBitrateKbps = 64; _dev.AudioCodec = "opus"; break;
                    case "standard": _dev.AudioBitrateKbps = 96; _dev.AudioCodec = "opus"; break;
                    case "high": _dev.AudioBitrateKbps = 128; _dev.AudioCodec = "opus"; break;
                    case "ultra": _dev.AudioBitrateKbps = 192; _dev.AudioCodec = "opus"; break;
                    case "hifi": _dev.AudioBitrateKbps = 256; _dev.AudioCodec = "opus"; break;
                    case "lossless": _dev.AudioBitrateKbps = 0; _dev.AudioCodec = "flac"; break;
                }
                _dev.AudioHighQualityMode = _mode.SelectedIndex == 1;
                ConfigStore.Save(_app);
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(save);

            Button cancel = Ui.MakeButton("取消", 80, 32);
            cancel.Location = new Point(390, 250);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
        }
    }
}
