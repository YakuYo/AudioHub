using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("AudioHub Setup")]
[assembly: AssemblyProduct("AudioHub")]
[assembly: AssemblyDescription("AudioHub installer")]
[assembly: AssemblyCompany("YakuYo")]
[assembly: AssemblyVersion("1.8.0.0")]
[assembly: AssemblyFileVersion("1.8.0.0")]
[assembly: AssemblyInformationalVersion("beta 1.8.0")]

namespace AudioHubSetup
{
    static class SetupProgram
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Programs\AudioHub");
            bool silent = false;
            foreach (string a in args)
            {
                if (string.Equals(a, "/S", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase)) silent = true;
                if (a.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase))
                    dir = a.Substring(5).Trim('"');
            }
            if (silent)
            {
                try
                {
                    Installer.Extract(dir);
                }
                catch { return; }
                try { Installer.RegisterUninstall(dir); } catch { }
                try { Installer.CreateShortcuts(dir, false); } catch { }
                return;
            }
            Application.Run(new SetupForm());
        }
    }

    static class Installer
    {
        public static void Extract(string dir)
        {
            Directory.CreateDirectory(dir);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (s == null) throw new Exception("安装包损坏：缺少 payload.zip");
                using (ZipArchive za = new ZipArchive(s, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry e in za.Entries)
                    {
                        string rel = e.FullName.Replace('/', Path.DirectorySeparatorChar);
                        string dest = Path.Combine(dir, rel);
                        if (e.FullName.EndsWith("/"))
                        {
                            Directory.CreateDirectory(dest);
                            continue;
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        e.ExtractToFile(dest, true);
                    }
                }
            }
        }

        public static void CreateShortcuts(string dir, bool desktop)
        {
            string exe = Path.Combine(dir, "AudioHub.exe");
            string uninstall = Path.Combine(dir, "Uninstall.exe");
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string group = Path.Combine(programs, "AudioHub");
            Directory.CreateDirectory(group);
            Shortcut(Path.Combine(group, "AudioHub.lnk"), exe, dir);
            if (File.Exists(uninstall))
                Shortcut(Path.Combine(group, "卸载 AudioHub.lnk"), uninstall, dir);
            if (desktop)
            {
                Shortcut(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "AudioHub.lnk"), exe, dir);
            }
        }

        public static void RegisterUninstall(string dir)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AudioHub"))
                {
                    k.SetValue("DisplayName", "AudioHub");
                    k.SetValue("DisplayVersion", "1.8.0-beta");
                    k.SetValue("Publisher", "YakuYo");
                    k.SetValue("InstallLocation", dir);
                    k.SetValue("DisplayIcon", Path.Combine(dir, "AudioHub.exe"));
                    k.SetValue("UninstallString", "\"" + Path.Combine(dir, "Uninstall.exe") + "\"");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static void KillRunning(string dir)
        {
            foreach (Process p in Process.GetProcessesByName("AudioHub"))
            {
                try
                {
                    string path = p.MainModule.FileName;
                    if (path.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                }
                catch { }
            }
        }

        public static void OpenDoc(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (ZipArchive za = new ZipArchive(s, ZipArchiveMode.Read))
            {
                ZipArchiveEntry hit = null;
                foreach (ZipArchiveEntry e in za.Entries)
                {
                    if (string.Equals(e.FullName, name, StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.EndsWith("/" + name, StringComparison.OrdinalIgnoreCase))
                    {
                        hit = e;
                        break;
                    }
                }
                if (hit == null)
                {
                    MessageBox.Show("安装包中未找到 " + name, "AudioHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                string temp = Path.Combine(Path.GetTempPath(), "AudioHubSetup");
                Directory.CreateDirectory(temp);
                string path = Path.Combine(temp, name);
                hit.ExtractToFile(path, true);
                try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                catch { try { Process.Start("notepad.exe", "\"" + path + "\""); } catch { } }
            }
        }

        static void Shortcut(string link, string target, string working)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic lnk = shell.CreateShortcut(link);
            lnk.TargetPath = target;
            lnk.WorkingDirectory = working;
            lnk.IconLocation = target + ",0";
            lnk.Description = "AudioHub";
            lnk.Save();
        }
    }

    class SetupForm : Form
    {
        TextBox _path;
        CheckBox _desktop;
        CheckBox _launch;
        CheckBox _agree;
        Label _status;
        ProgressBar _bar;
        Button _install;

        static readonly Color Bg = Color.FromArgb(247, 246, 251);
        static readonly Color Card = Color.White;
        static readonly Color Ink = Color.FromArgb(43, 47, 58);
        static readonly Color Dim = Color.FromArgb(120, 126, 140);
        static readonly Color Accent = Color.FromArgb(76, 154, 255);
        static readonly Color Border = Color.FromArgb(228, 230, 238);

        public SetupForm()
        {
            Text = "AudioHub 安装程序";
            ClientSize = new Size(640, 500);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Bg;
            ForeColor = Ink;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 92;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(20, 22, 28)))
                    e.Graphics.FillRectangle(b, 0, 0, header.Width, 92);
                using (SolidBrush b = new SolidBrush(Accent))
                    e.Graphics.FillRectangle(b, 0, 0, 6, 92);
                using (Font f = new Font("Microsoft YaHei UI", 19f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.White))
                    e.Graphics.DrawString("AudioHub 安装程序", f, b, 28, 16);
                using (Font f = new Font("Microsoft YaHei UI", 9f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(160, 168, 184)))
                    e.Graphics.DrawString("beta 1.8.0 · 作者 YakuYo · Apache-2.0", f, b, 30, 58);
            };
            Controls.Add(header);

            Label intro = new Label();
            intro.AutoSize = false;
            intro.Location = new Point(28, 108);
            intro.Size = new Size(584, 66);
            intro.BackColor = Color.Transparent;
            intro.ForeColor = Ink;
            intro.Text = "将安装到当前用户目录（无需管理员），并创建开始菜单/桌面快捷方式。\n"
                + "开源许可：允许商用、修改、再分发；分发时保留 NOTICE 与许可证；衍生作品不强制开源。";
            Controls.Add(intro);

            Label lp = new Label();
            lp.AutoSize = false;
            lp.Location = new Point(28, 186);
            lp.Size = new Size(584, 20);
            lp.BackColor = Color.Transparent;
            lp.ForeColor = Dim;
            lp.Text = "安装路径（建议默认；便携应用需要可写目录）";
            Controls.Add(lp);

            _path = new TextBox();
            _path.Location = new Point(28, 210);
            _path.Size = new Size(500, 26);
            _path.Text = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Programs\AudioHub");
            Controls.Add(_path);

            Button browse = new Button();
            browse.Text = "浏览…";
            browse.Location = new Point(536, 209);
            browse.Size = new Size(76, 28);
            browse.FlatStyle = FlatStyle.Flat;
            browse.FlatAppearance.BorderColor = Border;
            browse.BackColor = Card;
            browse.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.SelectedPath = _path.Text;
                    if (d.ShowDialog(this) == DialogResult.OK) _path.Text = d.SelectedPath;
                }
            };
            Controls.Add(browse);

            _desktop = new CheckBox();
            _desktop.Text = "创建桌面快捷方式";
            _desktop.Location = new Point(28, 250);
            _desktop.Size = new Size(220, 24);
            _desktop.Checked = true;
            _desktop.BackColor = Color.Transparent;
            Controls.Add(_desktop);

            _launch = new CheckBox();
            _launch.Text = "安装完成后启动 AudioHub";
            _launch.Location = new Point(260, 250);
            _launch.Size = new Size(260, 24);
            _launch.Checked = true;
            _launch.BackColor = Color.Transparent;
            Controls.Add(_launch);

            _agree = new CheckBox();
            _agree.Text = "我已阅读 README 与开源许可证，并了解作者署名和第三方许可证要求";
            _agree.Location = new Point(28, 282);
            _agree.Size = new Size(584, 24);
            _agree.BackColor = Color.Transparent;
            Controls.Add(_agree);

            Button readme = MakeButton("阅读 README", 120);
            readme.Location = new Point(28, 320);
            readme.Click += delegate { Installer.OpenDoc("README.md"); };
            Controls.Add(readme);

            Button license = MakeButton("开源许可证", 110);
            license.Location = new Point(156, 320);
            license.Click += delegate { Installer.OpenDoc("LICENSE"); };
            Controls.Add(license);

            _install = MakeButton("安装", 120);
            _install.Location = new Point(492, 320);
            _install.BackColor = Accent;
            _install.ForeColor = Color.White;
            _install.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _install.Click += delegate { DoInstall(); };
            Controls.Add(_install);
            AcceptButton = _install;

            Button cancel = MakeButton("取消", 90);
            cancel.Location = new Point(390, 320);
            cancel.Click += delegate { Close(); };
            Controls.Add(cancel);

            _status = new Label();
            _status.AutoSize = false;
            _status.Location = new Point(28, 370);
            _status.Size = new Size(584, 20);
            _status.BackColor = Color.Transparent;
            _status.ForeColor = Dim;
            _status.Text = "等待安装";
            Controls.Add(_status);

            _bar = new ProgressBar();
            _bar.Location = new Point(28, 396);
            _bar.Size = new Size(584, 8);
            _bar.Style = ProgressBarStyle.Marquee;
            _bar.MarqueeAnimationSpeed = 30;
            _bar.Visible = false;
            Controls.Add(_bar);

            Label foot = new Label();
            foot.AutoSize = false;
            foot.Location = new Point(28, 424);
            foot.Size = new Size(584, 52);
            foot.BackColor = Color.Transparent;
            foot.ForeColor = Dim;
            foot.Font = new Font("Microsoft YaHei UI", 8.2f);
            foot.Text = "安装包内含 README、LICENSE、NOTICE、THIRD_PARTY_LICENSES.md 与 licenses/。\n"
                + "卸载：开始菜单 → AudioHub → 卸载 AudioHub，或 Windows 设置 → 应用。";
            Controls.Add(foot);
        }

        static Button MakeButton(string text, int w)
        {
            Button b = new Button();
            b.Text = text;
            b.Size = new Size(w, 34);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Border;
            b.BackColor = Card;
            b.ForeColor = Ink;
            b.Cursor = Cursors.Hand;
            return b;
        }

        void DoInstall()
        {
            if (!_agree.Checked)
            {
                MessageBox.Show(this, "请先阅读 README 和开源许可证，并勾选确认。", "AudioHub",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string dir;
            try { dir = Path.GetFullPath(_path.Text.Trim()); }
            catch { MessageBox.Show(this, "安装路径无效。", "AudioHub"); return; }
            if (dir.Length <= 3)
            {
                MessageBox.Show(this, "请不要安装到磁盘根目录。", "AudioHub");
                return;
            }
            if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "AudioHub.exe")))
            {
                DialogResult r = MessageBox.Show(this, "目标目录已有 AudioHub，是否覆盖安装？", "AudioHub",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) return;
            }
            try
            {
                Installer.KillRunning(dir);
                _install.Enabled = false;
                _bar.Visible = true;
                _status.Text = "正在安装…";
                Application.DoEvents();
                Installer.Extract(dir);
                Installer.RegisterUninstall(dir);
                Installer.CreateShortcuts(dir, _desktop.Checked);
                _status.Text = "安装完成";
                Application.DoEvents();
                MessageBox.Show(this, "AudioHub 已安装到：\n" + dir, "安装完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (_launch.Checked)
                {
                    try { Process.Start(new ProcessStartInfo(Path.Combine(dir, "AudioHub.exe")) { WorkingDirectory = dir, UseShellExecute = true }); }
                    catch { }
                }
                Close();
            }
            catch (Exception ex)
            {
                _status.Text = "安装失败";
                _bar.Visible = false;
                _install.Enabled = true;
                MessageBox.Show(this, ex.Message, "安装失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
