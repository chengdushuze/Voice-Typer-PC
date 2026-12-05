using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PixelBoardDesktop
{
    public static class RoundHelper
    {
        public static GraphicsPath CreateRoundRect(Rectangle rect, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;
            if (d <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>
    /// Modern Glassmorphic Pill Button with gradient fill, specular top highlight, and crisp hairline border.
    /// </summary>
    public class PillButton : Control
    {
        private Color _fillColor = Color.FromArgb(46, 50, 68);
        private Color _gradientEnd = Color.Empty;
        private Color _borderColor = Color.FromArgb(80, 255, 255, 255);
        private bool _hover;
        private bool _pressed;
        private int _radius = 16;

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; Invalidate(); }
        }

        public Color GradientEndColor
        {
            get { return _gradientEnd; }
            set { _gradientEnd = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _radius; }
            set { _radius = value; Invalidate(); }
        }

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.FromArgb(245, 247, 255);
            Font = new Font("Segoe UI Semibold", 9f);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            if (r.Width <= 0 || r.Height <= 0) return;

            Color c1 = _fillColor;
            Color c2 = (_gradientEnd == Color.Empty) ? ControlPaint.Dark(_fillColor, 0.08f) : _gradientEnd;

            if (!Enabled)
            {
                c1 = Color.FromArgb(40, 42, 54);
                c2 = Color.FromArgb(32, 34, 44);
            }
            else if (_pressed)
            {
                c1 = ControlPaint.Dark(c1, 0.14f);
                c2 = ControlPaint.Dark(c2, 0.14f);
            }
            else if (_hover)
            {
                c1 = ControlPaint.Light(c1, 0.14f);
                c2 = ControlPaint.Light(c2, 0.14f);
            }

            using (GraphicsPath path = RoundHelper.CreateRoundRect(r, _radius))
            using (LinearGradientBrush brush = new LinearGradientBrush(r, c1, c2, 90f))
            {
                e.Graphics.FillPath(brush, path);

                // Subtle glass specular highlight along the top half
                Rectangle topHalf = new Rectangle(r.X + 2, r.Y + 1, r.Width - 4, Math.Max(4, r.Height / 2));
                using (LinearGradientBrush gloss = new LinearGradientBrush(
                    topHalf, Color.FromArgb(36, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                using (GraphicsPath glossPath = RoundHelper.CreateRoundRect(topHalf, Math.Max(4, _radius - 2)))
                {
                    e.Graphics.FillPath(gloss, glossPath);
                }

                if (_borderColor != Color.Transparent)
                {
                    using (Pen pen = new Pen(_borderColor, 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }

            Color textCol = Enabled ? ForeColor : Color.FromArgb(130, 136, 154);
            TextRenderer.DrawText(e.Graphics, Text, Font, r, textCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>
    /// Frosted Glass Card container with translucent gradient and subtle edge highlight.
    /// </summary>
    public class RoundedCard : Panel
    {
        public Color CardColor { get; set; }
        public Color CardBorderColor { get; set; }
        public int CornerRadius { get; set; }

        public RoundedCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            CardColor = Color.FromArgb(24, 26, 36);
            CardBorderColor = Color.FromArgb(70, 255, 255, 255);
            CornerRadius = 18;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            if (r.Width <= 0 || r.Height <= 0) return;

            using (GraphicsPath path = RoundHelper.CreateRoundRect(r, CornerRadius))
            using (LinearGradientBrush brush = new LinearGradientBrush(
                r, CardColor, Color.FromArgb(Math.Max(0, CardColor.R - 4), Math.Max(0, CardColor.G - 4), Math.Max(0, CardColor.B - 2)), 90f))
            using (Pen pen = new Pen(CardBorderColor, 1f))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }
}
