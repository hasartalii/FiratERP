using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Bir tasarım ekranının dikdörtgen bölgesini gösteren DevExpress HtmlContentControl.
    /// Aynı şablon farklı bölgelerde (sabit başlık, kaydırılan gövde, sohbet paneli...) kaydırılarak kullanılır.
    /// </summary>
    public class DesignRegion : HtmlContentControl
    {
        public Rectangle Area { get; private set; }
        /// <summary>Tasarım px → ekran px oranı. Pencere ekrana sığacak şekilde ölçekler; metin vektörel çizildiği için keskin kalır.</summary>
        public float Zoom { get; private set; } = 1f;
        private Size Scaled(Size s) => new((int)Math.Round(s.Width * Zoom), (int)Math.Round(s.Height * Zoom));
        private Point ToDesign(MouseEventArgs e) => new((int)(e.X / Zoom) + Area.X, (int)(e.Y / Zoom) + Area.Y);

        public void SetZoom(float zoom)
        {
            if (Math.Abs(zoom - Zoom) < 0.001f) return;
            Zoom = zoom; Size = Scaled(Area.Size);
            var c = Current; Current = null;
            if (c != null) Show(c);
        }
        public DesignState? Current { get; private set; }
        public Dictionary<string, BaseEdit> Inputs { get; } = new();
        /// <summary>Şablondaki örnek metinleri canlı veriyle değiştirmek için (ör. mil bakiyesi).</summary>
        public Func<string, string>? TextFilter { get => _filter; set { if (_filter == null && value == null) return; _filter = value; Current = null; } }
        private Func<string, string>? _filter;

        /// <summary>Aynı durumu yeniden çizer (TextFilter verisi değiştiğinde).</summary>
        private bool _restoring;
        public void Refresh(bool rebuild)
        {
            var c = Current; if (c == null) return;
            var keep = Inputs.ToDictionary(i => i.Key, i => i.Value.EditValue); var marks = _marks.ToList();
            Current = null; Show(c);
            _restoring = true;   // değerler geri yazılırken "kullanıcı seçti" sayılmasın (sonsuz yenileme olurdu)
            try { foreach (var (k, v) in keep) if (Inputs.TryGetValue(k, out var e) && !Equals(e.EditValue, v)) e.EditValue = v; }
            finally { _restoring = false; }
            foreach (var m in marks) _marks[m.Key] = m.Value;
        }

        /// <summary>Tasarımdaki bir öğeye tıklandı (meta, tasarım koordinatı).</summary>
        public event Action<DesignRegion, ClickMeta>? ItemClick;
        /// <summary>Boş bir alana tıklandı (tasarım koordinatı).</summary>
        public event Action<DesignRegion, Point, MouseEventArgs>? SurfaceMouseDown;
        /// <summary>Bir giriş kutusunda Enter'a basıldı.</summary>
        public event Action<DesignRegion, string>? InputEnter;

        public DesignRegion(Rectangle area)
        {
            Area = area;
            Size = area.Size;
            Margin = Padding.Empty;
            // Tıklamalar tasarım koordinatıyla eşlenir (öğe kimliğine bağlı kalmadan, iç içe metinlerde de çalışır).
            MouseDown += (s, e) =>
            {
                var p = ToDesign(e);
                if (HitTest(p) == null) SurfaceMouseDown?.Invoke(this, p, e);
            };
            MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                var c = HitTest(ToDesign(e));
                if (c != null) ItemClick?.Invoke(this, c);
            };
            MouseLeave += (s, e) => SetHover(null);
            MouseMove += (s, e) =>
            {
                var c = HitTest(ToDesign(e));
                SetHover(c);
                var want = c != null ? Cursors.Hand : Cursors.Default;
                if (Cursor != want) Cursor = want;
            };
        }

        // ---------------- çizim önbelleği: şablon bir kez çizilir, kaydırma ve fare hareketinde hazır görüntü kopyalanır
        public Color PageBack { get; set; } = Color.FromArgb(245, 246, 248);
        private BufferedGraphics? _cache;
        private Size _cacheSize;
        private static readonly BufferedGraphicsContext Buffers = new() { MaximumBuffer = new Size(1, 1) };
        private ClickMeta? _hover;
        private readonly Dictionary<string, ClickMeta> _marks = new();
        private static readonly System.Text.RegularExpressions.Regex HoverRules = new(@"#c\d+:hover\{[^}]*\}", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>Giriş kutularını tasarımdaki yerine koyar (Windows ölçeği veya HTML motoru kaydırmış olabilir).</summary>
        private void PlaceInputs()
        {
            if (Current == null) return;
            foreach (var im in Current.Meta.inputs)
                if (Inputs.TryGetValue(im.name, out var ed))
                {
                    var r = Rectangle.Round(new RectangleF((float)(im.x - Area.X) * Zoom, (float)(im.y - Area.Y) * Zoom, (float)im.w * Zoom, (float)im.h * Zoom));
                    if (ed.Bounds != r) ed.Bounds = r;
                }
        }

        private void DropCache() { _cache?.Dispose(); _cache = null; Invalidate(); }

        protected override void OnPaintBackground(PaintEventArgs e) { if (_cache == null) base.OnPaintBackground(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 1 || Height < 1 || Current == null) { base.OnPaint(e); return; }
            if (_cache == null || _cacheSize != ClientSize)
            {
                _cache?.Dispose();
                // Ekranla aynı biçimde bir GDI tamponu: yazılar ekrana doğrudan çizilmiş gibi keskin kalır.
                using (var screen = CreateGraphics()) _cache = Buffers.Allocate(screen, ClientRectangle);
                _cacheSize = ClientSize;
                _cache.Graphics.Clear(PageBack);
                using var pe = new PaintEventArgs(_cache.Graphics, ClientRectangle);
                base.OnPaint(pe);
                PlaceInputs();
            }
            _cache.Render(e.Graphics);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            foreach (var m in _marks.Values) DrawBox(e.Graphics, m, 0, 2f * Zoom);
            if (_hover != null && !Inputs.Values.Any(i => i.Bounds.IntersectsWith(ToScreen(_hover)))) DrawBox(e.Graphics, _hover, 26, 0);
        }

        private Rectangle ToScreen(ClickMeta c) => Rectangle.Round(new RectangleF((float)(c.x - Area.X) * Zoom, (float)(c.y - Area.Y) * Zoom, (float)c.w * Zoom, (float)c.h * Zoom));

        private void DrawBox(Graphics g, ClickMeta c, int fill, float pen)
        {
            var r = ToScreen(c); if (r.Width < 4 || r.Height < 4) return;
            int d = Math.Min(Math.Min(r.Width, r.Height) - 1, (int)(12 * Zoom));
            using var p = new System.Drawing.Drawing2D.GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90); p.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90); p.CloseFigure();
            if (fill > 0) { using var b = new SolidBrush(Color.FromArgb(fill, 21, 124, 131)); g.FillPath(b, p); }
            if (pen > 0) { using var q = new Pen(Color.FromArgb(21, 124, 131), pen); g.DrawPath(q, p); }
        }

        private void SetHover(ClickMeta? c)
        {
            if (c != null && c.w * c.h > 90000) c = null;   // büyük kartlar vurgulanmaz
            if (_hover == c) return;
            if (_hover != null) Invalidate(Rectangle.Inflate(ToScreen(_hover), 3, 3));
            _hover = c;
            if (c != null) Invalidate(Rectangle.Inflate(ToScreen(c), 3, 3));
        }

        /// <summary>Çip/sekme grubunda seçileni çerçeveyle gösterir; aynı gruptaki önceki seçim kalkar.</summary>
        public void Mark(ClickMeta c, string group = "sekme")
        {
            if (_marks.TryGetValue(group, out var o)) Invalidate(Rectangle.Inflate(ToScreen(o), 5, 5));
            _marks[group] = c; Invalidate(Rectangle.Inflate(ToScreen(c), 5, 5));
        }

        protected override void Dispose(bool disposing) { if (disposing) _cache?.Dispose(); base.Dispose(disposing); }

        /// <summary>true dönen giriş kutuları oluşturulmaz (gerçek tablonun altında kalanlar).</summary>
        public Func<InputMeta, bool>? HideInput { get; set; }
        /// <summary>Açılır liste olacak kutuların seçenekleri (null: metin kutusu).</summary>
        public Func<InputMeta, IEnumerable<string>?>? ItemsFor { get; set; }
        /// <summary>Kullanıcı bir listeden veya takvimden değer seçti.</summary>
        public event Action<string, string>? InputPicked;

        /// <summary>Tasarım koordinatındaki tıklanabilir öğe (en küçük alanlı olan).</summary>
        public ClickMeta? HitTest(Point design) =>
            Current?.Meta.clicks.Where(c => c.Contains(design.X, design.Y)).OrderBy(c => c.w * c.h).FirstOrDefault();

        /// <summary>Bölgede gösterilecek ekran durumunu değiştirir; giriş kutularındaki metin korunmaz.</summary>
        public void Show(DesignState cap)
        {
            if (Current == cap) return;
            _marks.Clear(); _hover = null;
            SuspendLayout();
            foreach (var ed in Inputs.Values) { Controls.Remove(ed); ed.Dispose(); }
            Inputs.Clear();

            var keep = new HashSet<string>(cap.Meta.inputs
                .Where(i => Area.Contains((int)(i.x + i.w / 2), (int)(i.y + i.h / 2)) && HideInput?.Invoke(i) != true)
                .Select(i => i.name));
            foreach (var im in cap.Meta.inputs.Where(i => keep.Contains(i.name)))
            {
                var ed = CreateEditor(im);
                Inputs[im.name] = ed;
                Controls.Add(ed);
            }
            var body = cap.BodyWithInputs(keep);
            if (TextFilter != null) body = TextFilter(body);
            HtmlTemplate.Template = ""; // aynı şablon yeniden verildiğinde de yerleşim baştan kurulsun
            HtmlTemplate.Styles = Unscale(HoverRules.Replace(cap.Styles, ""), Zoom);
            HtmlTemplate.Template = Unscale(
                $"<div style=\"position:absolute;left:{-Area.X}px;top:{-Area.Y}px;width:{cap.Meta.W}px;height:{cap.Meta.H}px\">{body}</div>", Zoom);
            DataContext = cap.Images;
            Current = cap;
            ResumeLayout(true);
            PlaceInputs();
            DropCache();
        }

        /// <summary>Alanı ve ekranı birlikte değiştirir (şablon bir kez kurulur).</summary>
        public void Show(DesignState cap, Rectangle area) { Area = area; Current = null; Size = Scaled(area.Size); Show(cap); }

        public void SetArea(Rectangle area)
        {
            Area = area; Size = Scaled(area.Size);
            var c = Current; Current = null;
            if (c != null) Show(c);
        }

        private BaseEdit CreateEditor(InputMeta im)
        {
            var back = ParseColor(im.bg, Color.White);
            var fore = ParseColor(im.color, Color.FromArgb(27, 31, 36));
            var font = new Font("Segoe UI", (float)(im.fontSize * Zoom * 72.0 / ScreenDpi), im.weight == "bold" || im.weight == "600" ? FontStyle.Bold : FontStyle.Regular);
            BaseEdit ed;
            var items = ItemsFor?.Invoke(im)?.ToArray();
            if (items != null)
            {
                var cb = new ComboBoxEdit { Name = im.name };
                cb.Properties.Items.AddRange(items);
                cb.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
                cb.Properties.ShowDropDown = ShowDropDown.SingleClick;
                foreach (EditorButton b in cb.Properties.Buttons) b.Visible = false; // ok simgesi tasarımda var
                cb.EditValue = im.value;
                cb.SelectedIndexChanged += (_, __) => { if (!_restoring && cb.IsHandleCreated) InputPicked?.Invoke(im.name, cb.Text); };
                ed = cb;
            }
            else if (DateTime.TryParseExact(im.value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                var de = new DateEdit { Name = im.name };
                de.Properties.DisplayFormat.FormatString = de.Properties.EditFormat.FormatString = de.Properties.EditMask = "dd.MM.yyyy";
                de.Properties.ShowDropDown = ShowDropDown.SingleClick;
                foreach (EditorButton b in de.Properties.Buttons) b.Visible = false;
                de.DateTime = day;
                de.EditValueChanged += (_, __) => { if (!_restoring && de.IsHandleCreated) InputPicked?.Invoke(im.name, de.Text); };
                ed = de;
            }
            else if (im.select != null && im.select.Count > 0)
            {
                var cb = new ComboBoxEdit { Name = im.name };
                cb.Properties.Items.AddRange(im.select);
                cb.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
                cb.SelectedIndex = 0;
                ed = cb;
            }
            else if (im.type == "date")
            {
                var de = new DateEdit { Name = im.name };
                de.DateTime = new DateTime(2027, 1, 7);
                de.Properties.DisplayFormat.FormatString = "d MMMM yyyy";
                de.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                ed = de;
            }
            else if (im.type == "textarea")
            {
                ed = new MemoEdit { Name = im.name };
            }
            else
            {
                var te = new TextEdit { Name = im.name };
                te.Properties.NullValuePrompt = im.placeholder;
                te.Properties.NullValuePromptShowForEmptyValue = true;
                if (im.type == "password") te.Properties.UseSystemPasswordChar = true;
                te.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; InputEnter?.Invoke(this, im.name); } };
                ed = te;
            }
            ed.BorderStyle = BorderStyles.NoBorder;
            ed.Properties.Appearance.BackColor = back;
            ed.Properties.Appearance.ForeColor = fore;
            ed.Properties.Appearance.Font = font;
            ed.Properties.AppearanceFocused.BackColor = back;
            ed.Properties.AutoHeight = false;
            if (ed is not DateEdit and not ComboBoxEdit || items == null && ed is ComboBoxEdit) ed.Text = im.value ?? "";
            return ed;
        }

        /// <summary>
        /// DevExpress HTML motoru şablondaki px değerlerini Windows ölçeğiyle (ör. %125) büyütür.
        /// Tasarım piksel piksel çizildiği için değerler önceden bu oranda küçültülür; sonuç ekranda 1:1 olur.
        /// </summary>
        public static string Unscale(string html, float zoom = 1f)
        {
            var f = ScreenDpi / 96f / zoom;
            if (Math.Abs(f - 1f) < 0.01f) return html;
            return System.Text.RegularExpressions.Regex.Replace(html, @"(-?\d+(?:\.\d+)?)px",
                m => (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) / f).ToString("0.###", CultureInfo.InvariantCulture) + "px");
        }

        private static float? _dpi;
        public static float ScreenDpi { get { if (_dpi == null) { using var g = Graphics.FromHwnd(IntPtr.Zero); _dpi = g.DpiX; } return _dpi.Value; } }

        public static Color ParseColor(string? css, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(css)) return fallback;
            css = css.Trim();
            try
            {
                if (css.StartsWith("#")) return ColorTranslator.FromHtml(css);
                if (css.StartsWith("rgb"))
                {
                    var n = css[(css.IndexOf('(') + 1)..css.IndexOf(')')].Split(',').Select(x => x.Trim()).ToArray();
                    int r = int.Parse(n[0]), g = int.Parse(n[1]), b = int.Parse(n[2]);
                    var a = n.Length > 3 ? double.Parse(n[3], CultureInfo.InvariantCulture) : 1.0;
                    if (a < 0.5) return fallback;
                    return Color.FromArgb(r, g, b);
                }
            }
            catch { }
            return fallback;
        }

        public string? InputText(string name) => Inputs.TryGetValue(name, out var e) ? e.Text : null;
    }
}
