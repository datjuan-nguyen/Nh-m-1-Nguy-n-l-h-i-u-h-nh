using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace task
{
    public class RoundedContainer : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Radius { get; set; } = 12;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color FillColor { get; set; } = Color.FromArgb(31, 33, 40);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = Color.FromArgb(52, 56, 68);

        public RoundedContainer()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var p = ThemeManager.CurrentPalette;
            Color parentBg = Parent?.BackColor ?? p.BgBase;
            using (SolidBrush clear = new SolidBrush(parentBg))
                g.FillRectangle(clear, ClientRectangle);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1f), Math.Max(1f, Height - 1f));
            using GraphicsPath path = CreateRoundedPath(rect, Radius);

            using (SolidBrush fill = new SolidBrush(FillColor))
                g.FillPath(fill, path);

            if (BorderColor != Color.Transparent)
            {
                using Pen border = new Pen(BorderColor, 1f);
                g.DrawPath(border, path);
            }
        }

        public static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Max(1f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
            float d = r * 2f;

            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }
    }

    public class ApplePillButton : Button
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Radius { get; set; } = 9;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color NormalColor { get; set; } = Color.FromArgb(38, 41, 50);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color HoverColor { get; set; } = Color.FromArgb(46, 50, 61);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = Color.FromArgb(52, 56, 68);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color TextColor { get; set; } = Color.FromArgb(242, 244, 248);

        private bool _isHovered = false;

        public ApplePillButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var pal = ThemeManager.CurrentPalette;
            Color parentBg = Parent?.BackColor ?? pal.BgBase;
            using (SolidBrush clear = new SolidBrush(parentBg))
                g.FillRectangle(clear, ClientRectangle);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1f), Math.Max(1f, Height - 1f));
            using GraphicsPath path = RoundedContainer.CreateRoundedPath(rect, Radius);

            Color fillCol = _isHovered ? HoverColor : NormalColor;
            using (SolidBrush bg = new SolidBrush(fillCol))
                g.FillPath(bg, path);

            if (BorderColor != Color.Transparent)
            {
                using Pen pen = new Pen(BorderColor, 1f);
                g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    public class SmoothGridView : DataGridView
    {
        public SmoothGridView()
        {
            DoubleBuffered = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer,
                true);
        }
    }

    public class ScientificChartBox : Control
    {
        private float[] _data = Array.Empty<float>();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color AccentColor { get; set; } = Color.FromArgb(10, 132, 255);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Unit { get; set; } = "";

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float FixedMaxScale { get; set; } = 0f;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SampleIntervalSeconds { get; set; } = 1;

        public ScientificChartBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        public void SetData(float[] values)
        {
            _data = values ?? Array.Empty<float>();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.CurrentPalette;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush outerBg = new SolidBrush(p.BgCard))
                g.FillRectangle(outerBg, ClientRectangle);

            int leftMargin = 56;
            int rightMargin = 14;
            int topMargin = 10;
            int bottomMargin = 22;

            Rectangle plot = new Rectangle(
                leftMargin,
                topMargin,
                Math.Max(20, Width - leftMargin - rightMargin),
                Math.Max(20, Height - topMargin - bottomMargin));

            using (SolidBrush plotBg = new SolidBrush(p.PlotBg))
                g.FillRectangle(plotBg, plot);

            float maxVal = FixedMaxScale > 0f
                ? FixedMaxScale
                : Math.Max(10f, (_data.Length > 0 ? _data.Max() : 0f) * 1.2f);

            using (Pen gridPen = new Pen(p.GridLine, 1f) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(gridPen, plot.Left, plot.Top, plot.Right, plot.Top);
                g.DrawLine(gridPen, plot.Left, plot.Top + plot.Height / 2f, plot.Right, plot.Top + plot.Height / 2f);
                g.DrawLine(gridPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
                g.DrawLine(gridPen, plot.Left + plot.Width / 2f, plot.Top, plot.Left + plot.Width / 2f, plot.Bottom);
            }

            Font labelFont = GoogleFonts.Sans(8f, FontStyle.Regular);
            string suffix = string.IsNullOrWhiteSpace(Unit) ? "" : $" {Unit}";

            TextRenderer.DrawText(g, $"{maxVal:0}{suffix}", labelFont, new Rectangle(0, topMargin - 4, leftMargin - 6, 16), p.TextChartLabel, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, $"{maxVal / 2f:0}{suffix}", labelFont, new Rectangle(0, plot.Top + plot.Height / 2 - 8, leftMargin - 6, 16), p.TextChartLabel, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, $"0{suffix}", labelFont, new Rectangle(0, plot.Bottom - 12, leftMargin - 6, 16), p.TextChartLabel, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            int totalSec = Math.Max(1, (_data.Length - 1) * SampleIntervalSeconds);
            TextRenderer.DrawText(g, $"-{totalSec}s", labelFont, new Point(plot.Left, plot.Bottom + 4), p.TextChartLabel);
            TextRenderer.DrawText(g, $"-{totalSec / 2}s", labelFont, new Point(plot.Left + plot.Width / 2 - 14, plot.Bottom + 4), p.TextChartLabel);
            TextRenderer.DrawText(g, "Hiện tại", labelFont, new Point(plot.Right - 42, plot.Bottom + 4), p.TextChartLabel);

            if (_data.Length > 1)
            {
                PointF[] pts = new PointF[_data.Length];
                float dx = (float)plot.Width / (_data.Length - 1);
                int peakIdx = 0;
                float peakVal = float.MinValue;

                for (int i = 0; i < _data.Length; i++)
                {
                    float norm = Math.Clamp(_data[i] / Math.Max(maxVal, 0.0001f), 0f, 1f);
                    pts[i] = new PointF(plot.Left + i * dx, plot.Bottom - norm * plot.Height);

                    if (_data[i] > peakVal)
                    {
                        peakVal = _data[i];
                        peakIdx = i;
                    }
                }

                using (GraphicsPath area = new GraphicsPath())
                {
                    area.AddLines(pts);
                    area.AddLine(pts[^1].X, plot.Bottom, pts[0].X, plot.Bottom);
                    area.CloseFigure();
                    using SolidBrush fill = new SolidBrush(Color.FromArgb(p.IsDark ? 42 : 28, AccentColor));
                    g.FillPath(fill, area);
                }

                using (Pen linePen = new Pen(AccentColor, 2f))
                    g.DrawLines(linePen, pts);

                PointF last = pts[^1];
                using SolidBrush dotBrush = new SolidBrush(AccentColor);
                using Pen ringPen = new Pen(p.PlotBg, 2f);
                g.FillEllipse(dotBrush, last.X - 4, last.Y - 4, 8, 8);
                g.DrawEllipse(ringPen, last.X - 4, last.Y - 4, 8, 8);

                if (peakVal > 0f)
                {
                    PointF pk = pts[peakIdx];
                    string peakText = $"Đỉnh: {peakVal:0.0}{suffix}";
                    Size sz = TextRenderer.MeasureText(peakText, GoogleFonts.Sans(8f, FontStyle.Bold));
                    int tx = Math.Clamp((int)pk.X - sz.Width / 2, plot.Left + 4, plot.Right - sz.Width - 4);
                    int ty = Math.Clamp((int)pk.Y - sz.Height - 6, plot.Top + 4, plot.Bottom - sz.Height - 4);
                    TextRenderer.DrawText(g, peakText, GoogleFonts.Sans(8f, FontStyle.Bold), new Point(tx, ty), p.AccentOrange);
                }
            }

            using (Pen borderPen = new Pen(p.StrokeColor, 1f))
                g.DrawRectangle(borderPen, plot);
        }
    }
}