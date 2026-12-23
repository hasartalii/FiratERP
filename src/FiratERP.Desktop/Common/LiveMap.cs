using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraMap;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;

namespace FiratERP.Desktop.Common
{
    /// <summary>Canlı uçuş haritası (DevExpress MapControl). Uçaklar simülasyon saatine göre rotalarında ilerler, simgeler uçuş yönüne döner.</summary>
    public sealed class LiveMap : IDisposable
    {
        public MapControl Map { get; }
        private readonly IErpDataService _d; private readonly bool _routes; private readonly float _z;
        private readonly MapItemStorage _lines = new(), _planes = new(); private readonly Dictionary<string, (MapCustomElement Icon, MapPolyline? Route)> _items = new(); private MapPolyline? _trail;
        private readonly List<(MapCustomElement Item, string Text)> _near = new(); private bool _far; // uzak görünümde yalnız seçili uçuşun ve ana meydanların etiketi yazılır
        private readonly Timer _timer = new() { Interval = 1000 }; private readonly LabelControl _clock = new(); private readonly Dictionary<double, SimpleButton> _speeds = new();
        public string Selected { get; private set; } = ""; public event Action<string>? Picked; public event Action? Ticked;
        private LiveTraffic T => _d.Traffic;

        public LiveMap(IErpDataService d, string? selected, float z, bool routes = true, bool airports = true, IEnumerable<string>? weather = null, IEnumerable<Aircraft>? ground = null, bool fir = false)
        {
            _d = d; _routes = routes; _z = z; Selected = selected ?? ""; Map = Maps.Base(); Map.NavigationPanelOptions.Visible = false; var fixedItems = new MapItemStorage(); Map.Layers.Add(new VectorItemsLayer { Data = fixedItems });
            GeoPoint G(string c) => new(Network.Cities[c].Lat, Network.Cities[c].Lon);
            foreach (var w in weather ?? Array.Empty<string>()) if (Network.Cities.ContainsKey(w)) fixedItems.Items.Add(new MapDot { Location = G(w), Size = 70, Fill = Color.FromArgb(60, Theme.Purple.Fg), Stroke = Theme.Purple.Fg, StrokeWidth = 1 });
            if (fir) { fixedItems.Items.Add(Label("İSTANBUL FIR (LTBB)", 40.0, 30.2, Theme.Muted)); fixedItems.Items.Add(Label("ANKARA FIR (LTAA)", 39.6, 37.5, Theme.Muted)); }
            if (airports) foreach (var c in Network.Cities.Values) { fixedItems.Items.Add(new MapDot { Location = G(c.Iata), Size = 8, Fill = Color.White, Stroke = Theme.Navy, StrokeWidth = 2 }); var l = Label(c.Iata, c.Lat, c.Lon, Theme.Navy); fixedItems.Items.Add(l); if (c.Domestic && c.Iata != "IST") _near.Add((l, c.Iata)); }
            foreach (var g in (ground ?? Array.Empty<Aircraft>()).Where(g => Network.Cities.ContainsKey(g.Location)).GroupBy(g => g.Location)) fixedItems.Items.Add(Label($"{g.Key} yerde: {g.Count()} uçak", Network.Cities[g.Key].Lat - .55, Network.Cities[g.Key].Lon, Theme.Teal));
            Map.Layers.Add(new VectorItemsLayer { Data = _lines }); Map.Layers.Add(new VectorItemsLayer { Data = _planes });
            Map.MapItemClick += (_, e) => { var hit = _items.FirstOrDefault(i => i.Value.Icon == e.Item || i.Value.Route == e.Item); if (hit.Key != null) Select(hit.Key, true); };
            BuildBar(); _timer.Tick += (_, _) => { if (Map.IsDisposed) { Dispose(); return; } T.Update(T.Speed > 1); Refresh(); Ticked?.Invoke(); }; Refresh(); _timer.Start();
        }
        private static MapCustomElement Label(string t, double lat, double lon, Color c) => new() { Location = new GeoPoint(lat, lon), Text = t, TextColor = c, BackgroundDrawingMode = ElementState.None };

