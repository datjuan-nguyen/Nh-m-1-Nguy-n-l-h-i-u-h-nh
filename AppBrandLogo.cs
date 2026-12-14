using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace task
{
    public static class AppBrandLogo
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static void DrawLogo(Graphics g, Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            var prevSmooth = g.SmoothingMode;
            var prevPixel = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float pad = Math.Max(1f, bounds.Width * 0.04f);
            RectangleF rect = new RectangleF(
                bounds.X + pad,
                bounds.Y + pad,
                bounds.Width - pad * 2f,
                bounds.Height - pad * 2f);

            float radius = rect.Width * 0.24f;
            using GraphicsPath squircle = CreateRoundedRect(rect, radius);

            using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                rect,
                Color.FromArgb(14, 165, 233),
                Color.FromArgb(29, 78, 216),
                LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(bgBrush, squircle);
            }

            RectangleF shineRect = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height * 0.52f);
            using (LinearGradientBrush shineBrush = new LinearGradientBrush(
                shineRect,
                Color.FromArgb(75, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255),
                LinearGradientMode.Vertical))
            {
                g.FillPath(shineBrush, squircle);
            }

            using (Pen borderPen = new Pen(Color.FromArgb(110, 255, 255, 255), Math.Max(1f, rect.Width * 0.03f)))
            {
                g.DrawPath(borderPen, squircle);
            }

            float cx = rect.X + rect.Width * 0.5f;
            float topY = rect.Y + rect.Height * 0.27f;
            float botY = rect.Y + rect.Height * 0.75f;
            float barW = rect.Width * 0.54f;
            float thick = Math.Max(2f, rect.Width * 0.135f);

            using (Pen shadowPen = new Pen(Color.FromArgb(65, 8, 25, 65), thick)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            })
            {
                float off = Math.Max(1f, rect.Width * 0.03f);
                g.DrawLine(shadowPen, cx - barW * 0.5f, topY + off, cx + barW * 0.5f, topY + off);
                g.DrawLine(shadowPen, cx, topY + off, cx, botY + off);
            }

            using (Pen whitePen = new Pen(Color.White, thick)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            })
            {
                g.DrawLine(whitePen, cx - barW * 0.5f, topY, cx + barW * 0.5f, topY);
                g.DrawLine(whitePen, cx, topY, cx, botY);
            }

            float dotR = thick * 0.52f;
            float dotX = cx + barW * 0.44f;
            float dotY = botY - dotR * 0.15f;
            using (SolidBrush pulseBrush = new SolidBrush(Color.FromArgb(52, 211, 153)))
            {
                g.FillEllipse(pulseBrush, dotX - dotR, dotY - dotR, dotR * 2f, dotR * 2f);
            }

            g.SmoothingMode = prevSmooth;
            g.PixelOffsetMode = prevPixel;
        }

        public static Icon CreateWindowIcon(int size = 64)
        {
            using Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                DrawLogo(g, new Rectangle(0, 0, size, size));
            }
            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using Icon temp = Icon.FromHandle(hIcon);
                return (Icon)temp.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }

        public static void EnsureAppIconFile(string outputPath)
        {
            if (File.Exists(outputPath)) return;

            int[] sizes = { 16, 32, 48, 64, 256 };
            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);

            bw.Write((short)0);
            bw.Write((short)1);
            bw.Write((short)sizes.Length);

            var pngDatas = new List<byte[]>(sizes.Length);
            foreach (int sz in sizes)
            {
                using var bmp = new Bitmap(sz, sz);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    DrawLogo(g, new Rectangle(0, 0, sz, sz));
                }
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                pngDatas.Add(ms.ToArray());
            }

            int offset = 6 + sizes.Length * 16;
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                byte[] data = pngDatas[i];
                bw.Write((byte)(sz >= 256 ? 0 : sz));
                bw.Write((byte)(sz >= 256 ? 0 : sz));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((short)1);
                bw.Write((short)32);
                bw.Write(data.Length);
                bw.Write(offset);
                offset += data.Length;
            }

            foreach (var data in pngDatas)
                bw.Write(data);
        }

        private static GraphicsPath CreateRoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}