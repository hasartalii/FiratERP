using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraMap;
using FiratERP.Core.Models;

namespace FiratERP.Desktop.Common
{
    public sealed record Col(string Field, string Caption, int Width = 120, string? Format = null, bool Right = false);

    /// <summary>DevExpress GridControl kurulumu: grup paneli, filtre satırı, durum renkleri, alt toplamlar.</summary>
    public static class Grids
    {
        public static GridControl Create<T>(IEnumerable<T> data, params Col[] cols) => Create(data, out _, cols);

        public static GridControl Create<T>(IEnumerable<T> data, out GridView view, params Col[] cols)
        {
            var grid = new GridControl { Dock = DockStyle.Fill };
            var gv = new GridView(grid);
            grid.MainView = gv;
            grid.ViewCollection.Add(gv);
            grid.DataSource = data.ToList();

            gv.OptionsBehavior.Editable = false;
            gv.OptionsBehavior.ReadOnly = true;
            gv.OptionsView.ShowGroupPanel = true;
            gv.GroupPanelText = "Gruplamak için bir sütun başlığını buraya sürükleyin";
            gv.OptionsView.ShowAutoFilterRow = true;
            gv.OptionsView.ShowIndicator = true;
            gv.OptionsView.EnableAppearanceEvenRow = false;
            gv.OptionsSelection.EnableAppearanceFocusedCell = false;
            gv.OptionsFind.AlwaysVisible = false;
            gv.OptionsMenu.EnableColumnMenu = true;
            gv.RowHeight = 32;
            gv.Appearance.HeaderPanel.Font = Theme.F(9f, FontStyle.Bold);
            gv.Appearance.Row.Font = Theme.F(9.25f);

            gv.Columns.Clear();
            foreach (var c in cols)
            {
                GridColumn col = gv.Columns.AddVisible(c.Field, c.Caption);
                col.Width = c.Width;
                if (c.Format != null)
                {
                    col.DisplayFormat.FormatType = FormatType.Custom;
                    col.DisplayFormat.FormatString = c.Format;
                }
                if (c.Right) col.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
            }
            view = gv;
            return grid;
        }

        /// <summary>Belirtilen sütundaki metne göre hücreyi rozet renkleriyle boyar.</summary>
        public static void StatusColumn(GridView gv, params string[] fields)
        {
            var set = new HashSet<string>(fields);
            var bold = Theme.F(8.75f, FontStyle.Bold);
            gv.RowCellStyle += (s, e) =>
            {
                if (!set.Contains(e.Column.FieldName)) return;
                var (bg, fg) = Theme.StatusColors(e.CellValue?.ToString());
                e.Appearance.BackColor = bg;
                e.Appearance.ForeColor = fg;
                e.Appearance.Font = bold;
            };
        }

        public static void Footer(GridView gv, string field, SummaryItemType type, string format)
        {
            gv.OptionsView.ShowFooter = true;
            gv.Columns[field].Summary.Add(type, field, format);
        }

        /// <summary>Seçili satır değişince detay panelini güncellemek için.</summary>
        public static void OnFocused<T>(GridView gv, Action<T> handler) where T : class
        {
            gv.FocusedRowChanged += (s, e) => { if (gv.GetRow(e.FocusedRowHandle) is T row) handler(row); };
        }
    }

    /// <summary>DevExpress ChartControl kurulum yardımcıları.</summary>
    public static class Charts
    {
        public static ChartControl Line(string name, IEnumerable<(string Arg, double Value)> points, double? min = null, double? max = null, double? target = null, string? targetLabel = null)
        {
            var chart = Base();
            var s = new Series(name, ViewType.Line) { ArgumentScaleType = ScaleType.Qualitative };
            foreach (var (a, v) in points) s.Points.Add(new SeriesPoint(a, v));
            chart.Series.Add(s);
            if (s.View is LineSeriesView lv)
            {
                lv.Color = Theme.Teal;
                lv.LineStyle.Thickness = 2;
                lv.MarkerVisibility = DefaultBoolean.True;
            }
            s.LabelsVisibility = DefaultBoolean.False;
            if (chart.Diagram is XYDiagram d)
            {
                if (min.HasValue && max.HasValue)
                {
                    d.AxisY.WholeRange.SetMinMaxValues(min.Value, max.Value);
                    d.AxisY.VisualRange.SetMinMaxValues(min.Value, max.Value);
                }
                if (target.HasValue)
                {
                    var cl = new ConstantLine(targetLabel ?? "Hedef", target.Value);
                    cl.Color = Theme.Muted;
                    cl.LineStyle.DashStyle = DashStyle.Dash;
                    d.AxisY.ConstantLines.Add(cl);
                }
                d.AxisY.GridLines.Color = Theme.Hex("#EEF0F2");
            }
            return chart;
        }

