using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DevExpress.XtraEditors;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Ayrı pencere yerine sayfa üstünde açılan kutu görünümü: başlık çubuğu olmayan, köşeleri yuvarlak form
    /// ve arkasında karartılmış sayfa. Esc veya sağ üstteki çarpı ile kapanır.
    /// </summary>
    public static class ModalBox
    {
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        /// <param name="header">true: kutuya kendi başlık şeridi eklenir. false: verilen panele kapatma düğmesi eklenir.</param>
        public static void Style(XtraForm f, string? header, Control? existingHead = null)
        {
            var cs = f.ClientSize; f.FormBorderStyle = FormBorderStyle.None; f.ShowInTaskbar = false; f.ClientSize = cs; f.StartPosition = FormStartPosition.CenterParent;
            var head = existingHead;
            if (head == null && header != null)
            {
                head = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(16, 40, 63) };
                var t = new LabelControl { Text = header, UseMnemonic = false, Location = new Point(20, 14) }; t.Appearance.Font = new Font("Segoe UI Semibold", 12.5f); t.Appearance.ForeColor = Color.White; head.Controls.Add(t);
                foreach (Control c in f.Controls) if (c.Dock == DockStyle.None) c.Top += 52; f.ClientSize = new Size(cs.Width, cs.Height + 52); f.Controls.Add(head); head.SendToBack();
            }
            if (head != null)
            {
                var x = new LabelControl { Text = "✕", Cursor = Cursors.Hand, AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(34, 34) };
                x.Appearance.Font = new Font("Segoe UI", 12f); x.Appearance.ForeColor = Color.FromArgb(200, 215, 226); x.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center; x.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                x.Click += (_, __) => { if (f.Modal) f.DialogResult = DialogResult.Cancel; f.Close(); };
                void Place() => x.Location = new Point(head.ClientSize.Width - 44, 9); head.Resize += (_, __) => Place(); head.Controls.Add(x); x.BringToFront(); Place();
            }
            f.KeyPreview = true; f.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { if (f.Modal) f.DialogResult = DialogResult.Cancel; f.Close(); } };
            Attach(f);
        }

        /// <summary>Açılırken arkadaki sayfayı karartır, köşeleri yuvarlar.</summary>
        public static void Attach(Form f)
        {
            Form? dim = null;
            f.Load += (_, __) =>
            {
                int round = 2; try { DwmSetWindowAttribute(f.Handle, 33, ref round, 4); } catch { }
                var o = f.Owner ?? Application.OpenForms.Cast<Form>().LastOrDefault(w => w != f && w.Visible && w is DesignWindow);
                if (Dlg.Test || o is not DesignWindow || !o.Visible) return;
                dim = new DimForm { Bounds = o.Bounds }; dim.Show(o); var wa = Screen.FromControl(o).WorkingArea; f.Location = new Point(o.Left + (o.Width - f.Width) / 2, Math.Max(wa.Top + 8, o.Top + (o.Height - f.Height) / 2)); f.BringToFront();
            };
            f.FormClosed += (_, __) => { dim?.Close(); dim = null; };
        }

        private sealed class DimForm : Form
        {
            public DimForm() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(8, 20, 32); Opacity = .5; }
            protected override bool ShowWithoutActivation => true;
        }
    }

    /// <summary>Bilgi, onay ve tek alanlı giriş kutusu.</summary>
    public sealed class BoxForm : XtraForm
    {
        public TextEdit? Edit { get; }
        public BoxForm(string title, string text, string? def, params (string Text, DialogResult R)[] buttons)
        {
            AutoScaleMode = AutoScaleMode.None; float s = DeviceDpi / 96f; int S(float v) => (int)(v * s); Text = title; BackColor = Color.White; Appearance.BackColor = Color.White; Appearance.Options.UseBackColor = true;
            var tf = new Font("Segoe UI Semibold", 13.5f); var bf = new Font("Segoe UI", 10.5f); int w = S(480), y = S(26);
            var t = Lbl(title, tf, Color.FromArgb(16, 40, 63), S(28), y, w - S(90)); y = t.Bottom + S(10);
            var x = new LabelControl { Text = "✕", Cursor = Cursors.Hand, Location = new Point(w - S(40), S(20)) }; x.Appearance.Font = new Font("Segoe UI", 12f); x.Appearance.ForeColor = Color.FromArgb(110, 119, 129); x.Click += (_, __) => { DialogResult = DialogResult.Cancel; Close(); }; Controls.Add(x);
            var b = Lbl(text, bf, Color.FromArgb(87, 96, 106), S(28), y, w - S(56)); y = b.Bottom + S(18);
            if (def != null)
            {
                Edit = new TextEdit { Text = def, Location = new Point(S(28), y) }; Edit.Properties.AutoHeight = false; Edit.Properties.Appearance.Font = new Font("Segoe UI", 11f); Edit.Size = new Size(w - S(56), S(40)); Edit.Properties.Padding = new Padding(6, 0, 6, 0); Controls.Add(Edit); y += S(58);
                Shown += (_, __) => { Edit.Focus(); Edit.SelectAll(); };
            }
            int bx = w - S(28);
            foreach (var (bt, r) in buttons.Reverse())
            {
                bool primary = r is DialogResult.OK or DialogResult.Yes; var btn = new SimpleButton { Text = bt, DialogResult = r }; btn.Appearance.Font = new Font("Segoe UI Semibold", 10f); btn.Size = new Size(Math.Max(S(96), TextRenderer.MeasureText(bt, btn.Appearance.Font).Width + S(32)), S(38));
                if (primary) { btn.Appearance.BackColor = Color.FromArgb(21, 124, 131); btn.Appearance.ForeColor = Color.White; btn.Appearance.Options.UseBackColor = btn.Appearance.Options.UseForeColor = true; AcceptButton = btn; }
                bx -= btn.Width; btn.Location = new Point(bx, y); bx -= S(10); Controls.Add(btn);
            }
            ClientSize = new Size(w, y + S(62)); FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true; ClientSize = new Size(w, y + S(62));
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
            Paint += (_, e) => { using var p = new Pen(Color.FromArgb(214, 220, 226)); e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1); };
            ModalBox.Attach(this);
        }
        private Label Lbl(string text, Font f, Color c, int x, int y, int w)
        {
            var sz = TextRenderer.MeasureText(text, f, new Size(w, 9999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix); var l = new Label { Text = text, Font = f, ForeColor = c, BackColor = Color.White, UseMnemonic = false, Location = new Point(x, y), Size = new Size(w, sz.Height + 2) }; Controls.Add(l); return l;
        }
        public static DialogResult Show(IWin32Window? owner, string title, string text, string? def, out string value, params (string, DialogResult)[] buttons)
        {
            using var f = new BoxForm(title, text, def, buttons); var o = owner as Form ?? (owner as Control)?.FindForm() ?? Form.ActiveForm; if (o is { IsDisposed: true } or { Visible: false }) o = null; var r = f.ShowDialog(o); value = f.Edit?.Text ?? ""; return r;
        }
    }

    /// <summary>DevExpress ileti kutusu çağrılarını uygulamanın kutu görünümüne yönlendirir.</summary>
    public static class XtraMessageBox
    {
        public static DialogResult Show(string text, string title) => Show(null, text, title);
        public static DialogResult Show(string text, string title, MessageBoxButtons b, MessageBoxIcon i) => Show(null, text, title, b, i);
        public static DialogResult Show(IWin32Window? o, string text, string title, MessageBoxButtons b = MessageBoxButtons.OK, MessageBoxIcon i = MessageBoxIcon.None) =>
            BoxForm.Show(o, title, text, null, out _, b == MessageBoxButtons.YesNo ? new[] { ("Hayır", DialogResult.No), ("Evet", DialogResult.Yes) } : b == MessageBoxButtons.OKCancel ? new[] { ("Vazgeç", DialogResult.Cancel), ("Tamam", DialogResult.OK) } : new[] { ("Tamam", DialogResult.OK) });
    }
    public static class XtraInputBox
    {
        public static string? Show(string prompt, string title, string def) => BoxForm.Show(null, title, prompt, def ?? "", out var v, ("Vazgeç", DialogResult.Cancel), ("Devam", DialogResult.OK)) == DialogResult.OK ? v : null;
    }
}
