using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DevExpress.XtraBars.Alerter;
using DevExpress.XtraEditors;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Tasarım ekranlarını gösteren kenarlıksız pencere. Pencere başlığı tasarımın kendisidir:
    /// başlık şeridinden sürüklenir, sağ üstteki küçült/büyüt/kapat alanları çalışır.
    /// İçerik tasarım genişliğinde ortalanır; uzun sayfalarda başlık sabit kalır, gövde kaydırılır.
    /// </summary>
    public class DesignWindow : XtraForm
    {
        protected readonly Panel Stage = new() { Dock = DockStyle.Fill };
        protected readonly List<DesignRegion> Regions = new();
        protected int DesignWidth, DesignHeight, ChromeHeight = 44;
        /// <summary>Tasarım px → ekran px oranı (tam ekran pencerelerde ekrana sığacak şekilde hesaplanır).</summary>
        protected float Zoom { get; private set; } = 1f;
        internal float ScreenZoom => Zoom;
        /// <summary>true: ölçek yalnız genişliğe göre (dikey kaydırılan sayfalar); false: tüm tasarım ekrana sığar.</summary>
        protected bool FitWidthOnly;
        private bool _fullScreen;
        protected int S(double designPx) => (int)Math.Round(designPx * Zoom);
        private readonly AlertControl _alert = new() { AutoFormDelay = 4500 };

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public DesignWindow(int width, int height, string title)
        {
            DesignWidth = width; DesignHeight = height;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            var wa = Screen.PrimaryScreen!.WorkingArea;
            var size = new Size(Math.Min(width, wa.Width), Math.Min(height, wa.Height));
            Bounds = new Rectangle(wa.X + (wa.Width - size.Width) / 2, wa.Y + (wa.Height - size.Height) / 2, size.Width, size.Height);
            var icon = Theme.Asset("firat-mark.png");
            if (icon is Bitmap bmp) Icon = Icon.FromHandle(bmp.GetHicon());
            Controls.Add(Stage);
            Stage.Resize += (_, __) => Rescale();
            _alert.AppearanceCaption.Font = new Font("Segoe UI Semibold", 10f);
            _alert.AppearanceText.Font = new Font("Segoe UI", 9.5f);
        }

        /// <summary>
        /// Uygulama penceresi: çalışma alanını (görev çubuğu hariç) tam kaplar, taşınamaz ve boyutu küçültülemez.
        /// İçerik ekran çözünürlüğüne göre ölçeklenir.
        /// </summary>
        protected void MakeFullScreen(bool fitWidthOnly)
        {
            _fullScreen = true;
            FitWidthOnly = fitWidthOnly;
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            MaximizedBounds = new Rectangle(0, 0, wa.Width, wa.Height);
            MinimumSize = wa.Size;
            Bounds = wa;
            WindowState = FormWindowState.Maximized;
        }

        protected virtual float ComputeZoom()
        {
            var cs = Stage.ClientSize;
            if (!_fullScreen || cs.Width < 200 || cs.Height < 200) return 1f;
            float zw = cs.Width / (float)DesignWidth;
            if (FitWidthOnly) return zw;
            return Math.Min(zw, cs.Height / (float)DesignHeight);
        }

        private void Rescale()
        {
            if (WindowState == FormWindowState.Minimized) return;
            var z = ComputeZoom();
            if (Math.Abs(z - Zoom) > 0.001f)
            {
                Zoom = z;
                foreach (var r in Regions) r.SetZoom(z);
                OnZoomChanged();
            }
            LayoutRegions();
        }

        protected virtual void OnZoomChanged() { }

        protected override void WndProc(ref Message m)
        {
            const int WM_SYSCOMMAND = 0x112, WM_NCLBUTTONDBLCLK = 0xA3;
            if (_fullScreen)
            {
                if (m.Msg == WM_SYSCOMMAND)
                {
                    int cmd = m.WParam.ToInt32() & 0xFFF0;
                    if (cmd == 0xF120 /*RESTORE*/ && WindowState != FormWindowState.Minimized) return;
                    if (cmd == 0xF010 /*MOVE*/ || cmd == 0xF000 /*SIZE*/) return;
                }
                if (m.Msg == WM_NCLBUTTONDBLCLK) return;
            }
            base.WndProc(ref m);
            if (_fullScreen && m.Msg == 0x0005 /*WM_SIZE*/ && WindowState == FormWindowState.Normal)
                BeginInvoke(new Action(() => WindowState = FormWindowState.Maximized));
        }

        /// <summary>Bölgeleri pencere içinde konumlandırır (alt sınıflar düzeni değiştirebilir).</summary>
        protected virtual void LayoutRegions() { }

        protected int CenterX => Math.Max(0, (Stage.ClientSize.Width - S(DesignWidth)) / 2);
        protected int CenterY(int designHeight) => Math.Max(0, (Stage.ClientSize.Height - S(designHeight)) / 2);

        protected DesignRegion AddRegion(Rectangle area, Control? parent = null)
        {
            var r = new DesignRegion(area);
            r.SetZoom(Zoom);
            r.SurfaceMouseDown += OnSurfaceMouseDown;
            r.ItemClick += (reg, c) => OnItemClick(reg, c);
            (parent ?? Stage).Controls.Add(r);
            Regions.Add(r);
            return r;
        }

        protected virtual void OnItemClick(DesignRegion region, ClickMeta click) => Notify(click.label);

        /// <summary>Başlık şeridinde sürükleme ve pencere düğmeleri (tasarımda sağ üstteki üç simge).</summary>
        protected virtual void OnSurfaceMouseDown(DesignRegion region, Point design, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || design.Y > ChromeHeight) return;
            int fromRight = DesignWidth - design.X;
            if (fromRight <= 46) { CloseRequested(); return; }
            if (fromRight <= 92) { if (!_fullScreen) WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; return; }
            if (fromRight <= 138) { WindowState = FormWindowState.Minimized; return; }
            if (_fullScreen) return;
            if (e.Clicks == 2) { WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; return; }
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
        }

        protected virtual void CloseRequested() => Close();

        /// <summary>Örnek sürümde henüz bağlanmamış komutlar için kısa bildirim.</summary>
        public void Notify(string label, string? text = null)
        {
            if (string.IsNullOrWhiteSpace(label)) return;
            _alert.Show(this, label, text ?? "İşlem alındı.");
        }

        /// <summary>Tıklanan öğenin etiketinin ilk anlamlı kısmı (rozet sayıları atılır).</summary>
        protected static string Key(ClickMeta c)
        {
            var s = (c.label ?? "").Replace("\n", " ").Trim();
            var parts = s.Split(' ').Where(p => !p.All(char.IsDigit) && p != "Beta" && p != "•").ToArray();
            return string.Join(" ", parts).Trim();
        }
    }
}
