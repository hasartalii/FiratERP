using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Giriş ekranındaki şehir vitrini. Her fotoğrafın derinlik haritası vardır; yakın ve uzak noktalar farklı hızda
    /// kaydığı için fotoğraf üç boyutlu görünür. Görüntü kendiliğinden süzülür ve fareyi izler.
    /// </summary>
    public sealed class Showcase : Control
    {
        private sealed record Scene(string File, string Name, string From, string To, string Text, string Time, string Credit, Color Dust);
        private static readonly Scene[] Scenes =
        {
            new("van", "Van Gölü", "İSTANBUL", "VAN", "Akdamar Adası, gölün eşsiz mavisi ve meşhur Van kahvaltısıyla doğunun incisi.", "Direkt uçuş", "Armenak Margarian", Color.FromArgb(210, 235, 255)),
            new("kapadokya", "Kapadokya", "İSTANBUL", "NEVŞEHİR", "Peri bacaları, yeraltı şehirleri ve gün doğumunda altın rengine bürünen vadiler.", "Direkt uçuş", "Benh Lieu Song", Color.FromArgb(255, 226, 170)),
            new("nemrut", "Nemrut Dağı", "İSTANBUL", "ADIYAMAN", "Dev heykellerin arasında, karla kaplı zirvede unutulmaz bir gün batımı.", "Direkt uçuş", "Mkrc85", Color.FromArgb(255, 255, 255)),
            new("uzungol", "Uzungöl", "İSTANBUL", "TRABZON", "Yemyeşil yamaçlarla çevrili göl, ahşap yayla evleri ve sisli sabahlar.", "Direkt uçuş", "Ozbakanelwan", Color.FromArgb(225, 255, 225)),
        };
        private sealed class Loaded { public int[] Px = Array.Empty<int>(); public byte[] Depth = Array.Empty<byte>(); public int W, H; public int[]? Overlay; public Bitmap? Thumb; }
        private readonly Loaded?[] _sc = new Loaded?[4]; 
        /// <summary>Çizim tamponu: ekranda biri gösterilirken arka planda diğeri hazırlanır.</summary>
        private sealed class Buf : IDisposable { public readonly int[] Px; public readonly Bitmap Bmp; private GCHandle _pin; public Buf(int w, int h) { Px = new int[w * h]; _pin = GCHandle.Alloc(Px, GCHandleType.Pinned); Bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, _pin.AddrOfPinnedObject()); } public void Dispose() { Bmp.Dispose(); if (_pin.IsAllocated) _pin.Free(); } }
        private Buf? _front, _rear; private Task? _job;
        private int _cur, _prev = -1; private double _fade = 1, _time, _slide; private float _mx, _my, _tx, _ty; private bool _paused, _loading; private readonly Timer _timer = new() { Interval = 30 };
        private readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew(); private double _last;
        private readonly List<(RectangleF R, string Name, Action Run)> _hits = new(); private float _z = 1; private readonly (float X, float Y, float D, float S)[] _dust;
        public event Action? Explore; public const double Seconds = 9; public double LastFrameMs { get; private set; }

        public Showcase()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); BackColor = Color.FromArgb(16, 40, 63); var r = new Random(7); _dust = Enumerable.Range(0, 70).Select(_ => ((float)r.NextDouble(), (float)r.NextDouble(), .25f + (float)r.NextDouble(), .5f + (float)r.NextDouble())).ToArray();
            _timer.Tick += (_, _) => Tick(); _timer.Start();
        }
        private static string Dir => Path.Combine(AppContext.BaseDirectory, "Assets", "Sehirler");

        public void SetScale(float z) => _z = z;
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Prepare(); }
        private void Prepare()
        {
            int w = Width, h = Height; if (w < 50 || h < 50 || _front != null && _front.Bmp.Width == w && _front.Bmp.Height == h) return; try { _job?.Wait(); } catch { } _job = null; _front?.Dispose(); _rear?.Dispose(); _front = new Buf(w, h); _rear = new Buf(w, h); for (int i = 0; i < 4; i++) _sc[i] = null; _sc[_cur] = Load(_cur, w, h, _z); _loading = false; Render(_front); Invalidate();
        }
        private static Loaded Load(int i, int w, int h, float z)
        {
            var s = Scenes[i]; var l = new Loaded { W = w, H = h, Px = new int[w * h], Depth = new byte[w * h] };
            int[] Read(string f) { using var src = Image.FromFile(Path.Combine(Dir, f)); using var b = new Bitmap(w, h, PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; float k = Math.Max(w / (float)src.Width, h / (float)src.Height), sw = w / k, sh = h / k; g.DrawImage(src, new RectangleF(0, 0, w, h), new RectangleF((src.Width - sw) / 2, (src.Height - sh) / 2, sw, sh), GraphicsUnit.Pixel); } var a = new int[w * h]; var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); return a; }
            if (File.Exists(Path.Combine(Dir, s.File + ".jpg"))) { l.Px = Read(s.File + ".jpg"); var dp = Read(s.File + "_d.png"); for (int k = 0; k < dp.Length; k++) l.Depth[k] = (byte)(dp[k] & 255); } else Array.Fill(l.Px, unchecked((int)0xFF1B4B6A)); return l;
        }
        private void LoadRest() { if (_loading || _front == null) return; int i = Enumerable.Range(1, 3).Select(k => (_cur + k) % 4).FirstOrDefault(k => _sc[k] == null, -1); if (i < 0) return; _loading = true; int w = Width, h = Height; var z = _z; Task.Run(() => Load(i, w, h, z)).ContinueWith(t => { try { BeginInvoke(new Action(() => { _loading = false; if (t.IsCompletedSuccessfully && t.Result.W == Width && t.Result.H == Height) _sc[i] = t.Result; })); } catch { } }); }

        private void Tick()
        {
            if (!Visible || _front == null || _job is { IsCompleted: false }) return; double now = _sw.Elapsed.TotalSeconds, dt = Math.Min(.1, now - _last); _last = now; LoadRest(); _time += dt; if (_fade < 1) _fade = Math.Min(1, _fade + dt / .9); if (!_paused) { _slide += dt; if (_slide >= Seconds) Show((_cur + 1) % 4); }
            var m = PointToClient(MousePosition); if (ClientRectangle.Contains(m)) { _tx = (m.X / (float)Width - .5f) * 2; _ty = (m.Y / (float)Height - .5f) * 2; } else _tx = _ty = 0; _mx += (_tx - _mx) * .06f; _my += (_ty - _my) * .06f; var target = _rear!;
            _job = Task.Run(() => Render(target)).ContinueWith(_ => { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => { if (_rear != target) return; (_front, _rear) = (_rear, _front); Invalidate(); })); } catch { } });
        }
        public void Show(int i) { if (_front == null) return; if (_sc[i] == null) _sc[i] = Load(i, Width, Height, _z); if (i != _cur) { _prev = _cur; _cur = i; _fade = 0; } _slide = 0; }
        public void Toggle() => _paused = !_paused;

        // ------------------------------------------------------------------ çizim
        private void Render(Buf buf)
        {
            var t0 = _sw.Elapsed.TotalMilliseconds; int w = buf.Bmp.Width, h = buf.Bmp.Height; var a = _sc[_cur]; if (a == null) return; var b = _fade < 1 && _prev >= 0 ? _sc[_prev] : null; float amp = w * .034f; double t = _time;
            float px = (float)(Math.Sin(t * .42) * .75 + _mx * .8) * amp, py = (float)(Math.Cos(t * .31) * .35 + _my * .4) * amp * .6f, zoom = 1.085f + (float)Math.Sin(t * .23) * .012f; int f = (int)(_fade * _fade * (3 - 2 * _fade) * 256); a.Overlay ??= Overlay(_cur, w, h); var ov = a.Overlay; int oa = (int)(Math.Clamp((_fade - .35) / .65, 0, 1) * 256); var dst = buf.Px;
            Parallel.For(0, h, y =>
            {
                for (int x = 0, i = y * w; x < w; x++, i++)
                {
                    int c = Sample(a, x, y, w, h, px, py, zoom); if (b != null) { int q = Sample(b, x, y, w, h, px, py, zoom + .02f); c = Mix(q, c, f); }
                    uint o = (uint)ov[i]; uint al = o >> 24; if (al != 0) { if (oa < 256) { al = al * (uint)oa >> 8; o = ((o & 0xFF00FF) * (uint)oa >> 8 & 0xFF00FF) | ((o >> 8 & 0xFF) * (uint)oa >> 8) << 8; } uint inv = 256 - al - (al >> 7); uint u = (uint)c; c = (int)((((u & 0xFF00FF) * inv >> 8) & 0xFF00FF) + (((u & 0x00FF00) * inv >> 8) & 0x00FF00) + (o & 0xFFFFFF)); }
                    dst[i] = c;
                }
            });
            foreach (var d in _dust) // havadaki zerreler: yakın olanlar daha hızlı ve büyük
            {
                float x = (d.X + (float)t * .008f * d.D) % 1f, y = (d.Y + (float)(Math.Sin(t * .3 + d.X * 9) * .02) + (_cur == 2 ? (float)t * .02f * d.D : 0)) % 1f; if (y < 0) y += 1; int cx = (int)(x * w + px * d.D * 1.6f), cy = (int)(y * h + py * d.D * 1.6f), r = (int)Math.Max(1, 2.3f * d.D * d.S * _z); int al = (int)((.35 + .3 * Math.Sin(t * 1.3 + d.X * 20)) * 150 * d.D); var col = Scenes[_cur].Dust;
                for (int yy = -r; yy <= r; yy++) for (int xx = -r; xx <= r; xx++) { int qx = cx + xx, qy = cy + yy; if (qx < 0 || qy < 0 || qx >= w || qy >= h) continue; float q = 1 - (float)Math.Sqrt(xx * xx + yy * yy) / (r + .5f); if (q <= 0) continue; int i = qy * w + qx; dst[i] = Mix(dst[i], col.ToArgb(), Math.Clamp((int)(al * q), 0, 200)); }
            }
            LastFrameMs = _sw.Elapsed.TotalMilliseconds - t0;
        }
        private static int Mix(int a, int b, int f) { uint u = (uint)a, v = (uint)b; uint g = 256u - (uint)f, k = (uint)f; return (int)((((u & 0xFF00FF) * g + (v & 0xFF00FF) * k >> 8) & 0xFF00FF) | (((u >> 8 & 0xFF) * g + (v >> 8 & 0xFF) * k >> 8) & 0xFF) << 8); }
        private static int Sample(Loaded s, int x, int y, int w, int h, float px, float py, float zoom)
        {
            float bx = (x - w * .5f) / zoom + w * .5f, by = (y - h * .5f) / zoom + h * .5f; int ix = Math.Clamp((int)bx, 0, w - 1), iy = Math.Clamp((int)by, 0, h - 1); float d = s.Depth[iy * w + ix] / 255f - .35f; float fx = Math.Clamp(bx - px * d, 0, w - 1.01f), fy = Math.Clamp(by - py * d, 0, h - 1.01f);
            int x0 = (int)fx, y0 = (int)fy; uint u = (uint)((fx - x0) * 256), v = (uint)((fy - y0) * 256); int i = y0 * w + x0; int x1 = x0 + 1 < w ? 1 : 0, y1 = y0 + 1 < h ? w : 0; uint a = (uint)s.Px[i], b = (uint)s.Px[i + x1], c = (uint)s.Px[i + y1], e = (uint)s.Px[i + x1 + y1]; uint iu = 256 - u, iv = 256 - v;
            uint rb1 = ((a & 0xFF00FF) * iu + (b & 0xFF00FF) * u >> 8) & 0xFF00FF, rb2 = ((c & 0xFF00FF) * iu + (e & 0xFF00FF) * u >> 8) & 0xFF00FF, g1 = (a >> 8 & 0xFF) * iu + (b >> 8 & 0xFF) * u >> 8, g2 = (c >> 8 & 0xFF) * iu + (e >> 8 & 0xFF) * u >> 8; return (int)(((rb1 * iv + rb2 * v >> 8) & 0xFF00FF) | ((g1 * iv + g2 * v >> 8) & 0xFF) << 8);
        }

        private float CardsY => Height / _z - 150;
        private int[] Overlay(int idx, int w, int h)
        {
            var s = Scenes[idx]; using var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.ScaleTransform(_z, _z); float W = w / _z, H = h / _z; using (var lg = new LinearGradientBrush(new RectangleF(0, H * .3f - 1, W, H * .7f + 2), Color.FromArgb(0, 6, 18, 30), Color.FromArgb(225, 6, 18, 30), 90f)) g.FillRectangle(lg, 0, H * .3f, W, H * .7f); using (var lg = new LinearGradientBrush(new RectangleF(0, -1, W, 122), Color.FromArgb(110, 6, 18, 30), Color.FromArgb(0, 6, 18, 30), 90f)) g.FillRectangle(lg, 0, 0, W, 120);
                Font F(float z, bool sb = false) => new(sb ? "Segoe UI Semibold" : "Segoe UI", z, GraphicsUnit.Pixel); void T(string t, Font f, Color c, float x, float y, float mw = 0) { using (f) using (var br = new SolidBrush(c)) { if (mw > 0) g.DrawString(t, f, br, new RectangleF(x, y, mw, 200)); else g.DrawString(t, f, br, x, y); } }
                float x0 = 48, y0 = CardsY - 226; T($"{s.From}   →   {s.To}", F(14, true), Color.FromArgb(143, 214, 217), x0, y0); T(s.Name, F(58, true), Color.White, x0 - 5, y0 + 14); T(s.Text, F(17), Color.FromArgb(222, 232, 240), x0, y0 + 96, Math.Min(520, W - 96));
                using (var p = Pg.Round(x0, y0 + 160, 172, 44, 17)) using (var br = new SolidBrush(Color.FromArgb(21, 124, 131))) g.FillPath(br, p); T("Uçuşları keşfet", F(14.5f, true), Color.White, x0 + 30, y0 + 171); T(s.Time, F(14), Color.FromArgb(200, 215, 226), x0 + 190, y0 + 172); using var cf = F(11); var cr = $"Fotoğraf: {s.Credit} · CC BY-SA 4.0"; var sz = g.MeasureString(cr, cf); using var cb = new SolidBrush(Color.FromArgb(170, 235, 242, 248)); g.DrawString(cr, cf, cb, W - sz.Width - 20, 18);
            }
            var a = new int[w * h]; var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); return a;
        }
        private static readonly Dictionary<string, Bitmap> Thumbs = new();
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; if (_front == null) { g.Clear(BackColor); return; } g.CompositingMode = CompositingMode.SourceCopy; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImageUnscaled(_front.Bmp, 0, 0); g.CompositingMode = CompositingMode.SourceOver; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            _hits.Clear(); g.ScaleTransform(_z, _z); float W = Width / _z, y = CardsY, cw = Math.Min(190, (W - 96 - 36 - 50) / 4), ch = 104; _hits.Add((new RectangleF(48, y - 66, 172, 44), "Uçuşları keşfet", () => Explore?.Invoke())); using var f = new Font("Segoe UI Semibold", 13.5f, GraphicsUnit.Pixel);
            for (int i = 0; i < 4; i++)
            {
                // Kartlar da derinlikle birlikte hafifçe kayar; seçili kart öne çıkar.
                bool on = i == _cur; float lift = on ? 8 : 0, x = 48 + i * (cw + 12) + _mx * (3 + i), yy = y - lift + _my * 3; var r = new RectangleF(x, yy, cw, ch); if (Thumb(i, cw, ch) is { } th) g.DrawImage(th, r); using var p = Pg.Round(x, yy, cw, ch, 14); if (!on) { using var sh = new SolidBrush(Color.FromArgb(90, 6, 18, 30)); g.FillPath(sh, p); } using (var pen = new Pen(on ? Color.White : Color.FromArgb(90, 255, 255, 255), on ? 2 : 1)) g.DrawPath(pen, p);
                g.DrawString(Scenes[i].Name, f, Brushes.White, x + 12, yy + ch - 34); if (on) { using var tr = new SolidBrush(Color.FromArgb(90, 255, 255, 255)); g.FillRectangle(tr, x + 14, yy + ch - 10, cw - 28, 3); g.FillRectangle(Brushes.White, x + 14, yy + ch - 10, (cw - 28) * (float)Math.Min(1, _slide / Seconds), 3); } int k = i; _hits.Add((r, Scenes[i].Name, () => Show(k)));
            }
            float bx = 48 + 4 * (cw + 12) + 4, by = y + ch / 2 - 19; using (var br = new SolidBrush(Color.FromArgb(70, 255, 255, 255))) g.FillEllipse(br, bx, by, 38, 38); if (_paused) g.FillPolygon(Brushes.White, new[] { new PointF(bx + 15, by + 11), new PointF(bx + 27, by + 19), new PointF(bx + 15, by + 27) }); else { g.FillRectangle(Brushes.White, bx + 13, by + 12, 4, 14); g.FillRectangle(Brushes.White, bx + 21, by + 12, 4, 14); } _hits.Add((new RectangleF(bx, by, 38, 38), _paused ? "Oynat" : "Duraklat", Toggle));
        }
        private Bitmap? Thumb(int i, float cw, float ch) => new Pg(100, _z).Photo(Scenes[i].File, cw, ch, 14);
        protected override void OnMouseMove(MouseEventArgs e) => Cursor = _hits.Any(h => h.R.Contains(e.X / _z, e.Y / _z)) ? Cursors.Hand : Cursors.Default;
        protected override void OnMouseClick(MouseEventArgs e) { var h = _hits.LastOrDefault(x => x.R.Contains(e.X / _z, e.Y / _z)); h.Run?.Invoke(); }
        protected override void Dispose(bool d) { if (d) { _timer.Dispose(); try { _job?.Wait(500); } catch { } _front?.Dispose(); _rear?.Dispose(); _front = _rear = null; } base.Dispose(d); }
    }
}
