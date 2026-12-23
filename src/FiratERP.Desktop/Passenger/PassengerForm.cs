using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraBars.FluentDesignSystem;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Passenger
{
    /// <summary>
    /// Yolcu masaüstü uygulaması (1600×1000). DevExpress FluentDesignForm: solda hamburger menü (AccordionControl),
    /// ortada içerik, sağda yerleşik Fırat Asistan sohbet paneli.
    /// </summary>
    public class PassengerForm : FluentDesignForm
    {
        private readonly AppUser _user;
        private readonly IErpDataService _data = ServiceLocator.Data;
        private readonly FluentDesignFormContainer _container = new() { Dock = DockStyle.Fill };
        private readonly AccordionControl _nav = new();
        private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.Hex("#F4F6F9"), Padding = new Padding(28, 20, 28, 24) };
        private readonly ChatPanel _chat;
        private readonly Dictionary<string, Func<Control>> _views;

        public PassengerForm(AppUser user)
        {
            _user = user;
            Text = "Fırat Hava Yolları";
            Size = new Size(1600, 1000);
            StartPosition = FormStartPosition.CenterScreen;
            var icon = Theme.Asset("firat-mark.png");
            if (icon is Bitmap bmp) Icon = Icon.FromHandle(bmp.GetHicon());

            _views = new()
            {
                ["home"] = HomeView, ["trips"] = TripsView, ["explore"] = ExploreView, ["miles"] = MilesView, ["status"] = StatusView,
            };

            // menü
            _nav.Dock = DockStyle.Left;
            _nav.ViewType = AccordionControlViewType.HamburgerMenu;
            _nav.OptionsMinimizing.AllowMinimizeMode = DevExpress.Utils.DefaultBoolean.True;
            _nav.Width = 240;
            foreach (var (key, text) in new[] { ("home", "Ana sayfa"), ("trips", "Seyahatlerim"), ("explore", "Keşfet"), ("miles", "Fırat Miles"), ("status", "Uçuş durumu") })
                _nav.Elements.Add(new AccordionControlElement(ElementStyle.Item) { Text = text, Tag = key });
            var signOut = new AccordionControlElement(ElementStyle.Item) { Text = "Çıkış yap" };
            signOut.Click += (_, __) => (Tag as Action)?.Invoke();
            _nav.Elements.Add(signOut);
            _nav.ElementClick += (_, e) => { if (e.Element.Tag is string k) Show(k); };
            NavigationControl = _nav;

            // sağ: asistan
            _chat = new ChatPanel(new AssistantEngine(AssistantEngine.Mode.Passenger, _data), user, "Fırat Asistan", "Rezervasyon, bagaj, check-in ve Miles soruları", true);
            var chatHost = new Panel { Dock = DockStyle.Right, Width = 400, Padding = new Padding(0), BackColor = Color.White };
            chatHost.Controls.Add(_chat);
            var divider = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Theme.Border };

            _container.Controls.Add(_content);
            _container.Controls.Add(divider);
            _container.Controls.Add(chatHost);
            Controls.Add(_container);
            Controls.Add(_nav);
            ControlContainer = _container;

            // üst çubuk (Fluent başlık çubuğu): kullanıcı ve Miles bakiyesi
            var bar = new FluentDesignFormControl { FluentDesignForm = this };
            var who = new DevExpress.XtraBars.BarStaticItem { Caption = $"{user.FullName} · {user.MilesTier} · {user.MilesBalance:N0} mil" };
            bar.Items.Add(who);
            bar.TitleItemLinks.Add(who);
            FluentDesignFormControl = bar;
            Controls.Add(bar);

            Load += (_, __) => Show("home");
        }

        public void ShowView(string key) => Show(key);

        private void Show(string key)
        {
            SuspendLayout();
            foreach (Control c in _content.Controls) c.Dispose();
            _content.Controls.Clear();
            var v = _views[key]();
            v.Dock = DockStyle.Fill;
            _content.Controls.Add(v);
            ResumeLayout(true);
        }

        private static VStack Page() => new() { Dock = DockStyle.Fill, BackColor = Theme.Hex("#F4F6F9"), Padding = new Padding(0), AutoScroll = true, Gap = 18 };

        // ------------------------------------------------------------------ ANA SAYFA
        private Control HomeView()
        {
            var p = Page();
            var next = _data.TripsFor(_user.Id).Where(t => t.Upcoming).OrderBy(t => t.Departure).FirstOrDefault();
            int days = next == null ? 0 : (int)(next.Departure.Date - _data.OperationClock.Date).TotalDays;
            p.Add(new WindowSceneControl
            {
                Greeting = $"İyi akşamlar, {_user.FullName.Split(' ')[0]}",
                Headline = next == null ? "Yeni bir rota keşfetmeye ne dersiniz?" : $"Bir sonraki yolculuğunuz {days} gün sonra",
                Sub = next == null ? "Keşfet sekmesinde haftanın rotaları sizi bekliyor" : $"{next.FlightNo} · {next.FromCity} → {next.ToCity} · {next.Departure:d MMM HH:mm}",
            }, 280);

            var actions = new Columns(
                QuickAction("Online check-in", "Kalkıştan 24 saat önce açılır", () => _chat.Ask("Check-in ne zaman açılıyor?")),
                QuickAction("Koltuk seçimi", "14C ve 14D · değiştirilebilir", () => Show("trips")),
                QuickAction("Ek bagaj", "Mil ile de ödeyebilirsiniz", () => _chat.Ask("Ek bagaj hakkı nasıl alırım?")),
                QuickAction("Uçuş durumu", "Anlık kapı ve saat bilgisi", () => Show("status"))) { Gap = 14 };
            p.Add(actions, 96);

            if (next != null) p.Add(new BoardingPassControl { Trip = next, PassengerName = _user.FullName }, 220);
            p.Add(Ui.Label("Haftanın rotaları", 15f, FontStyle.Bold, Theme.Navy), 30);
            p.Add(Tiles(_data.Destinations.Take(4)), 210);
            return p;
        }

        private Control QuickAction(string title, string sub, Action click)
        {
            var card = Ui.Card(null, null, null);
            card.Cursor = Cursors.Hand; card.Padding = new Padding(18, 14, 18, 14);
            var t = Ui.Label(title, 11f, FontStyle.Bold, Theme.Navy); t.Location = new Point(18, 18);
            var s = Ui.Label(sub, 9f, FontStyle.Regular, Theme.Muted); s.Location = new Point(18, 46);
            card.Controls.Add(t); card.Controls.Add(s);
            foreach (Control c in new Control[] { card, t, s }) c.Click += (_, __) => click();
            return card;
        }

        private Control Tiles(IEnumerable<Destination> items)
        {
            var row = new Columns { Gap = 14 };
            foreach (var d in items)
            {
                var tile = new DestinationTile(d);
                tile.Picked += (_, __) => _chat.Ask($"{d.Name} için uçuş var mı?");
                row.Weight(tile);
            }
            return row;
        }

        // ------------------------------------------------------------------ SEYAHATLERİM
        private Control TripsView()
        {
            var p = Page();
            var trips = _data.TripsFor(_user.Id);
            p.Add(Header("Seyahatlerim", $"{trips.Count(t => t.Upcoming)} yaklaşan · {trips.Count(t => !t.Upcoming)} geçmiş yolculuk"), 62);
            foreach (var t in trips.Where(t => t.Upcoming).OrderBy(t => t.Departure))
                p.Add(new BoardingPassControl { Trip = t, PassengerName = _user.FullName }, 220);
            var grid = Grids.Create(trips.Where(t => !t.Upcoming), out var gv, new Col("Pnr", "PNR", 80), new Col("FlightNo", "Sefer", 80), new Col("FromCity", "Nereden", 110), new Col("ToCity", "Nereye", 110),
                new Col("Departure", "Tarih", 130, "dd.MM.yyyy HH:mm"), new Col("Seats", "Koltuk", 80), new Col("Status", "Durum", 110));
            gv.OptionsView.ShowGroupPanel = false; gv.OptionsView.ShowAutoFilterRow = false;
            Grids.StatusColumn(gv, "Status");
            p.Add(Ui.Card("Geçmiş yolculuklar", "Fatura ve mil dökümü için satıra çift tıklayın", grid), 220);
            return p;
        }

        // ------------------------------------------------------------------ KEŞFET
        private Control ExploreView()
        {
            var p = Page();
            p.Add(Header("Keşfet", "Fırat Hava Yolları ile uçabileceğiniz rotalar · fiyatlar örnek değildir, canlı fiyat entegrasyonu sonraki aşamada"), 62);

            // arama şeridi
            var search = Ui.Card(null, null, null); search.Padding = new Padding(18);
            var from = new ComboBoxEdit { Location = new Point(18, 30), Width = 200 }; from.Properties.Items.AddRange(new[] { "İstanbul (IST)", "Ankara (ESB)", "İzmir (ADB)" }); from.SelectedIndex = 0;
            var to = new ComboBoxEdit { Location = new Point(232, 30), Width = 200 }; to.Properties.Items.AddRange(_data.Destinations.Select(d => d.Subtitle).ToArray()); to.SelectedIndex = 0;
            var date = new DateEdit { Location = new Point(446, 30), Width = 160, DateTime = new DateTime(2027, 1, 7) };
            var pax = new SpinEdit { Location = new Point(620, 30), Width = 80, Value = 1 }; pax.Properties.MinValue = 1; pax.Properties.MaxValue = 9;
            var go = Ui.Button("Uçuş ara", true, (_, __) => _chat.Ask($"{to.Text} için {date.DateTime:d MMMM} tarihinde uçuş var mı?")); go.Location = new Point(716, 28); go.Width = 140;
            foreach (var (txt, x) in new[] { ("Nereden", 18), ("Nereye", 232), ("Gidiş", 446), ("Yolcu", 620) }) { var l = Ui.Label(txt, 8.5f, FontStyle.Bold, Theme.Muted); l.Location = new Point(x, 10); search.Controls.Add(l); }
            search.Controls.AddRange(new Control[] { from, to, date, pax, go });
            p.Add(search, 84);

            p.Add(Ui.Label("Yurt içi", 13f, FontStyle.Bold, Theme.Navy), 26);
            p.Add(Tiles(_data.Destinations.Where(d => d.Domestic)), 210);
            p.Add(Ui.Label("Yurt dışı", 13f, FontStyle.Bold, Theme.Navy), 26);
            p.Add(Tiles(_data.Destinations.Where(d => !d.Domestic)), 210);
            return p;
        }

        // ------------------------------------------------------------------ FIRAT MILES
        private Control MilesView()
        {
            var p = Page();
            p.Add(Header("Fırat Miles", "Uçtukça kazanın · bilet, kabin yükseltme ve ek bagajda harcayın"), 62);
            var card = new MilesCardControl { HolderName = _user.FullName, Number = _user.MilesNumber ?? "", Tier = _user.MilesTier ?? "Classic", Balance = _user.MilesBalance };
            var perks = Ui.Fields(("Ek bagaj hakkı", "+10 kg"), ("Lounge erişimi", "Yurt içi ve dış hat"), ("Öncelikli check-in", "Var"), ("Kabin yükseltme", "Mil ile, uygunluğa göre"), ("Statü geçerliliği", "31.03.2027'ye kadar"));
            p.Add(new HStack().Fixed(card, 460).Weight(Ui.Card("Elite ayrıcalıklarınız", null, perks)), 250);
            var grid = Grids.Create(_data.MilesActivityFor(_user.Id).OrderByDescending(a => a.Date), out var gv, new Col("Date", "Tarih", 100, "dd.MM.yyyy"), new Col("Title", "Hareket", 320), new Col("Miles", "Mil", 100, "+#,##0;-#,##0", true));
            gv.OptionsView.ShowGroupPanel = false; gv.OptionsView.ShowAutoFilterRow = false;
            gv.RowCellStyle += (s, e) => { if (e.Column.FieldName == "Miles" && e.CellValue is int m) e.Appearance.ForeColor = m >= 0 ? Theme.Good.Fg : Theme.Bad.Fg; };
            p.Add(Ui.Card("Mil hareketleri", "Son 12 ay", grid), 260);
            return p;
        }

        // ------------------------------------------------------------------ UÇUŞ DURUMU
        private Control StatusView()
        {
            var p = Page();
            p.Add(Header("Uçuş durumu", "Sefer numarası ile anlık kapı, saat ve rötar bilgisi"), 62);
            var box = Ui.Card(null, null, null); box.Padding = new Padding(18);
            var input = new TextEdit { Location = new Point(18, 20), Width = 260, Text = "XY 2118" };
            input.Properties.NullValuePrompt = "Sefer no (ör. XY 2118)";
            var result = new Panel { Location = new Point(18, 66), Size = new Size(900, 160), BackColor = Color.White };
            void Find()
            {
                result.Controls.Clear();
                var q = (input.Text ?? "").Replace(" ", "").ToUpperInvariant();
                var live = _data.LiveFlights.FirstOrDefault(f => f.FlightNo.Replace(" ", "") == q);
                var plan = _data.DailyFlights.FirstOrDefault(f => f.FlightNo.Replace(" ", "") == q);
                Control body = live != null
                    ? Ui.Fields(("Sefer", $"{live.FlightNo} · {live.Route}"), ("Durum", live.Phase + (live.Delayed ? " · rötarlı" : "")), ("Kalkış", live.Atd.ToString("HH:mm")), ("Tahmini varış", live.Eta.ToString("HH:mm")), ("İrtifa / hız", $"{live.FlightLevel} · {live.GroundSpeedKt} kt"))
                    : plan != null
                        ? Ui.Fields(("Sefer", $"{plan.FlightNo} · {plan.Route}"), ("Durum", plan.Status), ("Planlanan", plan.Std.ToString("HH:mm")), ("Tahmini", plan.Etd?.ToString("HH:mm") ?? "—"), ("Kapı", plan.Gate))
                        : Ui.Label("Bu sefer bugünkü örnek veride bulunamadı. Örnek: XY 2118, XY 2231.", 10f, FontStyle.Regular, Theme.Muted, true);
                body.Dock = DockStyle.Fill; result.Controls.Add(body);
            }
            var go = Ui.Button("Sorgula", true, (_, __) => Find()); go.Location = new Point(290, 18); go.Width = 120;
            input.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) Find(); };
            box.Controls.AddRange(new Control[] { input, go, result });
            Find();
            p.Add(box, 260);
            var map = Maps.LiveFlights(_data.LiveFlights, _data.Airports, "XY 2118");
            p.Add(Ui.Card("Şu an havadaki Fırat uçuşları", "Harita · anlık konumlar", map), 420);
            return p;
        }

        private static Control Header(string title, string sub)
        {
            var panel = new Panel { BackColor = Theme.Hex("#F4F6F9") };
            var t = Ui.Label(title, 20f, FontStyle.Bold, Theme.Navy); t.Location = new Point(0, 0);
            var s = Ui.Label(sub, 10f, FontStyle.Regular, Theme.Muted); s.Location = new Point(2, 38);
            panel.Controls.Add(t); panel.Controls.Add(s);
            return panel;
        }
    }
}
