using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace IconGen;

/// <summary>
/// 生成番茄钟应用图标（多尺寸 app.ico）。纯 GDI+ 逐尺寸绘制，保证小尺寸也清晰。
/// 用法: dotnet run --project tools/IconGen -- <输出 ico 路径>
/// </summary>
internal static class Program
{
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    [STAThread]
    private static int Main(string[] args)
    {
        string output = args.Length > 0
            ? args[0]
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "PomodoroTimer", "Assets", "app.ico"));

        var entries = new List<(int Size, byte[] Data, bool Png)>();
        foreach (int size in Sizes)
        {
            using Bitmap bmp = Render(size);
            if (size >= 256)
            {
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                entries.Add((size, ms.ToArray(), true));
            }
            else
            {
                entries.Add((size, EncodeDib(bmp), false));
            }
        }

        byte[] ico = BuildIco(entries);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllBytes(output, ico);
        Console.WriteLine($"OK -> {output} ({ico.Length} bytes, {entries.Count} sizes)");
        return 0;
    }

    /// <summary>绘制指定边长的图标位图（32bpp ARGB，透明背景）。</summary>
    private static Bitmap Render(int s)
    {
        var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        float f = s;

        // ---------- 1) 圆角深色底板 ----------
        var plate = new RectangleF(f * 0.055f, f * 0.055f, f * 0.89f, f * 0.89f);
        using (var platePath = RoundRect(plate, f * 0.21f))
        using (var plateBrush = new LinearGradientBrush(
                   new PointF(0, plate.Top), new PointF(0, plate.Bottom),
                   Color.FromArgb(255, 44, 48, 56), Color.FromArgb(255, 19, 21, 26)))
        {
            g.FillPath(plateBrush, platePath);
            // 顶部内高光描边，增加玻璃质感
            using var edge = new Pen(Color.FromArgb(34, 255, 255, 255), Math.Max(1f, f * 0.012f));
            g.DrawPath(edge, platePath);
        }

        // ---------- 2) 番茄果体 ----------
        float cx = f * 0.5f;
        float cy = f * 0.595f;
        float rx = f * 0.315f;
        float ry = f * 0.285f;
        var body = new RectangleF(cx - rx, cy - ry, rx * 2, ry * 2);

        using (var bodyPath = new GraphicsPath())
        {
            bodyPath.AddEllipse(body);
            // 斜向渐变模拟受光
            using var bodyBrush = new LinearGradientBrush(
                new PointF(body.Left, body.Top), new PointF(body.Right, body.Bottom),
                Color.FromArgb(255, 255, 138, 110), Color.FromArgb(255, 214, 55, 66));
            g.FillPath(bodyBrush, bodyPath);

            // 底部环境暗部
            using var shadePath = new GraphicsPath();
            shadePath.AddEllipse(new RectangleF(cx - rx * 0.85f, cy + ry * 0.05f, rx * 1.7f, ry * 0.98f));
            using var shadeBrush = new LinearGradientBrush(
                new PointF(0, cy), new PointF(0, cy + ry),
                Color.FromArgb(0, 120, 20, 36), Color.FromArgb(70, 120, 20, 36));
            g.FillPath(shadeBrush, shadePath);
            // 重新压一遍轮廓，避免暗部溢出
            using var rim = new Pen(Color.FromArgb(255, 214, 55, 66), Math.Max(1f, f * 0.02f)) { Alignment = PenAlignment.Inset };
            g.DrawPath(rim, bodyPath);
        }

        // ---------- 3) 高光 ----------
        if (s >= 24)
        {
            using var hlBrush = new SolidBrush(Color.FromArgb(96, 255, 255, 255));
            using var hlPath = new GraphicsPath();
            var hlRect = new RectangleF(cx - rx * 0.62f, cy - ry * 0.70f, rx * 0.62f, ry * 0.40f);
            hlPath.AddEllipse(hlRect);
            using var m = new Matrix();
            m.RotateAt(-32f, new PointF(cx - rx * 0.32f, cy - ry * 0.48f));
            hlPath.Transform(m);
            g.FillPath(hlBrush, hlPath);

            using var hl2 = new SolidBrush(Color.FromArgb(46, 255, 255, 255));
            g.FillEllipse(hl2, cx - rx * 0.80f, cy - ry * 0.15f, rx * 0.20f, ry * 0.42f);
        }

        // ---------- 4) 绿色萼片（五角星状） ----------
        float topY = cy - ry * 0.98f; // 果体顶部
        float tx = cx, ty = topY + f * 0.035f;
        float outer = f * 0.170f;
        float inner = f * 0.058f;
        using (var star = new GraphicsPath())
        {
            var pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double ang = (-90 + i * 36) * Math.PI / 180.0;
                float rad = (i % 2 == 0) ? outer : inner;
                // 纵向略压扁，贴合番茄顶部
                pts[i] = new PointF(tx + (float)(Math.Cos(ang) * rad), ty + (float)(Math.Sin(ang) * rad * 0.78));
            }
            star.AddPolygon(pts);
            using var leafBrush = new LinearGradientBrush(
                new PointF(0, ty - outer), new PointF(0, ty + outer),
                Color.FromArgb(255, 84, 221, 150), Color.FromArgb(255, 22, 150, 96));
            g.FillPath(leafBrush, star);

            // 叶片中间高光（小尺寸省略）
            if (s >= 32)
            {
                using var vein = new Pen(Color.FromArgb(90, 190, 255, 220), Math.Max(1f, f * 0.014f))
                { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(vein, tx, ty, tx - outer * 0.62f, ty + outer * 0.14f);
                g.DrawLine(vein, tx, ty, tx + outer * 0.62f, ty + outer * 0.14f);
                g.DrawLine(vein, tx, ty, tx, ty + outer * 0.52f);
            }
        }

        // ---------- 5) 茎（果蒂） ----------
        using (var stem = new Pen(Color.FromArgb(255, 36, 166, 108), Math.Max(1.6f, f * 0.062f)))
        {
            stem.StartCap = LineCap.Round;
            stem.EndCap = LineCap.Round;
            g.DrawLine(stem, tx, ty + f * 0.012f, tx + f * 0.012f, ty - f * 0.105f);
        }
        if (s >= 32)
        {
            using var stemLight = new Pen(Color.FromArgb(120, 120, 240, 180), Math.Max(1f, f * 0.018f))
            { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(stemLight, tx - f * 0.010f, ty - f * 0.02f, tx, ty - f * 0.088f);
        }

        return bmp;
    }

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>编码为 ICO 内嵌的 32bpp DIB（BITMAPINFOHEADER + BGRA 自底向上 + AND 掩码）。</summary>
    private static byte[] EncodeDib(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        var pixels = new byte[w * h * 4];
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; y++)
            {
                IntPtr row = IntPtr.Add(data.Scan0, y * data.Stride);
                System.Runtime.InteropServices.Marshal.Copy(row, pixels, y * w * 4, w * 4);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        int maskStride = ((w + 31) / 32) * 4;
        int maskSize = maskStride * h;
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        // BITMAPINFOHEADER
        bw.Write(40);
        bw.Write(w);
        bw.Write(h * 2);            // 高度含 XOR + AND
        bw.Write((short)1);
        bw.Write((short)32);
        bw.Write(0);                // BI_RGB
        bw.Write(w * h * 4 + maskSize);
        bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);

        // XOR 位图（自底向上，BGRA）
        for (int y = h - 1; y >= 0; y--)
            bw.Write(pixels, y * w * 4, w * 4);

        // AND 掩码（alpha 为 0 的像素置 1）
        var mask = new byte[maskSize];
        for (int y = 0; y < h; y++)
        {
            int srcY = h - 1 - y;
            for (int x = 0; x < w; x++)
            {
                byte a = pixels[(srcY * w + x) * 4 + 3];
                if (a == 0)
                    mask[y * maskStride + (x / 8)] |= (byte)(0x80 >> (x % 8));
            }
        }
        bw.Write(mask);
        bw.Flush();
        return ms.ToArray();
    }

    private static byte[] BuildIco(List<(int Size, byte[] Data, bool Png)> entries)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write((short)0);
        bw.Write((short)1);
        bw.Write((short)entries.Count);

        int offset = 6 + 16 * entries.Count;
        foreach (var e in entries)
        {
            bw.Write((byte)(e.Size >= 256 ? 0 : e.Size));
            bw.Write((byte)(e.Size >= 256 ? 0 : e.Size));
            bw.Write((byte)0);
            bw.Write((byte)0);
            bw.Write((short)1);
            bw.Write((short)32);
            bw.Write(e.Data.Length);
            bw.Write(offset);
            offset += e.Data.Length;
        }
        foreach (var e in entries)
            bw.Write(e.Data);
        bw.Flush();
        return ms.ToArray();
    }
}
