using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace AudioHub
{
    /// <summary>Android 11+ 无线调试二维码：WIFI:T:ADB;S:&lt;service&gt;;P:&lt;code&gt;;</summary>
    static class QrPairing
    {
        public class Data
        {
            public string Service = "";
            public string Code = "";
        }

        public static bool Parse(string payload, out Data data, out string error)
        {
            data = null;
            error = "";
            if (string.IsNullOrEmpty(payload) || !payload.TrimStart().StartsWith("WIFI:", StringComparison.OrdinalIgnoreCase))
            {
                error = "不是 Android 无线调试二维码（应以 WIFI: 开头）。";
                return false;
            }
            string body = payload.Trim();
            if (body.StartsWith("WIFI:", StringComparison.OrdinalIgnoreCase)) body = body.Substring(5);
            List<string> tokens = SplitEscaped(body, ';');
            Dictionary<string, string> fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string token in tokens)
            {
                int idx = IndexUnescaped(token, ':');
                if (idx <= 0) continue;
                string k = token.Substring(0, idx).Trim();
                string v = Unescape(token.Substring(idx + 1));
                fields[k] = v;
            }
            string type, service, code;
            if (!fields.TryGetValue("T", out type) || !type.Equals("ADB", StringComparison.OrdinalIgnoreCase))
            {
                error = "二维码类型不是 ADB。";
                return false;
            }
            if (!fields.TryGetValue("S", out service) || service.Length == 0)
            {
                error = "二维码缺少服务名 S。";
                return false;
            }
            if (!fields.TryGetValue("P", out code) || code.Length == 0)
            {
                error = "二维码缺少配对码 P。";
                return false;
            }
            data = new Data();
            data.Service = service;
            data.Code = code;
            return true;
        }

        /// <summary>从 adb mdns services 中找对应服务，返回 host:port。</summary>
        public static string FindService(string serviceName, string serviceType)
        {
            string text = Adb.Run("mdns services", 7000);
            if (string.IsNullOrEmpty(text)) return "";
            string want = Normalize(serviceName);
            string fallback = "";
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || !line.Contains(serviceType)) continue;
                Match m = Regex.Match(line, @"(\d{1,3}(?:\.\d{1,3}){3}:\d+)");
                if (!m.Success) continue;
                string addr = m.Groups[1].Value;
                string head = line.Substring(0, line.IndexOf(serviceType, StringComparison.OrdinalIgnoreCase)).Trim();
                if (fallback.Length == 0) fallback = addr;
                if (head.Length > 0 && (Normalize(head).Contains(want) || want.Contains(Normalize(head))))
                    return addr;
            }
            return fallback;
        }

        public static string FindConnectService()
        {
            string text = Adb.Run("mdns services", 7000);
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (!line.Contains("_adb-tls-connect._tcp")) continue;
                Match m = Regex.Match(line, @"(\d{1,3}(?:\.\d{1,3}){3}:\d+)");
                if (m.Success) return m.Groups[1].Value;
            }
            return "";
        }

        static string Normalize(string s)
        {
            s = (s ?? "").Trim().TrimEnd('.');
            if (s.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 6);
            if (s.EndsWith("._adb-tls-pairing._tcp", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 24);
            return s.TrimEnd('.');
        }

        static List<string> SplitEscaped(string s, char sep)
        {
            List<string> list = new List<string>();
            StringBuilder b = new StringBuilder();
            bool esc = false;
            foreach (char c in s)
            {
                if (esc) { b.Append(c); esc = false; continue; }
                if (c == '\\') { esc = true; continue; }
                if (c == sep) { list.Add(b.ToString()); b.Length = 0; continue; }
                b.Append(c);
            }
            if (b.Length > 0) list.Add(b.ToString());
            return list;
        }

        static int IndexUnescaped(string s, char c)
        {
            bool esc = false;
            for (int i = 0; i < s.Length; i++)
            {
                if (esc) { esc = false; continue; }
                if (s[i] == '\\') { esc = true; continue; }
                if (s[i] == c) return i;
            }
            return -1;
        }

        static string Unescape(string s)
        {
            StringBuilder b = new StringBuilder();
            bool esc = false;
            foreach (char c in s)
            {
                if (esc) { b.Append(c); esc = false; }
                else if (c == '\\') esc = true;
                else b.Append(c);
            }
            return b.ToString();
        }
    }
}