        public static ChartControl HorizontalBars(string name, IEnumerable<(string Arg, double Value)> points, string labelFormat = "{V}")
        {
            var chart = Base();
            var s = new Series(name, ViewType.Bar) { ArgumentScaleType = ScaleType.Qualitative };
            foreach (var (a, v) in points.Reverse()) s.Points.Add(new SeriesPoint(a, v));
            chart.Series.Add(s);
            if (s.View is BarSeriesView bv) { bv.Color = Theme.Teal; bv.FillStyle.FillMode = FillMode.Solid; }
            s.LabelsVisibility = DefaultBoolean.True;
            s.Label.TextPattern = labelFormat;
            if (chart.Diagram is XYDiagram d) { d.Rotated = true; d.AxisY.Visibility = DefaultBoolean.False; d.AxisY.GridLines.Visible = false; }
            return chart;
        }

        public static ChartControl GroupedBars(IEnumerable<(string Arg, double A, double B)> points, string nameA, string nameB, Color colorA, Color colorB)
        {
            var chart = Base();
            var a = new Series(nameA, ViewType.Bar) { ArgumentScaleType = ScaleType.Qualitative };
            var b = new Series(nameB, ViewType.Bar) { ArgumentScaleType = ScaleType.Qualitative };
            foreach (var p in points) { a.Points.Add(new SeriesPoint(p.Arg, p.A)); b.Points.Add(new SeriesPoint(p.Arg, p.B)); }
            chart.Series.AddRange(new[] { a, b });
            if (a.View is BarSeriesView av) { av.Color = colorA; av.FillStyle.FillMode = FillMode.Solid; }
            if (b.View is BarSeriesView bv) { bv.Color = colorB; bv.FillStyle.FillMode = FillMode.Solid; }
            chart.Legend.Visibility = DefaultBoolean.True;
            chart.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Right;
            chart.Legend.AlignmentVertical = LegendAlignmentVertical.Top;
            chart.Legend.Direction = LegendDirection.LeftToRight;
            return chart;
        }

        private static ChartControl Base()
        {
            var chart = new ChartControl { Dock = DockStyle.Fill, BorderOptions = { Visibility = DefaultBoolean.False } };
            chart.Legend.Visibility = DefaultBoolean.False;
            chart.BackColor = Color.White;
            chart.CrosshairEnabled = DefaultBoolean.True;
            return chart;
        }
    }

    /// <summary>DevExpress MapControl: OpenStreetMap altlığı üzerinde canlı uçuşlar.</summary>
    public static class Maps
    {
        private static void LoadCountries(MapItemStorage land)
        {
            var path = Theme.AssetPath("world-europe.json");
            if (!System.IO.File.Exists(path)) return;
            using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(path));
            foreach (var c in doc.RootElement.GetProperty("countries").EnumerateArray())
            {
                bool tr = c.GetProperty("iso").GetString() == "TR";
                foreach (var ring in c.GetProperty("rings").EnumerateArray())
                {
                    var poly = new MapPolygon { Fill = tr ? Color.White : Theme.Hex("#EEF2F5"), Stroke = Theme.Hex("#B9C6D1"), StrokeWidth = 1 };
                    foreach (var pt in ring.EnumerateArray())
                        poly.Points.Add(new GeoPoint(pt[1].GetDouble(), pt[0].GetDouble()));
                    land.Items.Add(poly);
                }
            }
        }

        /// <summary>Çevrimdışı ülke sınırlarıyla boş harita.</summary>
        public static MapControl Base()
        {
            var map = new MapControl { Dock = DockStyle.Fill, ZoomLevel = 6, CenterPoint = new GeoPoint(39.0, 34.8) }; map.BackColor = Theme.Hex("#DCEAF1"); var land = new MapItemStorage(); map.Layers.Add(new VectorItemsLayer { Data = land }); LoadCountries(land); return map;
        }

