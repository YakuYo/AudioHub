using System;
using System.Collections.Generic;
using System.Diagnostics;
using AudioHub;

// Diagnostic harness: runs the real DeviceScanner.Scan() without the GUI.
// Build:  csc /nologo /out:tools\ScanProbe.exe /r:tools\AudioHub_new.exe tools\app\probe\ScanProbe.cs
// Run from tools\ so AppPaths.BaseDir resolves to tools\AudioHubData.
class ScanProbe
{
    static void Main(string[] args)
    {
        int rounds = 2;
        bool killBetween = false;
        foreach (string a in args)
        {
            if (a == "--kill") killBetween = true;
            else
            {
                int n;
                if (int.TryParse(a, out n)) rounds = n;
            }
        }

        for (int i = 0; i < rounds; i++)
        {
            Stopwatch sw = Stopwatch.StartNew();
            List<DeviceRuntime> ds = DeviceScanner.Scan();
            sw.Stop();
            Console.WriteLine("scan " + i + " took " + sw.ElapsedMilliseconds + "ms, devices=" + ds.Count);
            if (!string.IsNullOrEmpty(DeviceScanner.LastNote))
                Console.WriteLine("  note: " + DeviceScanner.LastNote);
            foreach (DeviceRuntime d in ds)
                Console.WriteLine("  " + d.Model + " | " + d.Market + " | " + d.Serial + " | " + d.State + " | ip=" + d.Ip);

            if (i + 1 < rounds)
            {
                if (killBetween)
                {
                    Console.WriteLine("  [test] killing adb.exe to simulate a dead server ...");
                    Adb.KillProcesses();
                    System.Threading.Thread.Sleep(1000);
                }
                else
                {
                    System.Threading.Thread.Sleep(1500);
                }
            }
        }
    }
}
