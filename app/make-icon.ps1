param(
    [Parameter(Mandatory=$true)][string]$Png,
    [Parameter(Mandatory=$true)][string]$Ico
)

Add-Type -AssemblyName System.Drawing

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class IcoTool
{
    static byte[] Dib(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height, stride = w * 4;
        byte[] pixels = new byte[stride * h];
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, (h - 1 - y) * stride, stride);
        bmp.UnlockBits(data);
        int andStride = ((w + 31) / 32) * 4;
        byte[] and = new byte[andStride * h];
        MemoryStream ms = new MemoryStream();
        BinaryWriter bw = new BinaryWriter(ms);
        bw.Write(40); bw.Write(w); bw.Write(h * 2);
        bw.Write((short)1); bw.Write((short)32);
        bw.Write(0); bw.Write(w * h * 4);
        bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
        bw.Write(pixels); bw.Write(and); bw.Flush();
        return ms.ToArray();
    }

    public static Rectangle AlphaBounds(Bitmap src)
    {
        int minX = src.Width, minY = src.Height, maxX = 0, maxY = 0;
        for (int y = 0; y < src.Height; y += 2)
            for (int x = 0; x < src.Width; x += 2)
                if (src.GetPixel(x, y).A > 8)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
        if (maxX <= minX || maxY <= minY) return new Rectangle(0, 0, src.Width, src.Height);
        return Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
    }

    public static void Build(string pngPath, string icoPath, bool trim)
    {
        using (Bitmap raw = new Bitmap(pngPath))
        {
            Bitmap src = raw;
            if (trim)
            {
                Rectangle b = AlphaBounds(raw);
                src = raw.Clone(b, PixelFormat.Format32bppArgb);
            }
            int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };
            List<byte[]> imgs = new List<byte[]>();
            foreach (int s in sizes)
            {
                using (Bitmap bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.Clear(Color.Transparent);
                        double scale = Math.Min((double)s / src.Width, (double)s / src.Height);
                        int w = (int)Math.Round(src.Width * scale);
                        int h = (int)Math.Round(src.Height * scale);
                        g.DrawImage(src, (s - w) / 2, (s - h) / 2, w, h);
                    }
                    imgs.Add(Dib(bmp));
                }
            }
            if (!ReferenceEquals(src, raw)) src.Dispose();

            MemoryStream ms = new MemoryStream();
            BinaryWriter bw = new BinaryWriter(ms);
            bw.Write((ushort)0); bw.Write((ushort)1); bw.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)0); bw.Write((byte)1);
                bw.Write((ushort)1); bw.Write((ushort)32);
                bw.Write((uint)imgs[i].Length);
                bw.Write((uint)offset);
                offset += imgs[i].Length;
            }
            foreach (byte[] b in imgs) bw.Write(b);
            bw.Flush();
            File.WriteAllBytes(icoPath, ms.ToArray());
        }
    }
}
"@

[IcoTool]::Build($Png, $Ico, $true)
Write-Host ("icon written: " + $Ico + " (" + [math]::Round((Get-Item $Ico).Length / 1KB, 1) + " KB)")
