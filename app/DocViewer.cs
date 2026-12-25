using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace AudioHub
{
    /// <summary>
    /// 内置只读文档查看器。避免依赖 .md/LICENSE 的系统文件关联，
    /// 也避免点按钮后弹出外部程序导致窗口卡住。
    /// </summary>
    public class DocViewer : Form
    {
        readonly RichTextBox _text;

        public static void Show(IWin32Window owner, string title, string path)
        {
            if (!File.Exists(path))
            {
                MessageBox.Show("找不到文档：\n" + path, "AudioHub",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (DocViewer f = new DocViewer(title, path))
            {
                if (owner != null) f.ShowDialog(owner);
                else f.ShowDialog();
            }
        }

        DocViewer(string title, string path)
        {
            Text = title + " · AudioHub";
            ClientSize = new Size(800, 620);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            KeyPreview = true;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 72;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(Ui.HeaderBg)) e.Graphics.FillRectangle(b, 0, 0, header.Width, 72);
                using (SolidBrush b = new SolidBrush(Ui.Accent)) e.Graphics.FillRectangle(b, 0, 0, 6, 72);
                using (Font f = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.White))
                    e.Graphics.DrawString(title, f, b, 26, 14);
                using (Font f = new Font("Microsoft YaHei UI", 8.5f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(175, 182, 195)))
                    e.Graphics.DrawString(path, f, b, 28, 46);
            };
            Controls.Add(header);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(18, 14, 18, 8);
            body.BackColor = Ui.Bg;
            Controls.Add(body);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 54;
            footer.BackColor = Ui.Bg;
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Ui.CardBorder))
                    e.Graphics.DrawLine(p, 18, 0, footer.Width - 18, 0);
            };
            Controls.Add(footer);

            _text = new RichTextBox();
            _text.Dock = DockStyle.Fill;
            _text.ReadOnly = true;
            _text.BorderStyle = BorderStyle.None;
            _text.BackColor = Ui.Card;
            _text.ForeColor = Ui.Text;
            _text.Font = new Font("Microsoft YaHei UI", 9.5f);
            _text.WordWrap = true;
            _text.DetectUrls = false;
            _text.ScrollBars = RichTextBoxScrollBars.Vertical;
            try { _text.Text = File.ReadAllText(path, Encoding.UTF8); }
            catch (Exception ex) { _text.Text = "读取失败：" + ex.Message; }
            _text.Select(0, 0);
            body.Controls.Add(_text);

            Button close = Ui.MakeButton("关闭", 100, 34);
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Location = new Point(footer.Width - 118, 10);
            close.Click += delegate { Close(); };
            footer.Controls.Add(close);
            footer.Resize += delegate { close.Location = new Point(footer.Width - 118, 10); };
            CancelButton = close;

            Label hint = new Label();
            hint.AutoSize = false;
            hint.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            hint.Location = new Point(20, 16);
            hint.Size = new Size(560, 20);
            hint.ForeColor = Ui.Dim;
            hint.BackColor = Color.Transparent;
            hint.Font = new Font("Microsoft YaHei UI", 8.2f);
            hint.Text = "只读预览；关闭后返回 AudioHub。";
            footer.Controls.Add(hint);

            Shown += delegate { Ui.ApplyScrollTheme(_text); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        }
    }
}
