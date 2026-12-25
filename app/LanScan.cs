using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace AudioHub
{
    /// <summary>局域网 ADB tcpip 端口扫描：只探当前网段的 5555，不做全端口扫描。</summary>
    static class LanScan
    {
        public const int AdbTcpPort = 5555;

        public static List<string> FindAdbTcp(List<NetIface> interfaces)
        {
            List<string> result = new List<string>();
            HashSet<string> candidates = new HashSet<string>();
            foreach (NetIface f in interfaces)
            {
                IPAddress addr;
                if (f == null || string.IsNullOrEmpty(f.LocalIp) || !IPAddress.TryParse(f.LocalIp, out addr))
                    continue;
                // 只扫本机所在 /24，避免 /16 或 VPN 网段把扫描扩大到几万台主机。
                uint ip = Net.IpToUInt(addr);
                uint network = ip & 0xFFFFFF00u;
                for (uint h = 1; h <= 254; h++)
                {
                    uint v = network + h;
                    if (v == ip) continue;
                    string s = new IPAddress(new byte[]
                    {
                        (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v
                    }).ToString();
                    candidates.Add(s);
                }
            }
            if (candidates.Count == 0) return result;

            object gate = new object();
            List<Task> tasks = new List<Task>();
            foreach (string s in candidates)
            {
                string host = s;
                tasks.Add(Task.Run(delegate
                {
                    if (Probe(host, AdbTcpPort, 180))
                    {
                        lock (gate) result.Add(host);
                    }
                }));
            }
            try { Task.WaitAll(tasks.ToArray(), 8000); } catch { }
            result.Sort();
            return result;
        }

        static bool Probe(string host, int port, int timeoutMs)
        {
            TcpClient c = null;
            try
            {
                c = new TcpClient();
                IAsyncResult ar = c.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
                c.EndConnect(ar);
                return c.Connected;
            }
            catch { return false; }
            finally
            {
                try { if (c != null) c.Close(); } catch { }
            }
        }
    }
}