        // ------------------------------------------------------------------ hız çubuğu
        private void BuildBar()
        {
            int S(float v) => (int)(v * _z); var bar = new PanelControl { BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Location = new Point(S(10), S(10)), Size = new Size(S(392), S(36)) }; bar.Appearance.BackColor = Color.White; bar.Appearance.Options.UseBackColor = true;
            _clock.AutoSizeMode = LabelAutoSizeMode.None; _clock.Bounds = new Rectangle(S(10), 0, S(130), S(36)); _clock.Appearance.Font = new Font("Segoe UI Semibold", 12.5f * _z, GraphicsUnit.Pixel); _clock.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center; _clock.Appearance.ForeColor = Theme.Navy; bar.Controls.Add(_clock); int x = S(142);
            foreach (var (t, sp, w) in new[] { ("❚❚", 0d, 36), ("1×", 1d, 40), ("10×", 10d, 44), ("60×", 60d, 44), ("Şimdi", -1d, 66) }) { double v = sp; var b = new SimpleButton { Text = t, Bounds = new Rectangle(x, S(4), S(w), S(28)) }; b.Appearance.Font = new Font("Segoe UI Semibold", 12 * _z, GraphicsUnit.Pixel); b.Appearance.Options.UseFont = b.Appearance.Options.UseBackColor = b.Appearance.Options.UseForeColor = true; b.Click += (_, _) => SetSpeed(v); bar.Controls.Add(b); x += S(w) + S(4); if (sp >= 0) _speeds[sp] = b; }
            Map.Controls.Add(bar);
        }
        public void SetSpeed(double v) { if (v < 0) T.ToNow(); else T.Speed = v; _timer.Interval = v > 1 ? 200 : 1000; T.Update(true); Refresh(); Ticked?.Invoke(); }

        // ------------------------------------------------------------------ uçak simgesi
        private static readonly Dictionary<(int, int, bool, int), Bitmap> Icons = new();
        private static Color Tone(string phase) => phase is "Kalkış" or "Tırmanış" ? Color.FromArgb(31, 95, 191) : phase is "Düz uçuş" ? Color.FromArgb(14, 116, 122) : Color.FromArgb(196, 96, 0);
        private Bitmap Icon(double heading, string phase, bool sel)
        {
            int h = (int)Math.Round(heading / 5) * 5 % 360; var c = Tone(phase); var k = (h, c.ToArgb(), sel, (int)(_z * 100)); if (Icons.TryGetValue(k, out var b)) return b; int s = (int)((sel ? 44 : 30) * _z); b = new Bitmap(s, s);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; if (sel) { using var halo = new SolidBrush(Color.FromArgb(70, c)); g.FillEllipse(halo, 1, 1, s - 2, s - 2); } g.TranslateTransform(s / 2f, s / 2f); g.RotateTransform(h); float q = (sel ? 30 : 26) * _z / 24f; g.ScaleTransform(q, q);
                var pts = new[] { (0f, -11f), (1.6f, -8.5f), (1.7f, -3.2f), (10.5f, 3f), (10.5f, 5f), (1.7f, 2.4f), (1.3f, 7.4f), (4f, 9.6f), (4f, 11f), (0f, 9.9f), (-4f, 11f), (-4f, 9.6f), (-1.3f, 7.4f), (-1.7f, 2.4f), (-10.5f, 5f), (-10.5f, 3f), (-1.7f, -3.2f), (-1.6f, -8.5f) }.Select(p => new PointF(p.Item1, p.Item2)).ToArray();
                using var br = new SolidBrush(c); using var pen = new Pen(Color.White, 1.3f) { LineJoin = LineJoin.Round }; g.DrawPolygon(pen, pts); g.FillPolygon(br, pts);
            }
            return Icons[k] = b;
        }

