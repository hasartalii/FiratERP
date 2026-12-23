using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using FiratERP.Core.Models;
using FiratERP.Core.Services;

namespace FiratERP.Desktop.Design
{
    /// <summary>Genel arama sonucu.</summary>
    public sealed class SearchHit
    {
        public string Tur { get; set; } = "";
        public string Kayit { get; set; } = "";
        public string Aciklama { get; set; } = "";
        public string Screen { get; set; } = "";
        public object Item { get; set; } = new();
    }

    /// <summary>Üstteki "Komut, sefer, PNR, tescil veya personel ara" kutusunun sonuç penceresi.</summary>
    public sealed class SearchWindow : XtraForm
    {
        public SearchHit? Picked { get; private set; }

        public static List<SearchHit> Find(string q, IErpDataService d)
        {
            bool M(params string?[] v) => v.Any(x => x != null && x.Contains(q, StringComparison.CurrentCultureIgnoreCase));
            var r = new List<SearchHit>();
            r.AddRange(d.DailyFlights.Where(f => M(f.FlightNo, f.Route, f.Registration, f.Captain)).Select(f => new SearchHit { Tur = "Sefer", Kayit = f.FlightNo, Aciklama = $"{f.Route} · {f.Std:HH:mm} · {f.Status}", Screen = "Main", Item = f }));
            r.AddRange(d.Bookings.Where(b => M(b.Pnr, b.LeadPassenger, b.Itinerary)).Select(b => new SearchHit { Tur = "Rezervasyon", Kayit = b.Pnr, Aciklama = $"{b.LeadPassenger} · {b.Itinerary} · {b.Status}", Screen = "Ticari", Item = b }));
            r.AddRange(d.Fleet.Where(a => M(a.Registration, a.Type, a.Location)).Select(a => new SearchHit { Tur = "Uçak", Kayit = a.Registration, Aciklama = $"{a.Type} · {a.Location} · {a.Status}", Screen = "Filo", Item = a }));
            r.AddRange(d.Employees.Where(e => M(e.Name, e.Sicil, e.Title)).Select(e => new SearchHit { Tur = "Personel", Kayit = e.Sicil, Aciklama = $"{e.Name} · {e.Title}", Screen = "IK", Item = e }));
            r.AddRange(d.Airports.Where(a => M(a.Icao, a.Iata, a.Name, a.City)).Select(a => new SearchHit { Tur = "Meydan", Kayit = a.Iata, Aciklama = $"{a.Name} · {a.City}", Screen = "Tanimlar", Item = a }));
            r.AddRange(d.SafetyReports.Where(s => M(s.No, s.Type, s.AircraftOrFlight)).Select(s => new SearchHit { Tur = "Emniyet raporu", Kayit = s.No, Aciklama = $"{s.Type} · {s.Status}", Screen = "Emniyet", Item = s }));
            r.AddRange(d.Notams.Where(n => M(n.Id, n.AirportIcao, n.PlainText)).Select(n => new SearchHit { Tur = "NOTAM", Kayit = n.Id, Aciklama = n.PlainText, Screen = "Notam", Item = n }));
            return r;
        }

