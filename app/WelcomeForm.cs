using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace AudioHub
{
    /// <summary>每次启动显示的开源声明 + 当前版本更新内容。</summary>
    public class WelcomeForm : Form
    {
        readonly string _version;
        public bool Accepted { get; private set; }

        public WelcomeForm(string version)
        {
            _version = version;
            Text = "欢迎使用 AudioHub";
            ClientSize = new Size(680, 700);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = true;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 104;
            header.Paint += HeaderPaint;
            Controls.Add(header);

            Panel body = new Panel();
            body.Location = new Point(24, 120);
            body.Size = new Size(632, 430);
            body.BackColor = Ui.Card;
            body.Paint += BodyPaint;
            Controls.Add(body);

            AddLabel(body, "开源软件声明", 24, 14, 14f, FontStyle.Bold, Ui.Text);
            AddLabel(body, "AudioHub 是开源软件，允许商业使用。", 24, 50, 9.5f, FontStyle.Regular, Ui.Text);
            AddLabel(body, "作者：YakuYo     ·     版本：" + _version, 24, 76, 9.5f, FontStyle.Regular, Ui.Text);
            AddLabel(body, "许可证：Apache License 2.0", 24, 102, 9.5f, FontStyle.Regular, Ui.Dim);
            AddLabel(body, "你可以免费使用、修改、再分发，也可以商用。", 24, 136, 9.5f, FontStyle.Regular, Ui.Text);
            AddLabel(body, "分发时请保留 NOTICE 与许可证，并遵守第三方组件许可证。", 24, 162, 9.5f, FontStyle.Regular, Ui.Text);
            AddLabel(body, "我们希望衍生作品也开源，但不强制。", 24, 188, 9.5f, FontStyle.Regular, Ui.Dim);

            Label updateTitle = new Label();
            updateTitle.AutoSize = true;
            updateTitle.Text = "本版更新 · " + _version;
            updateTitle.Location = new Point(24, 228);
            updateTitle.ForeColor = Ui.Text;
            updateTitle.BackColor = Color.Transparent;
            updateTitle.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            body.Controls.Add(updateTitle);

            RichTextBox notes = new RichTextBox();
            notes.Location = new Point(24, 256);
            notes.Size = new Size(584, 152);
            notes.BackColor = Ui.Card;
            notes.ForeColor = Ui.Text;
            notes.BorderStyle = BorderStyle.None;
            notes.ReadOnly = true;
            notes.ScrollBars = RichTextBoxScrollBars.Vertical;
            notes.DetectUrls = false;
            notes.Font = new Font("Microsoft YaHei UI", 9f);
            string update = ReleaseNotes.Load(_version);
            notes.Text = string.IsNullOrEmpty(update)
                ? "本版本的更新说明未找到。\r\n请查看 CHANGELOG.md 或联系作者。"
                : update;
            body.Controls.Add(notes);

            Button btnReadme = Ui.MakeButton("README", 112, 34);
            btnReadme.Location = new Point(24, 568);
            btnReadme.Click += delegate { OpenDoc("README.md"); };
            Controls.Add(btnReadme);

            Button btnLicense = Ui.MakeButton("开源许可证", 104, 34);
            btnLicense.Location = new Point(144, 568);
            btnLicense.Click += delegate { OpenDoc("LICENSE"); };
            Controls.Add(btnLicense);

            Button btnThird = Ui.MakeButton("第三方组件", 112, 34);
            btnThird.Location = new Point(256, 568);
            btnThird.Click += delegate { OpenDoc("THIRD_PARTY_LICENSES.md"); };
            Controls.Add(btnThird);

            Button btnLog = Ui.MakeButton("更新日志", 100, 34);
            btnLog.Location = new Point(376, 568);
            btnLog.Click += delegate { OpenDoc("CHANGELOG.md"); };
            Controls.Add(btnLog);

            Button btnStart = Ui.MakeButton("开始使用", 140, 34);
            btnStart.Location = new Point(492, 568);
            btnStart.BackColor = Ui.Accent;
            btnStart.ForeColor = Color.White;
            btnStart.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            btnStart.Click += delegate
            {
                Accepted = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(btnStart);
            AcceptButton = btnStart;

            LinkLabel qq = new LinkLabel();
            qq.AutoSize = false;
            qq.Location = new Point(24, 614);
            qq.Size = new Size(280, 20);
            qq.BackColor = Color.Transparent;
            qq.LinkColor = Ui.Accent;
            qq.ActiveLinkColor = Ui.Accent;
            qq.Font = new Font("Microsoft YaHei UI", 8.5f);
            qq.Text = "反馈群 QQ：" + CrashReporter.FeedbackQQ + "（复制）";
            qq.LinkClicked += delegate { CrashReporter.CopyQQ(); };
            Controls.Add(qq);

            LinkLabel email = new LinkLabel();
            email.AutoSize = false;
            email.Location = new Point(314, 614);
            email.Size = new Size(320, 20);
            email.BackColor = Color.Transparent;
            email.LinkColor = Ui.Accent;
            email.ActiveLinkColor = Ui.Accent;
            email.Font = new Font("Microsoft YaHei UI", 8.5f);
            email.Text = "邮箱：" + CrashReporter.FeedbackEmail + "（复制）";
            email.LinkClicked += delegate { CrashReporter.CopyEmail(this); };
            Controls.Add(email);

            Label footer = new Label();
            footer.AutoSize = false;
            footer.Location = new Point(24, 654);
            footer.Size = new Size(632, 24);
            footer.BackColor = Color.Transparent;
            footer.ForeColor = Ui.Dim;
            footer.Font = new Font("Microsoft YaHei UI", 8.2f);
            footer.Text = "每次启动都会显示本声明与当前版本的更新内容。点击「开始使用」继续。";
            Controls.Add(footer);
        }

        Label AddLabel(Control parent, string text, int x, int y, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.AutoSize = true;
            l.Text = text;
            l.Location = new Point(x, y);
            l.BackColor = Color.Transparent;
            l.ForeColor = color;
            l.Font = new Font("Microsoft YaHei UI", size, style);
            parent.Controls.Add(l);
            return l;
        }

        void HeaderPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Ui.HeaderBg)) g.FillRectangle(b, 0, 0, Width, 104);
            using (SolidBrush b = new SolidBrush(Ui.Accent)) g.FillRectangle(b, 0, 0, 6, 104);

            using (Font f = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Ui.Text))
                g.DrawString("AudioHub", f, b, 30, 16);
            using (Font f = new Font("Microsoft YaHei UI", 9.5f))
            using (SolidBrush b = new SolidBrush(Ui.Dim))
                g.DrawString("多设备音频汇聚 · 开源声明", f, b, 32, 64);

            Rectangle badge = new Rectangle(480, 26, 176, 30);
            using (GraphicsPath p = Ui.Round(badge, 15))
            using (SolidBrush b = new SolidBrush(Ui.AccentSoft))
                g.FillPath(b, p);
            using (Font f = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Ui.Accent))
            {
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("OPEN SOURCE · Apache-2.0", f, b, badge, sf);
                }
            }
        }

        void BodyPaint(object sender, PaintEventArgs e)
        {
            Control c = (Control)sender;
            using (SolidBrush b = new SolidBrush(Ui.Card)) e.Graphics.FillRectangle(b, 0, 0, c.Width, c.Height);
            using (Pen p = new Pen(Ui.CardBorder)) e.Graphics.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
            using (Pen p = new Pen(Ui.Accent)) e.Graphics.DrawLine(p, 24, 210, 100, 210);
        }

        void OpenDoc(string name)
        {
            string path = ResolveDoc(name);
            if (path == null)
            {
                MessageBox.Show(this,
                    "未找到 " + name + "。\r\n\r\n请确认安装目录中包含 README.md、LICENSE、THIRD_PARTY_LICENSES.md、CHANGELOG.md 和 licenses 文件夹。",
                    "AudioHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string title = name == "README.md" ? "README"
                : (name == "LICENSE" ? "开源许可证"
                : (name == "CHANGELOG.md" ? "更新日志" : "第三方组件"));
            DocViewer.Show(this, title, path);
        }

        static string ResolveDoc(string name)
        {
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string[] paths = new string[]
            {
                Path.Combine(exeDir, name),
                Path.Combine(exeDir, "github", name),
                Path.Combine(AppPaths.BaseDir, name),
                Path.Combine(AppPaths.BaseDir, "github", name),
                Path.Combine(AppPaths.BaseDir, "tools", "github", name)
            };
            foreach (string p in paths)
            {
                if (File.Exists(p)) return p;
            }
            return null;
        }
    }
}
