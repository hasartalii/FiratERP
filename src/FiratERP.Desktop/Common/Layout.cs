using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace FiratERP.Desktop.Common
{
    /// <summary>Beyaz, yuvarlak köşeli kart zemini (saf WinForms, DevExpress temasından bağımsız).</summary>
    public class RoundedPanel : Panel
    {
        public int Radius { get; set; } = 12;
        public Color Fill { get; set; } = Theme.Surface;
        public Color? FillBottom { get; set; }
        public Color BorderColor { get; set; } = Theme.Border;
        public float BorderWidth { get; set; } = 1f;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Padding = new Padding(16);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = Theme.RoundRect(r, Radius);
            using Brush b = FillBottom.HasValue
                ? new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), Fill, FillBottom.Value, 90f)
                : new SolidBrush(Fill);
            g.FillPath(b, path);
            if (BorderWidth > 0)
            {
                using var pen = new Pen(BorderColor, BorderWidth);
                g.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Üst kontrolün zeminini kopyala (şeffaf köşeler için).
            if (Parent != null)
            {
                using var b = new SolidBrush(Parent.BackColor == Color.Transparent ? Theme.Canvas : Parent.BackColor);
                e.Graphics.FillRectangle(b, ClientRectangle);
            }
        }
    }

    /// <summary>Çocukları dikey dizer. Yükseklik sabit (px) veya kalan alanı dolduracak şekilde verilir.</summary>
    public class VStack : Panel
    {
        private readonly List<(Control C, int Height, bool Fill)> _items = new();
        public int Gap { get; set; } = 14;

        public VStack()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Theme.Canvas;
        }

        public VStack Add(Control c, int height)
        {
            _items.Add((c, height, false)); Controls.Add(c); PerformLayout(); return this;
        }

        public VStack AddFill(Control c, int minHeight = 200)
        {
            _items.Add((c, minHeight, true)); Controls.Add(c); PerformLayout(); return this;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            var inner = DisplayRectangle;
            int x = Padding.Left, w = Math.Max(0, inner.Width - Padding.Horizontal);
            int fixedTotal = _items.Where(i => !i.Fill).Sum(i => i.Height) + Gap * Math.Max(0, _items.Count - 1);
            int fills = _items.Count(i => i.Fill);
            int avail = inner.Height - Padding.Vertical - fixedTotal;
            int y = Padding.Top + inner.Y;
            foreach (var (c, h, fill) in _items)
            {
                int hh = fill ? Math.Max(h, fills > 0 ? avail / fills : h) : h;
                c.SetBounds(x + inner.X, y, w, hh);
                y += hh + Gap;
            }
            if (AutoScroll) AutoScrollMinSize = new Size(0, y - inner.Y);
        }
    }

    /// <summary>Çocukları yatay dizer. Genişlik sabit (px) veya ağırlıklı (oran) verilir.</summary>
    public class HStack : Panel
    {
        private readonly List<(Control C, int Width, float Weight)> _items = new();
        public int Gap { get; set; } = 14;

        public HStack()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Theme.Canvas;
        }

        public HStack Fixed(Control c, int width) { _items.Add((c, width, 0)); Controls.Add(c); PerformLayout(); return this; }
        public HStack Weight(Control c, float weight = 1) { _items.Add((c, 0, weight)); Controls.Add(c); PerformLayout(); return this; }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int h = Math.Max(0, Height - Padding.Vertical);
            int fixedTotal = _items.Sum(i => i.Width) + Gap * Math.Max(0, _items.Count - 1);
            float wsum = _items.Sum(i => i.Weight);
            int avail = Math.Max(0, Width - Padding.Horizontal - fixedTotal);
            int x = Padding.Left;
            foreach (var (c, w, weight) in _items)
            {
                int ww = weight > 0 ? (int)(avail * weight / wsum) : w;
                c.SetBounds(x, Padding.Top, ww, h);
                x += ww + Gap;
            }
        }
    }

    /// <summary>Eşit genişlikte sütunlar (KPI satırları, kart ızgaraları).</summary>
    public class Columns : HStack
    {
        public Columns(params Control[] items) { foreach (var c in items) Weight(c, 1); }
    }
}