        public void Select(string no, bool notify = false) { if (Selected == no) return; Selected = no; Refresh(); if (notify) Picked?.Invoke(no); }
        public void Center(double zoom = 7) { var f = _d.LiveFlights.FirstOrDefault(x => x.FlightNo == Selected) ?? _d.LiveFlights.FirstOrDefault(); if (f != null) { Map.CenterPoint = new GeoPoint(f.Lat, f.Lon); Map.ZoomLevel = zoom; Refresh(); } }
        public void ShowAll() { Map.CenterPoint = new GeoPoint(43, 22); Map.ZoomLevel = 4; Refresh(); }

        public void Refresh()
        {
            _clock.Text = $"{(T.RealTime ? "●" : "◌")}  {T.Now:HH:mm:ss}"; _clock.Appearance.ForeColor = T.RealTime ? Color.FromArgb(17, 99, 41) : Theme.Navy; foreach (var (v, b) in _speeds) { bool on = v == T.Speed; b.Appearance.BackColor = on ? Theme.Navy : Color.White; b.Appearance.ForeColor = on ? Color.White : Theme.Navy; }
            bool far = Map.ZoomLevel < 5; if (far != _far) { _far = far; foreach (var (l, t) in _near) l.Text = far ? "" : t; }
            var live = _d.LiveFlights; if (live.Count > 0 && live.All(f => f.FlightNo != Selected)) Selected = live[0].FlightNo; _planes.Items.BeginUpdate(); _lines.Items.BeginUpdate();
            try
            {
                var keep = live.Select(f => f.FlightNo).ToHashSet(); foreach (var k in _items.Keys.Where(k => !keep.Contains(k)).ToList()) { _planes.Items.Remove(_items[k].Icon); if (_items[k].Route != null) _lines.Items.Remove(_items[k].Route); _items.Remove(k); }
                if (_trail != null) { _lines.Items.Remove(_trail); _trail = null; }
                foreach (var f in live)
                {
                    bool sel = f.FlightNo == Selected; if (!_items.TryGetValue(f.FlightNo, out var it))
                    {
                        MapPolyline? r = null; if (_routes && T.ProfileOf(f.FlightNo) is { } p) { r = new MapPolyline(); for (int i = 0; i <= 30; i++) { var q = p.Point(i / 30.0); r.Points.Add(new GeoPoint(q.Lat, q.Lon)); } _lines.Items.Add(r); }
                        it = (new MapCustomElement { BackgroundDrawingMode = ElementState.None, RenderOrigin = new MapPoint(.5, .5), TextAlignment = TextAlignment.BottomCenter }, r); _planes.Items.Add(it.Icon); _items[f.FlightNo] = it;
                    }
                    it.Icon.Location = new GeoPoint(f.Lat, f.Lon); var img = Icon(f.Heading, f.Phase, sel); if (it.Icon.Image != img) it.Icon.Image = img; it.Icon.Text = sel ? $"{f.FlightNo}\n{f.AltitudeFt:N0} ft · {f.GroundSpeedKt} kt" : far ? "" : f.FlightNo; it.Icon.TextColor = Tone(f.Phase); if (it.Route != null) { it.Route.Stroke = Color.FromArgb(sel ? 170 : 55, Tone(f.Phase)); it.Route.StrokeWidth = sel ? 2 : 1; }
                    if (sel && T.ProfileOf(f.FlightNo) is { } pr) { _trail = new MapPolyline { Stroke = Tone(f.Phase), StrokeWidth = 4 }; int n = Math.Max(1, (int)(f.Progress * 30)); for (int i = 0; i <= n; i++) { var q = pr.Point(f.Progress * i / n); _trail.Points.Add(new GeoPoint(q.Lat, q.Lon)); } _lines.Items.Add(_trail); }
                }
            }
            finally { _lines.Items.EndUpdate(); _planes.Items.EndUpdate(); }
        }
        public void Dispose() { _timer.Stop(); _timer.Dispose(); if (!Map.IsDisposed) Map.Dispose(); }
    }
}