        public static MapControl LiveFlights(IEnumerable<LiveFlight> flights, IEnumerable<Airport> airports, string? selectedFlight = null,
            bool routes = true, bool showAirports = true, IEnumerable<string>? weather = null, IEnumerable<Aircraft>? ground = null, bool fir = false)
        {
            var map = new MapControl { Dock = DockStyle.Fill, ZoomLevel = 6, CenterPoint = new GeoPoint(39.0, 34.8) };
            // Altlık: Natural Earth ülke sınırları (kamu malı, çevrimdışı). Harita servisine bağımlılık yok.
            map.BackColor = Theme.Hex("#DCEAF1");
            var land = new MapItemStorage();
            map.Layers.Add(new VectorItemsLayer { Data = land });
            LoadCountries(land);

            var storage = new MapItemStorage();
            map.Layers.Add(new VectorItemsLayer { Data = storage });

            var apt = airports.ToDictionary(a => a.Iata);
            foreach (var w in weather ?? Array.Empty<string>())
                if (apt.TryGetValue(w, out var wa))
                {
                    storage.Items.Add(new MapDot { Location = new GeoPoint(wa.Lat, wa.Lon), Size = 70, Fill = Color.FromArgb(70, Theme.Purple.Fg), Stroke = Theme.Purple.Fg, StrokeWidth = 1 });
                    storage.Items.Add(new MapCustomElement { Location = new GeoPoint(wa.Lat - 0.7, wa.Lon), Text = "Hava uyarısı", TextColor = Theme.Purple.Fg });
                }
            if (fir)
            {
                storage.Items.Add(new MapCustomElement { Location = new GeoPoint(40.0, 30.2), Text = "İSTANBUL FIR (LTBB)", TextColor = Theme.Muted });
                storage.Items.Add(new MapCustomElement { Location = new GeoPoint(39.6, 37.5), Text = "ANKARA FIR (LTAA)", TextColor = Theme.Muted });
            }
            foreach (var g in (ground ?? Array.Empty<Aircraft>()).Where(g => apt.ContainsKey(g.Location)).GroupBy(g => g.Location))
                storage.Items.Add(new MapCustomElement { Location = new GeoPoint(apt[g.Key].Lat + 0.35, apt[g.Key].Lon), Text = "Yerde: " + string.Join(", ", g.Select(x => x.Registration)), TextColor = Theme.Navy });
            if (showAirports) foreach (var a in airports.Where(a => a.Lat > 35 && a.Lat < 43 && a.Lon > 25 && a.Lon < 46))
            {
                storage.Items.Add(new MapDot { Location = new GeoPoint(a.Lat, a.Lon), Size = 9, Fill = Color.White, Stroke = Theme.Navy, StrokeWidth = 2 });
                storage.Items.Add(new MapCustomElement { Location = new GeoPoint(a.Lat, a.Lon), Text = a.Iata, TextColor = Theme.Navy });
            }
            foreach (var f in flights)
            {
                var color = f.Delayed ? Theme.Hex("#C25E00") : Theme.Teal;
                if (routes && apt.TryGetValue(f.From, out var from) && apt.TryGetValue(f.To, out var to))
                {
                    var flown = new MapPolyline { Stroke = color, StrokeWidth = f.FlightNo == selectedFlight ? 3 : 2 };
                    flown.Points.Add(new GeoPoint(from.Lat, from.Lon)); flown.Points.Add(new GeoPoint(f.Lat, f.Lon));
                    var remain = new MapPolyline { Stroke = Color.FromArgb(130, color), StrokeWidth = 1 };
                    remain.Points.Add(new GeoPoint(f.Lat, f.Lon)); remain.Points.Add(new GeoPoint(to.Lat, to.Lon));
                    storage.Items.Add(flown); storage.Items.Add(remain);
                }
                storage.Items.Add(new MapDot { Location = new GeoPoint(f.Lat, f.Lon), Size = f.FlightNo == selectedFlight ? 16 : 12, Fill = color, Stroke = Color.White, StrokeWidth = 2 });
                if (f.FlightNo == selectedFlight)
                    storage.Items.Add(new MapCallout { Location = new GeoPoint(f.Lat, f.Lon), Text = $"{f.FlightNo} · {f.Route}\n{f.FlightLevel} · {f.GroundSpeedKt} kt · ETA {f.Eta:HH:mm}" });
                else
                    storage.Items.Add(new MapCustomElement { Location = new GeoPoint(f.Lat, f.Lon), Text = f.FlightNo, TextColor = color });
            }
            return map;
        }
    }
}
