using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace AudioHub
{
    /// <summary>
    /// 崩溃/错误报告：只导出脱敏日志，不截屏、不拍屏。
    /// </summary>
    public static class CrashReporter
    {
        public const string FeedbackQQ = "457795236";
        public const string FeedbackEmail = "2631887565@qq.com";
        public const string FeedbackFormat =
@"AudioHub 反馈格式
=================
1. 版本：
2. Windows 版本：
3. 设备型号 / Android 版本：
4. 连接方式：自动 / USB / adb tcpip / 无线调试配对 / 手动 IP
5. 电脑网络：Wi-Fi SSID / 本机 IP（可选）
6. 复现步骤：
7. 期望结果：
8. 实际结果：
9. 崩溃 / 报错：AudioHubData\crash\*.zip
   （不要拍屏或截屏错误页面）
10. 普通界面截图（可选，不含隐私数据）

反馈邮箱：2631887565@qq.com
测试反馈群：457795236

提交前请打码设备序列号、内网 IP、用户名；
不要上传 %USERPROFILE%\.android\adbkey、adbkey.pub 或任何证书私钥。
";
        static bool _handling;

        public static void CopyQQ()
        {
            try
            {
                Clipboard.SetText(FeedbackQQ);
                MessageBox.Show("测试反馈群 QQ 群号已复制：\n\n" + FeedbackQQ
                    + "\n\n请在 QQ 中搜索群号加入。",
                    "AudioHub 测试反馈群", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("复制群号失败：" + ex.Message + "\n群号：" + FeedbackQQ,
                    "AudioHub 测试反馈群", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static void CopyEmail() { CopyEmail(null); }

        public static void CopyEmail(IWin32Window owner)
        {
            try
            {
                Clipboard.SetText(FeedbackEmail);
                MessageBox.Show(owner,
                    "反馈邮箱已复制：\n\n" + FeedbackEmail
                    + "\n\n请按反馈格式填写：版本、Windows、设备、连接方式、复现步骤、期望/实际、崩溃日志 zip。\n"
                    + "接下来打开反馈格式。",
                    "AudioHub 反馈邮箱", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, "复制邮箱失败：" + ex.Message + "\n邮箱：" + FeedbackEmail,
                    "AudioHub 反馈邮箱", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            ShowFeedbackFormat(owner);
        }

        public static void ShowFeedbackFormat(IWin32Window owner)
        {
            try
            {
                string path = Path.Combine(Path.GetTempPath(), "AudioHub-反馈格式.md");
                File.WriteAllText(path, FeedbackFormat, new UTF8Encoding(false));
                DocViewer.Show(owner, "反馈格式", path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, FeedbackFormat + "\n\n（写入临时文件失败：" + ex.Message + "）",
                    "AudioHub 反馈格式", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public static void Handle(Exception ex, string context, bool fatal)
        {
            if (_handling) return;
            _handling = true;
            try
            {
                if (ex == null) ex = new Exception("未知错误");
                string report = BuildReport(ex, context, fatal);
                string reportPath = SaveReport(report);

                if (fatal && (!Application.MessageLoop ||
                    Thread.CurrentThread.GetApartmentState() != ApartmentState.STA))
                {
                    string zip = ExportBundle(reportPath);
                    MessageBox.Show(
                        "AudioHub 遇到错误。\n\n请不要拍屏或截屏错误页面。\n\n"
                        + "崩溃日志已导出：\n" + zip
                        + "\n\n请把该 zip 发到 GitHub Issues、测试反馈群 QQ " + FeedbackQQ
                        + " 或邮箱 " + FeedbackEmail + "，并按反馈格式提交。",
                        "AudioHub 错误",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                else
                {
                    using (CrashForm f = new CrashForm(reportPath, fatal))
                        f.ShowDialog();
                }
            }
            catch
            {
                try
                {
                    MessageBox.Show(
                        "AudioHub 遇到错误，但崩溃日志保存失败。\n请不要拍屏或截屏，直接到 GitHub Issues / QQ 群 "
                        + FeedbackQQ + " / 邮箱 " + FeedbackEmail + " 反馈。",
                        "AudioHub 错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            }
            finally
            {
                _handling = false;
            }
        }

        public static void ShowFeedback(IWin32Window owner)
        {
            MessageBox.Show(owner,
                "反馈方式：GitHub Issues / 测试反馈群 QQ " + FeedbackQQ + " / 邮箱 " + FeedbackEmail + "。\n\n"
                + "如果 AudioHub 崩溃或报错：\n"
                + "1. 不要拍屏或截屏错误页面\n"
                + "2. 在错误窗口点「导出崩溃日志」\n"
                + "3. 把生成的 zip 发到 Issues / 群聊 / 邮箱\n"
                + "4. 按反馈格式填写版本、Windows、设备、连接方式和复现步骤\n\n"
                + "接下来会打开反馈格式。",
                "AudioHub 反馈", MessageBoxButtons.OK, MessageBoxIcon.Information);
            ShowFeedbackFormat(owner);
        }

        public static string ExportBundle(string reportPath)
        {
            string zip = Path.ChangeExtension(reportPath, ".zip");
            int n = 1;
            while (File.Exists(zip))
            {
                zip = Path.Combine(Path.GetDirectoryName(reportPath),
                    Path.GetFileNameWithoutExtension(reportPath) + "-" + n + ".zip");
                n++;
            }
            using (FileStream fs = File.Create(zip))
            using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                AddEntry(za, "crash.txt", File.ReadAllText(reportPath, Encoding.UTF8));
                AddEntry(za, "boot.log", ReadBootTail());
            }
            return zip;
        }

        public static void OpenSupport()
        {
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string[] paths = new string[]
            {
                Path.Combine(exeDir, "SUPPORT.md"),
                Path.Combine(exeDir, "github", "SUPPORT.md"),
                Path.Combine(AppPaths.BaseDir, "SUPPORT.md"),
                Path.Combine(AppPaths.BaseDir, "github", "SUPPORT.md")
            };
            foreach (string p in paths)
            {
                if (!File.Exists(p)) continue;
                DocViewer.Show(null, "反馈规范", p);
                return;
            }
            MessageBox.Show("未找到 SUPPORT.md。请到 GitHub Issues 或 QQ 群 " + FeedbackQQ + " 反馈，先看群公告。",
                "AudioHub 反馈", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        static void AddEntry(ZipArchive za, string name, string text)
        {
            ZipArchiveEntry e = za.CreateEntry(name, CompressionLevel.Optimal);
            using (Stream s = e.Open())
            using (StreamWriter w = new StreamWriter(s, new UTF8Encoding(false)))
                w.Write(text);
        }

        static string SaveReport(string report)
        {
            string dir = Path.Combine(AppPaths.BaseDir, "crash");
            Directory.CreateDirectory(dir);
            string name = "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string path = Path.Combine(dir, name + ".txt");
            int n = 1;
            while (File.Exists(path))
            {
                path = Path.Combine(dir, name + "-" + n + ".txt");
                n++;
            }
            File.WriteAllText(path, report, new UTF8Encoding(false));

            try
            {
                string err = Path.Combine(AppPaths.BaseDir, "error.log");
                if (File.Exists(err) && new FileInfo(err).Length > 2 * 1024 * 1024)
                    File.Move(err, err + ".old");
            }
            catch { }
            try
            {
                File.AppendAllText(Path.Combine(AppPaths.BaseDir, "error.log"),
                    "\r\n" + report + "\r\n", new UTF8Encoding(false));
            }
            catch { }
            return path;
        }

        static string BuildReport(Exception ex, string context, bool fatal)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("AudioHub crash report");
            sb.AppendLine("Time   : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
            sb.AppendLine("Version: " + Assembly.GetExecutingAssembly().GetName().Version);
            sb.AppendLine("OS     : " + Environment.OSVersion + "  64-bit=" + Environment.Is64BitOperatingSystem);
            sb.AppendLine("CLR    : " + Environment.Version);
            sb.AppendLine("Context: " + context);
            sb.AppendLine("Fatal  : " + fatal);
            sb.AppendLine();
            sb.AppendLine("Exception:");
            sb.AppendLine(Sanitize(ex.ToString()));
            sb.AppendLine();
            sb.AppendLine("boot.log tail:");
            sb.AppendLine(ReadBootTail());
            sb.AppendLine();
            sb.AppendLine("Note: no screenshot was taken. No configuration file data is included.");
            return sb.ToString();
        }

        static string ReadBootTail()
        {
            try
            {
                string path = Path.Combine(AppPaths.BaseDir, "boot.log");
                if (!File.Exists(path)) return "(no boot.log)";
                string s = File.ReadAllText(path, Encoding.UTF8);
                if (s.Length > 30000) s = s.Substring(s.Length - 30000);
                return Sanitize(s);
            }
            catch (Exception ex)
            {
                return "(boot.log read failed: " + ex.Message + ")";
            }
        }

        static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"\b(?:\d{1,3}\.){3}\d{1,3}\b", "[IP]");
            s = Regex.Replace(s, @"C:\\Users\\[^\\\r\n]+", @"C:\Users\[user]");
            s = Regex.Replace(s, @"(?im)(-s\s+)[^\s]+", "$1[serial]");
            s = Regex.Replace(s, @"(?im)(adb\s+connect\s+)[^\s]+", "$1[address]");
            s = Regex.Replace(s, @"(?m)^([A-Za-z0-9._:-]+)(\s+(?:device|offline|unauthorized)\b)",
                "[serial]$2");
            return s;
        }
    }

    class CrashForm : Form
    {
        readonly string _reportPath;
        Label _status;

        public CrashForm(string reportPath, bool fatal)
        {
            _reportPath = reportPath;
            Text = "AudioHub 遇到错误";
            ClientSize = new Size(620, 500);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            TopMost = true;
            ShowInTaskbar = true;
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 92;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Ui.HeaderBg)) e.Graphics.FillRectangle(b, 0, 0, header.Width, 92);
                using (SolidBrush b = new SolidBrush(Ui.Err)) e.Graphics.FillRectangle(b, 0, 0, 6, 92);
                using (Font f = new Font("Microsoft YaHei UI", 18f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.White))
                    e.Graphics.DrawString("AudioHub 遇到错误", f, b, 28, 18);
                using (Font f = new Font("Microsoft YaHei UI", 9f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(190, 195, 205)))
                    e.Graphics.DrawString(fatal ? "错误已记录；请按下面的方式反馈" : "问题已记录；请按下面的方式反馈", f, b, 30, 58);
            };
            Controls.Add(header);

            Label noShot = new Label();
            noShot.AutoSize = false;
            noShot.Location = new Point(28, 112);
            noShot.Size = new Size(564, 28);
            noShot.BackColor = Color.Transparent;
            noShot.ForeColor = Ui.Err;
            noShot.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            noShot.Text = "请不要拍屏或截屏本页面。";
            Controls.Add(noShot);

            Label body = new Label();
            body.AutoSize = false;
            body.Location = new Point(28, 146);
            body.Size = new Size(564, 92);
            body.BackColor = Color.Transparent;
            body.ForeColor = Ui.Text;
            body.Text = "请点击「导出崩溃日志」，把生成的 zip 发到 GitHub Issues 或 QQ 群，并按群公告的反馈规范提交。\n\n"
                + "日志会自动脱敏（IP、设备序列号、用户名），不包含 config.json，也不会截屏。";
            Controls.Add(body);

            Label feedback = new Label();
            feedback.AutoSize = false;
            feedback.Location = new Point(28, 246);
            feedback.Size = new Size(564, 52);
            feedback.BackColor = Color.Transparent;
            feedback.ForeColor = Ui.Dim;
            feedback.Text = "反馈方式：GitHub Issues / 测试反馈群 QQ\n"
                + "提交时附：版本、Windows 版本、设备型号、连接方式、复现步骤。";
            Controls.Add(feedback);

            LinkLabel qq = new LinkLabel();
            qq.AutoSize = false;
            qq.Location = new Point(28, 302);
            qq.Size = new Size(250, 20);
            qq.BackColor = Color.Transparent;
            qq.LinkColor = Ui.Accent;
            qq.ActiveLinkColor = Ui.Accent;
            qq.Text = "反馈群 QQ：" + CrashReporter.FeedbackQQ + "（复制）";
            qq.LinkClicked += delegate { CrashReporter.CopyQQ(); };
            Controls.Add(qq);

            LinkLabel email = new LinkLabel();
            email.AutoSize = false;
            email.Location = new Point(286, 302);
            email.Size = new Size(300, 20);
            email.BackColor = Color.Transparent;
            email.LinkColor = Ui.Accent;
            email.ActiveLinkColor = Ui.Accent;
            email.Text = "邮箱：" + CrashReporter.FeedbackEmail + "（复制）";
            email.LinkClicked += delegate { CrashReporter.CopyEmail(this); };
            Controls.Add(email);

            Label path = new Label();
            path.AutoSize = false;
            path.Location = new Point(28, 326);
            path.Size = new Size(564, 20);
            path.BackColor = Color.Transparent;
            path.ForeColor = Ui.Dim;
            path.AutoEllipsis = true;
            path.Text = "报告：" + reportPath;
            Controls.Add(path);

            Button export = Ui.MakeButton("导出崩溃日志", 150, 36);
            export.Location = new Point(28, 360);
            export.BackColor = Ui.Accent;
            export.ForeColor = Color.White;
            export.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            export.Click += delegate
            {
                try
                {
                    string zip = CrashReporter.ExportBundle(_reportPath);
                    _status.Text = "已导出：" + zip;
                    try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); } catch { }
                }
                catch (Exception ex)
                {
                    _status.Text = "导出失败：" + ex.Message;
                }
            };
            Controls.Add(export);

            Button support = Ui.MakeButton("查看反馈规范", 140, 36);
            support.Location = new Point(188, 360);
            support.Click += delegate { CrashReporter.OpenSupport(); };
            Controls.Add(support);

            Button close = Ui.MakeButton("关闭", 90, 36);
            close.Location = new Point(502, 360);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            _status = new Label();
            _status.AutoSize = false;
            _status.Location = new Point(28, 410);
            _status.Size = new Size(564, 26);
            _status.BackColor = Color.Transparent;
            _status.ForeColor = Ui.Accent;
            _status.AutoEllipsis = true;
            _status.Text = "等待导出…";
            Controls.Add(_status);

            Label foot = new Label();
            foot.AutoSize = false;
            foot.Location = new Point(28, 440);
            foot.Size = new Size(564, 34);
            foot.BackColor = Color.Transparent;
            foot.ForeColor = Ui.Dim;
            foot.Font = new Font("Microsoft YaHei UI", 8.2f);
            foot.Text = "不建议关闭系统 SmartScreen 来运行；如遇到安装/签名提示，见 README 的签名说明。";
            Controls.Add(foot);
        }
    }
}