        public SearchWindow(string q, List<SearchHit> hits)
        {
            Text = $"\"{q}\" için {hits.Count} sonuç — Fırat ERP";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(760, 480);
            ShowInTaskbar = false;
            var grid = new GridControl { Dock = DockStyle.Fill, DataSource = hits };
            var view = new GridView(grid);
            grid.MainView = view;
            view.OptionsBehavior.Editable = false;
            view.OptionsView.ShowGroupPanel = false;
            view.OptionsView.ShowIndicator = false;
            view.RowHeight = 34;
            view.PopulateColumns();
            view.Columns["Screen"].Visible = false;
            view.Columns["Item"].Visible = false;
            view.Columns["Tur"].Caption = "Tür"; view.Columns["Kayit"].Caption = "Kayıt"; view.Columns["Aciklama"].Caption = "Açıklama";
            view.Columns["Tur"].GroupIndex = 0; view.ExpandAllGroups();
            view.DoubleClick += (_, __) => { if (view.GetFocusedRow() is SearchHit h) { Picked = h; DialogResult = DialogResult.OK; Close(); } };
            view.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && view.GetFocusedRow() is SearchHit h) { Picked = h; DialogResult = DialogResult.OK; Close(); } };
            var hint = new LabelControl { Dock = DockStyle.Bottom, Text = "  Kayda gitmek için çift tıklayın veya Enter'a basın.", Height = 28, AutoSizeMode = LabelAutoSizeMode.None };
            Controls.Add(grid); Controls.Add(hint);
            ModalBox.Style(this, $"\"{q}\" için {hits.Count} sonuç");
        }
    }

    /// <summary>
    /// Raporlar ekranındaki hazır raporları PDF olarak üretir (DevExpress Printing).
    /// Rapor başlığındaki anahtar kelimeye göre ilgili veri seçilir; dosya Belgeler\Fırat ERP Raporları klasörüne yazılır.
    /// </summary>
    public static class ReportRunner
    {
        public static string Run(string title, IErpDataService d)
        {
            var t = title.ToLowerInvariant();
            (string name, IList data, string[] cols) pick =
                t.Contains("rezerv") || t.Contains("satış") || t.Contains("gelir") || t.Contains("ticari") ? ("Rezervasyonlar", d.Bookings.ToList(), new[] { "Pnr", "LeadPassenger", "Pax", "Itinerary", "FirstFlight", "Cabin", "Channel", "AmountText", "Status" })
              : t.Contains("filo") || t.Contains("bakım") || t.Contains("uçak") ? ("Filo ve bakım", d.Fleet.ToList(), new[] { "Registration", "Type", "Location", "Status", "FlightHours", "FlightCycles", "NextCheck", "HealthScore" })
              : t.Contains("ekip") || t.Contains("personel") || t.Contains("ik") || t.Contains("eğitim") ? ("Personel", d.Employees.ToList(), new[] { "Sicil", "Name", "Department", "Title", "Base", "Training", "Status" })
              : t.Contains("emniyet") || t.Contains("sms") || t.Contains("kalite") ? ("Emniyet raporları", d.SafetyReports.ToList(), new[] { "No", "Date", "Type", "AircraftOrFlight", "Risk", "Owner", "Status" })
              : t.Contains("finans") || t.Contains("maliyet") || t.Contains("bütçe") ? ("Maliyet merkezleri", d.CostCenters.ToList(), new[] { "Name", "ActualM", "BudgetM", "VariancePercent" })
              : ("Günlük uçuş planı", d.DailyFlights.ToList(), new[] { "FlightNo", "Route", "Aircraft", "Std", "Etd", "Gate", "Captain", "PaxText", "Status" });

            return Print(title, pick.data, pick.cols.Select(c => (c, "")).ToArray());
        }

        /// <summary>Verilen listeyi seçilen sütunlarla PDF'e yazar; dosya yolunu döner.</summary>
        public static string Print(string title, IList data, params (string Field, string Caption)[] cols)
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Fırat ERP Raporları");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"{Safe(title)}_{DateTime.Now:yyyyMMdd_HHmm}.pdf");

            using var host = new Form { ShowInTaskbar = false, Size = new Size(1200, 800) };
            var grid = new GridControl { Dock = DockStyle.Fill };
            var view = new GridView(grid);
            grid.MainView = view;
            host.Controls.Add(grid);
            grid.DataSource = data;
            view.PopulateColumns();
            foreach (DevExpress.XtraGrid.Columns.GridColumn c in view.Columns) c.Visible = cols.Any(x => x.Field == c.FieldName);
            for (int i = 0; i < cols.Length; i++) if (view.Columns[cols[i].Field] is { } col) { col.VisibleIndex = i; if (cols[i].Caption != "") col.Caption = cols[i].Caption; else if (Captions.TryGetValue(cols[i].Field, out var cap)) col.Caption = cap; }
            view.OptionsPrint.AutoWidth = true; view.OptionsPrint.UsePrintStyles = true; view.OptionsPrint.EnableAppearanceEvenRow = true; view.OptionsPrint.PrintFooter = false; view.RowHeight = 24;
            // Tarih alanı aynı güne aitse yalnız saat, değilse tarih ve saat yazılır.
            foreach (DevExpress.XtraGrid.Columns.GridColumn c in view.Columns) if (c.Visible && (Nullable.GetUnderlyingType(c.ColumnType) ?? c.ColumnType) == typeof(DateTime))
            {
                var pr = data.Count > 0 ? data[0]!.GetType().GetProperty(c.FieldName) : null; var days = data.Cast<object>().Select(o => pr?.GetValue(o)).OfType<DateTime>().ToList(); c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime; c.DisplayFormat.FormatString = days.All(z => z.TimeOfDay == TimeSpan.Zero) ? "dd.MM.yyyy" : days.Select(z => z.Date).Distinct().Count() <= 1 ? "HH:mm" : "dd.MM.yyyy HH:mm";
            }
            var ap = view.AppearancePrint; ap.HeaderPanel.BackColor = Color.FromArgb(16, 40, 63); ap.HeaderPanel.ForeColor = Color.White; ap.HeaderPanel.BorderColor = Color.FromArgb(16, 40, 63); ap.HeaderPanel.Font = new Font("Segoe UI Semibold", 9f); ap.Row.Font = new Font("Segoe UI", 9f); ap.Lines.BackColor = Color.FromArgb(214, 221, 227); ap.EvenRow.BackColor = Color.FromArgb(243, 247, 249);
            foreach (var x in new[] { ap.HeaderPanel, ap.Row, ap.EvenRow, ap.Lines }) { x.Options.UseBackColor = x != ap.Row; x.Options.UseForeColor = x == ap.HeaderPanel; x.Options.UseFont = x != ap.Lines && x != ap.EvenRow; }
            var link = new PrintableComponentLink(new PrintingSystem()) { Component = grid, Landscape = true, PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4, Margins = new System.Drawing.Printing.Margins(50, 50, 110, 60) };
            link.CreateMarginalHeaderArea += (s, e) =>
            {
                float w = e.Graph.ClientPageSize.Width; if (Pg.FromFile(Path.Combine("Assets", "firat-logo.png")) is { } logo) e.Graph.DrawImage(logo, new RectangleF(0, 14, 150, 43), BorderSide.None, Color.Transparent);
                e.Graph.StringFormat = new BrickStringFormat(DevExpress.Drawing.DXStringAlignment.Far, DevExpress.Drawing.DXStringAlignment.Near); e.Graph.Font = new Font("Segoe UI Semibold", 14f); e.Graph.DrawString(title, Color.FromArgb(16, 40, 63), new RectangleF(170, 10, w - 170, 30), BorderSide.None);
                e.Graph.Font = new Font("Segoe UI", 9f); e.Graph.DrawString($"{DateTime.Now.ToString("d MMMM yyyy, HH:mm", Pg.Tr)} · {data.Count} kayıt", Color.FromArgb(87, 96, 106), new RectangleF(170, 40, w - 170, 20), BorderSide.None);
            };
            link.CreateMarginalFooterArea += (s, e) => { e.Graph.Font = new Font("Segoe UI", 8f); e.Graph.StringFormat = new BrickStringFormat(DevExpress.Drawing.DXStringAlignment.Far, DevExpress.Drawing.DXStringAlignment.Near); e.Graph.DrawPageInfo(PageInfo.NumberOfTotal, "Fırat Hava Yolları ERP · Sayfa {0} / {1}", Color.FromArgb(110, 119, 129), new RectangleF(0, 10, e.Graph.ClientPageSize.Width, 20), BorderSide.None); };
            link.CreateDocument();
            link.ExportToPdf(file);
            return file;
        }

        /// <summary>Alan adı → Türkçe başlık (ekran tanımlarından).</summary>
        private static readonly Dictionary<string, string> Captions = ScreenData.Specs.SelectMany(s => s.Cols).GroupBy(c => c.Field).ToDictionary(g => g.Key, g => g.First().Caption);

        private static string Safe(string s) => new string(s.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == ' ' ? '_' : ch).ToArray());
    }
}
