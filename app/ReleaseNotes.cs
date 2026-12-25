using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AudioHub
{
    /// <summary>从 CHANGELOG 读取当前版本的更新内容，供启动声明页展示。</summary>
    static class ReleaseNotes
    {
        public static string Load(string version)
        {
            foreach (string path in Candidates())
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    string text = File.ReadAllText(path, Encoding.UTF8);
                    string section = Extract(text, version);
                    if (!string.IsNullOrEmpty(section)) return section;
                }
                catch { }
            }
            return "";
        }

        static string[] Candidates()
        {
            string exeDir = Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath);
            return new string[]
            {
                Path.Combine(exeDir, "CHANGELOG.md"),
                Path.Combine(exeDir, "github", "CHANGELOG.md"),
                Path.Combine(AppPaths.BaseDir, "CHANGELOG.md"),
                Path.Combine(AppPaths.BaseDir, "github", "CHANGELOG.md"),
                Path.Combine(AppPaths.BaseDir, "tools", "github", "CHANGELOG.md")
            };
        }

        static string Extract(string text, string version)
        {
            string v = (version ?? "").Trim();
            if (v.StartsWith("beta ", StringComparison.OrdinalIgnoreCase))
                v = v.Substring(5);
            if (v.Length == 0) return "";
            Match m = Regex.Match(text,
                @"(?ms)^##\s+(?:beta\s+)?" + Regex.Escape(v) + @"\s*$(.*?)(?=^##\s+|\z)");
            if (!m.Success) return "";
            StringBuilder b = new StringBuilder();
            foreach (string raw in m.Groups[1].Value.Replace("\r", "").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Trim().Length == 0) continue;
                if (line.StartsWith(">")) continue;
                if (line.StartsWith("###")) continue;
                if (line.Trim() == "---") continue;
                b.AppendLine(line.Trim());
                if (b.Length > 4500) break;
            }
            return b.ToString().Trim();
        }
    }
}
