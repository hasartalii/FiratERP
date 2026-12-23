using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Common;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Yolcu uygulaması. Pencere ekranı tam doldurur; başlık, menü, içerik ve asistan o anki genişliğe göre yeniden kurulur.
    /// Seçimler (şehir, tarih, yolcu) sayfa üstünde açılan kutularda, bilet alma ve ödeme ise sayfa içinde ilerler.
    /// </summary>
    public partial class PassengerWindow : DesignWindow, IMessageFilter
    {
        private readonly AppUser _user;
        private readonly PgView _head = new(), _side = new(), _main = new();
        private readonly XtraScrollableControl _scroll = new() { AlwaysScrollActiveControlIntoView = false };
        private readonly ChatPanel _chat;
        private Pop? _pop;
        private bool _chatOpen = true, _ready, _queued;
        private string _view = "main";
        private readonly Stack<string> _back = new(), _fwd = new();
        private readonly Dictionary<string, string> _form = new();
        private const float HeadH = 58, SideW = 228, ChatW = 348;
        private DbErpDataService? Db => ServiceLocator.Data as DbErpDataService;
        private static readonly System.Globalization.CultureInfo Tr = Pg.Tr;

        public PassengerWindow(AppUser user) : base(1536, 864, "Fırat Hava Yolları")
        {
            _user = user; ChromeHeight = 0; Stage.BackColor = Pg.Hex(Pg.Bg); KeyPreview = true;
            var cities = BookingService.Codes.ToDictionary(c => c, BookingService.CityOf);
            _chat = new ChatPanel(new AssistantEngine(AssistantEngine.Mode.Passenger, ServiceLocator.Data, user, cities, (f, t, d) => { var o = BookingService.Search(f, t, d, 1).OrderBy(x => x.Economy).FirstOrDefault(); return o == null ? null : (o.FlightNo, o.Departure, o.Economy); }), user, "Fırat Asistan", "Sorunuzu istediğiniz gibi yazın", false) { Dock = DockStyle.None };
            _chat.Command += Run; _chat.CloseRequested += () => { _chatOpen = false; Relayout(); };
            Stage.Controls.Add(_head); Stage.Controls.Add(_side); Stage.Controls.Add(_chat); Stage.Controls.Add(_scroll); _scroll.Controls.Add(_main);
            _scroll.Appearance.BackColor = Pg.Hex(Pg.Bg); _scroll.Appearance.Options.UseBackColor = true;
            _head.InputEnter += (_, n) => HeadSearch(_head.InputText(n) ?? ""); _main.InputEnter += (_, _) => EnterPressed();
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) ClosePop(); };
            Application.AddMessageFilter(this); FormClosed += (_, _) => { Application.RemoveMessageFilter(this); ClosePop(); };
            if (Db != null) { Action<Type> ch = _ => { if (!IsHandleCreated || IsDisposed || _queued || _view is "pax" or "pay") return; _queued = true; BeginInvoke(new Action(() => { _queued = false; if (!IsDisposed) RenderAll(true); })); }; Db.Changed += ch; FormClosed += (_, _) => Db.Changed -= ch; }
            var beat = new System.Windows.Forms.Timer { Interval = 15000 }; beat.Tick += (_, _) => { if (_view == "status" && _pop == null && !_main.Inputs.Values.Any(e => e.ContainsFocus)) RenderPage(); }; beat.Start(); FormClosed += (_, _) => beat.Dispose();
            _ready = true; MakeFullScreen(false); RenderAll(false);
        }

        // ------------------------------------------------------------------ ölçü ve yerleşim
        private float VW => Stage.ClientSize.Width / Zoom;
        private bool ChatShown => _chatOpen;
        private float PageW => VW - SideW - (ChatShown ? ChatW : 0);
        protected override float ComputeZoom() { var c = Stage.ClientSize; return c.Width < 200 || c.Height < 200 ? 1f : Math.Clamp(Math.Min(c.Width / 1536f, c.Height / 864f), .75f, 2.5f); }
        protected override void LayoutRegions() { if (_ready) RenderAll(true); }
        private void Relayout() => RenderAll(true);
        protected override void OnSurfaceMouseDown(DesignRegion region, Point design, MouseEventArgs e) { }

        private void RenderAll(bool keepScroll)
        {
            if (!_ready || Stage.ClientSize.Width < 200) return; ClosePop(); int h = S(HeadH), sw = S(SideW), cw = ChatShown ? S(ChatW) : 0, W = Stage.ClientSize.Width, H = Stage.ClientSize.Height;
            _head.Render(Head(), HeadH, Pg.Navy); _head.Location = Point.Empty; _side.Render(Side(H / Zoom - HeadH), H / Zoom - HeadH, Pg.White); _side.Location = new Point(0, h);
            _chat.Visible = cw > 0; _chat.Bounds = new Rectangle(W - cw, h, Math.Max(1, cw), H - h); _scroll.Bounds = new Rectangle(sw, h, W - sw - cw, H - h); RenderPage(keepScroll);
        }

        private readonly List<Control> _extra = new();
        internal void RenderPage(bool keepScroll = true)
        {
            ClosePop(); int y = keepScroll ? -_scroll.AutoScrollPosition.Y : 0; _main.Harvest(_form); foreach (var c in _extra) { _main.Controls.Remove(c); c.Dispose(); } _extra.Clear(); _cardView = null;
            var p = new Pg(PageW, Zoom, _form) { Y = 26 }; Draw(p); _scroll.SuspendLayout(); _scroll.AutoScrollPosition = Point.Empty; _main.Render(p, Math.Max(p.Y + 30, Stage.ClientSize.Height / Zoom - HeadH)); _main.Location = Point.Empty; AfterRender(); _scroll.ResumeLayout(true);
            if (keepScroll && y > 0) _scroll.AutoScrollPosition = new Point(0, y);
        }

        internal void Go(string view, bool history = true)
        {
            if (view != _view && history) { _back.Push(_view); _fwd.Clear(); } _view = view; _side.Render(Side(Stage.ClientSize.Height / Zoom - HeadH), Stage.ClientSize.Height / Zoom - HeadH, Pg.White); _head.Render(Head(), HeadH, Pg.Navy); RenderPage(false);
        }

        // ------------------------------------------------------------------ fare: kaydırma ve açık kutuyu kapatma
        public bool PreFilterMessage(ref Message m)
        {
            if (IsDisposed || ActiveForm != this) return false; var pos = MousePosition;
            if (m.Msg is 0x201 or 0x204 && _pop != null && !_pop.RectangleToScreen(_pop.ClientRectangle).Contains(pos)) { ClosePop(); return false; }
            if (m.Msg != 0x20A || !_scroll.RectangleToScreen(_scroll.ClientRectangle).Contains(pos)) return false; if (_pop != null) return true;
            int delta = (short)((long)m.WParam >> 16), max = Math.Max(0, _main.Height - _scroll.ClientSize.Height), cur = -_scroll.AutoScrollPosition.Y, next = Math.Clamp(cur - (int)(delta / 120.0 * _scroll.ClientSize.Height / 6), 0, max);
            if (next != cur) { _scroll.AutoScrollPosition = new Point(0, next); _scroll.Update(); } return true;
        }

        // ------------------------------------------------------------------ açılır kutu
        private sealed class Pop : Panel
        {
            public PgView View { get; } = new(); public TextEdit? Search { get; } private readonly Func<string, Pg> _build; private readonly float _z;
            public Pop(float z, float w, bool search, Func<string, Pg> build)
            {
                _z = z; _build = build; BackColor = Color.White; int top = 1;
                if (search) { Search = new TextEdit { Location = new Point((int)(16 * z), (int)(14 * z)) }; Search.Properties.AutoHeight = false; Search.Properties.NullValuePrompt = "Şehir veya havalimanı kodu"; Search.Properties.Appearance.Font = new Font("Segoe UI", 14.5f * z, GraphicsUnit.Pixel); Search.Size = new Size((int)((w - 32) * z), (int)(38 * z)); Search.EditValueChanged += (_, _) => Fill(); Controls.Add(Search); top = (int)(58 * z); }
                View.Location = new Point(1, top); Controls.Add(View); Width = (int)(w * z) + 2; Fill();
            }
            public void Fill() { var p = _build(Search?.Text ?? ""); View.Render(p, p.Y + 14, Pg.White); Size = new Size(View.Right + 1, View.Bottom + 1); }
            protected override void OnPaint(PaintEventArgs e) { using var p = new Pen(Color.FromArgb(200, 208, 215)); e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
        }
        private void ClosePop() { if (_pop == null) return; var p = _pop; _pop = null; Stage.Controls.Remove(p); if (IsHandleCreated) BeginInvoke(new Action(p.Dispose)); else p.Dispose(); }
        /// <summary>Sayfadaki bir alanın altında kutu açar (x, y: kaynağın tasarım konumu).</summary>
        private void ShowPop(Control from, float x, float y, float w, Action<Pg, string> build, bool search = false)
        {
            ClosePop(); _pop = new Pop(Zoom, w, search, q => { var p = new Pg(w, Zoom) { Y = search ? 6 : 16 }; build(p, q); return p; });
            var at = Stage.PointToClient(from.PointToScreen(new Point(S(x), S(y)))); int px = Math.Clamp(at.X, 8, Math.Max(8, Stage.ClientSize.Width - _pop.Width - 8)), py = at.Y; if (py + _pop.Height > Stage.ClientSize.Height - 8) py = Math.Max(S(HeadH) + 6, Stage.ClientSize.Height - _pop.Height - 8);
            _pop.Location = new Point(px, py); Stage.Controls.Add(_pop); _pop.BringToFront(); _pop.Search?.Focus();
        }

        // ------------------------------------------------------------------ başlık ve menü
        private static readonly Dictionary<string, string> Titles = new() { ["main"] = "Ana sayfa", ["trips"] = "Seyahatlerim", ["explore"] = "Keşfet", ["miles"] = "Fırat Miles", ["status"] = "Uçuş durumu", ["help"] = "Yardım merkezi", ["settings"] = "Hesap ve ayarlar", ["search"] = "Uçuş seçimi", ["pax"] = "Yolcu bilgileri", ["pay"] = "Ödeme", ["done"] = "Onay", ["seat"] = "Online check-in", ["pass"] = "Biniş kartı" };

        private Pg Head()
        {
            var p = new Pg(VW, Zoom, null); p.Img(p.Gradient(VW, HeadH, 0, "#0B1F33", "#12344F"), 0, 0, VW, HeadH);
            p.Img(DesignState.Load("Yolcu").Images.Get("r1"), 22, 14, 99, 30); void B(string ic, float x, string l, Action a, bool on = true) { p.Ico(ic, x + 7, 20, 18, on ? "#FFFFFF" : "#5D7385"); p.Hit(x, 13, 32, 32, l, a); }
            B("back", SideW + 6, "Geri", () => { if (_back.Count > 0) { _fwd.Push(_view); Go(_back.Pop(), false); } }, _back.Count > 0); B("fwd", SideW + 40, "İleri", () => { if (_fwd.Count > 0) { _back.Push(_view); Go(_fwd.Pop(), false); } }, _fwd.Count > 0);
            p.T(Titles.GetValueOrDefault(_view, ""), SideW + 84, 18, 15, "#FFFFFF", true);
            float sw = Math.Min(420, VW * .27f), sx = (VW - sw) / 2; p.Box(sx, 11, sw, 36, "#1E3B53", 10, "#365169"); p.Ico("search", sx + 12, 20, 18, "#A9BCCB"); p.In("top", sx + 40, 19, sw - 52, 20, "Şehir, sefer no veya konu ara", "", 14, false, "#1E3B53", "#FFFFFF");
            float x = VW - 44; p.Ico("close", x + 8, 21, 16, "#DCE6EE"); p.Hit(x, 13, 32, 32, "Kapat", Close); x -= 38; p.Ico("min", x + 8, 21, 16, "#DCE6EE"); p.Hit(x, 13, 32, 32, "Küçült", () => WindowState = FormWindowState.Minimized);
            float nw = Math.Max(p.Measure(_user.FullName, 13.5f, true), 96) + 62; x -= nw + 12; p.Box(x, 9, nw, 40, "#1B3850", 20); p.Img(p.Gradient(32, 32, 16, "#E9D5A6", "#C9A35A", 45), x + 4, 13, 32, 32); p.T(_user.Initials, x + 4, 20, 12.5f, "#3B2A0A", true, 32, 1); p.T(_user.FullName, x + 44, 11, 13.5f, "#FFFFFF", true); p.T($"{_user.MilesTier ?? "Classic"} · {_user.MilesBalance.ToString("N0", Tr)} mil", x + 44, 28.5f, 11.5f, "#C7D4DE"); var ux = x; p.Hit(x, 9, nw, 40, "Hesap menüsü", () => UserMenu(ux, nw));
            x -= 44; p.Ico("bell", x + 8, 19, 20, "#FFFFFF"); if (Upcoming().Count > 0) p.Box(x + 21, 17, 9, 9, "#E5484D", 4.5f, Pg.Navy); var bx = x; p.Hit(x, 11, 36, 36, "Bildirimler", () => NoticePop(bx - 330));
            if (!ChatShown) { float w = 134; x -= w + 8; p.Box(x, 11, w, 36, "#17616B", 18); p.Ico("chat", x + 14, 20, 18, "#FFFFFF"); p.T("Fırat Asistan", x + 38, 19, 13, "#FFFFFF", true); p.Hit(x, 11, w, 36, "Fırat Asistan", OpenChat); }
            return p;
        }
        private void OpenChat() { _chatOpen = true; Relayout(); _chat.FocusInput(); }

        private Pg Side(float h)
        {
            var p = new Pg(SideW, Zoom); p.Box(SideW - 1, 0, 1, h, Pg.Line); p.Btn("Uçuş ara", 16, 18, () => { NewSearch(null); Go("search"); }, true, "search", 46, SideW - 32); float y = 82;
            void Item(string ic, string text, string view, Action? a = null, int badge = 0) { bool on = _view == view || view == "trips" && _view is "seat" or "pass" && view == "trips" || view == "main" && false; if (on) { p.Box(10, y, SideW - 20, 42, Pg.TealSoft, 10); p.Box(10, y + 11, 3, 20, Pg.Teal, 1.5f); } p.Ico(ic, 26, y + 11, 20, on ? Pg.Teal : Pg.Soft); p.T(text, 58, y + 11, 14.5f, on ? "#0E565C" : "#33404C", on); if (badge > 0) { p.Box(SideW - 48, y + 10, 24, 22, "#DCEFEF", 11); p.T(badge.ToString(), SideW - 48, y + 12.5f, 12, "#0E565C", true, 24, 1); } p.Hit(10, y, SideW - 20, 42, text, a ?? (() => Go(view))); y += 46; }
            Item("home", "Ana sayfa", "main"); Item("ticket", "Seyahatlerim", "trips", () => { _pnr = ""; Go("trips"); }, Upcoming().Count); Item("pin", "Keşfet", "explore"); Item("star", "Fırat Miles", "miles"); Item("radar", "Uçuş durumu", "status"); y += 6; p.HLine(20, y, SideW - 40); y += 12; Item("help", "Yardım merkezi", "help"); Item("sliders", "Hesap ve ayarlar", "settings"); Item("logout", "Çıkış yap", "-", SignOut);
            if (h - y > 200 && Upcoming().FirstOrDefault() is { Cabin: not "Business" } t) { float cy = h - 166; p.Img(p.Gradient(SideW - 32, 124, 16, Pg.Navy, "#1B4B6A", 30, true), 16, cy, SideW - 32, 124); p.T("KABİN YÜKSELTME", 32, cy + 16, 11, "#E9D5A6", true); p.Wrap($"{t.ToCity} uçuşunuzu Business'a yükseltin", 32, cy + 36, SideW - 64, 14, "#FFFFFF", true, 1.35f, 2); p.T("Teklif ver ›", 32, cy + 90, 13, "#8FD6D9", true); p.Hit(16, cy, SideW - 32, 124, "Kabin yükseltme", () => Request("Yükseltme teklifi", "Business sınıfı için teklifiniz (₺):", "2500")); }
            p.Box(18, h - 26, 7, 7, Db != null ? "#2DA44E" : "#C98A00", 3.5f); p.T(Db != null ? "Çevrimiçi" : "Örnek veri modu", 32, h - 31, 12, Pg.Mute); return p;
        }

        private void SignOut() { if (Dlg.Ask(this, "Çıkış yap", "Oturumunuz kapatılıp giriş ekranına dönülsün mü?")) (Tag as Action ?? Close)(); }
        private void UserMenu(float x, float w) => ShowPop(_head, x + w - 270, 54, 270, (p, _) =>
        {
            p.T(_user.FullName, 18, p.Y, 15, Pg.Navy, true); p.T(_user.Id, 18, p.Y + 21, 12.5f, Pg.Mute, false, 234); p.Y += 48; p.HLine(18, p.Y, 234); p.Y += 6;
            foreach (var (ic, t, a) in new (string, string, Action)[] { ("user", "Hesap ve ayarlar", () => Go("settings")), ("star", "Fırat Miles", () => Go("miles")), ("list", "Taleplerim", () => Go("settings")), ("key", "Şifremi değiştir", ChangePassword), ("logout", "Çıkış yap", SignOut) }) { p.Ico(ic, 20, p.Y + 10, 18, ic == "logout" ? Pg.Red : Pg.Soft); p.T(t, 50, p.Y + 9, 14, ic == "logout" ? Pg.Red : Pg.Ink); var r = a; p.Hit(8, p.Y, 254, 38, "Menü · " + t, () => { ClosePop(); r(); }); p.Y += 40; }
        });
        private void NoticePop(float x) => ShowPop(_head, x, 54, 366, (p, _) =>
        {
            p.T("Bildirimler", 18, p.Y, 16, Pg.Navy, true); p.Y += 32; var l = Upcoming().Select(t => (t.Departure, T: $"{t.FlightNo} · {t.FromCity} → {t.ToCity}", D: t.Status.Contains("Check") ? "Check-in tamamlandı" : $"Check-in {t.Departure.AddHours(-24).ToString("d MMM HH:mm", Tr)}", V: "trips")).Concat(Miles().OrderByDescending(m => m.Date).Take(3).Select(m => (m.Date, T: m.Title, D: $"{m.Miles.ToString("+#,0;−#,0", Tr)} mil · {m.Date.ToString("d MMM yyyy", Tr)}", V: "miles"))).ToList();
            if (l.Count == 0) { p.T("Yeni bildirim yok.", 18, p.Y, 13.5f, Pg.Soft); p.Y += 26; } foreach (var n in l) { var v = n.V; p.HLine(18, p.Y, 330); p.Ico(v == "trips" ? "plane" : "star", 20, p.Y + 14, 18, Pg.Teal); p.T(n.T, 50, p.Y + 9, 13.5f, Pg.Ink, true, 296); p.T(n.D, 50, p.Y + 28, 12.5f, Pg.Mute, false, 296); p.Hit(8, p.Y + 2, 350, 48, "Bildirim · " + n.T, () => { ClosePop(); Go(v); }); p.Y += 52; }
        });

        // ------------------------------------------------------------------ asistan komutları
        private void Run(string cmd)
        {
            var a = cmd.Split(':'); string A(int i) => a.Length > i ? a[i] : "";
            switch (a[0])
            {
                case "search": NewSearch(A(1) == "" ? null : A(1)); if (A(3) != "" && Network.IsRoute(A(3), _q.To)) _q.From = A(3); if (DateTime.TryParse(A(2), out var d) && d >= DateTime.Today) _q.Date = d; Go("search"); break;
                case "trips": case "miles": case "settings": case "help": case "explore": _pnr = ""; Go(a[0]); break;
                case "status": _flightNo = A(1); Go("status"); break;
                case "checkin": if (Upcoming().FirstOrDefault() is { } t) CheckIn(t); break; case "boarding": if (Upcoming().FirstOrDefault(x => x.Status.Contains("Check")) is { } bp) { _pnr = bp.Pnr; Go("pass"); } break;
                case "change": Go("trips"); if (Upcoming().FirstOrDefault() is { } c) ChangePop(c, PageW * .5f, 200, DateTime.TryParse(A(1), out var nd) ? nd : null); break;
                case "bag": Request("Ek bagaj", $"Kaç kg ek bagaj istiyorsunuz? (kg başına ₺{BusinessRules.ExtraBagPerKg:N0})", "10 kg"); break; case "meal": Request("Özel menü", "Menü tercihiniz:", "Vejetaryen"); break; case "assist": Request("Özel yardım", "İhtiyacınızı yazın:", "Tekerlekli sandalye"); break; case "bagtrack": Request("Bagaj takibi", "Bagaj etiket numaranız:", ""); break;
                case "agent": SaveRequest("Müşteri hizmetleri", cmd.Length > 6 ? cmd[6..] : "Aranma talebi"); break;
            }
        }
        private void HeadSearch(string t)
        {
            t = t.Trim(); if (t == "") return; var n = AssistantEngine.Norm(t); var c = BookingService.Codes.FirstOrDefault(x => AssistantEngine.Norm(BookingService.CityOf(x)).StartsWith(n) || x.Equals(t, StringComparison.OrdinalIgnoreCase));
            if (c != null) { NewSearch(c); Go("search"); return; } if (ServiceLocator.Data.Traffic.Board.FirstOrDefault(f => f.FlightNo.Replace(" ", "").Contains(t.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)) is { } f1) { _flightNo = f1.FlightNo; Go("status"); return; }
            if (!ChatShown) OpenChat(); _chat.Ask(t);
        }
        private void EnterPressed() { if (_view == "status") { _main.Harvest(_form); RenderPage(); } }

        internal IEnumerable<(string Name, Action Run)> AllActions(string part) => ((part == "head" ? _head : part == "side" ? _side : part == "pop" ? _pop?.View : _main)?.Page?.Actions ?? new()).Select(a => (a.Key.label, a.Value));
        internal ChatPanel Chat => _chat;
        internal void SetField(string k, string v) { _form[k] = v; if (_main.Field(k).E is { } e) e.Text = v; }
    }
}
