using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Utils;
using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Pencere düğmesi: seçili satırla çalışır; true dönerse liste yenilenir.</summary>
    public sealed record WorkAction(string Text, Func<object?, bool> Run, bool Primary = false, bool NeedsRow = true);

    /// <summary>Ortak iletişim kutuları. Test modunda dosya/program açmaz.</summary>
    public static class Dlg
    {
        public static bool Test;
        public static int MenusShown;
        public static void Info(IWin32Window o, string title, string text) => XtraMessageBox.Show(o, text, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        public static bool Ask(IWin32Window o, string title, string text) => XtraMessageBox.Show(o, text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        public static string? Text(string title, string prompt, string def = "")
        {
            var r = XtraInputBox.Show(prompt, title, def);
            return string.IsNullOrWhiteSpace(r) ? null : r.Trim();
        }
        public static string? SaveAs(IWin32Window o, string filter, string name)
        {
            if (Test) return null;
            using var d = new SaveFileDialog { Filter = filter, FileName = name };
            return d.ShowDialog(o) == DialogResult.OK ? d.FileName : null;
        }
        public static string? OpenFile(IWin32Window o, string filter)
        {
            if (Test) return null;
            using var d = new OpenFileDialog { Filter = filter };
            return d.ShowDialog(o) == DialogResult.OK ? d.FileName : null;
        }
        public static void Launch(string path)
        {
            if (Test) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
        }
        /// <summary>İmlecin yanında DevExpress açılır menüsü.</summary>
        public static void Menu(Control owner, IEnumerable<(string Text, Action Run)> items)
        {
            var menu = new DXPopupMenu();
            bool sep = false;
            foreach (var (text, run) in items)
            {
                if (text == "-") { sep = true; continue; }
                var r = run;
                menu.Items.Add(new DXMenuItem(text, (_, __) => owner.BeginInvoke(new Action(() => r()))) { BeginGroup = sep });
                sep = false;
            }
            MenusShown++;
            if (Test) return;
            MenuManagerHelper.ShowMenu(menu, DevExpress.LookAndFeel.UserLookAndFeel.Default, null, owner, owner.PointToClient(Control.MousePosition));
        }
    }

    /// <summary>Başlık, DevExpress tablo ve eylem düğmelerinden oluşan genel iş penceresi.</summary>
    public class WorkWindow : XtraForm
    {
        private readonly Func<IList> _rows;
        private readonly GridControl _grid = new() { Dock = DockStyle.Fill };
        public GridView View { get; }

        public WorkWindow(string title, string subtitle, Func<IList> rows, GridCol[] cols, params WorkAction[] actions)
        {
            _rows = rows;
            Text = title + " — Fırat ERP";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1120, 640);
            MinimumSize = new Size(760, 420);
            ShowInTaskbar = false; MinimizeBox = false; KeyPreview = true;

            var head = new PanelControl { Dock = DockStyle.Top, Height = 74, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
            head.Appearance.BackColor = Color.FromArgb(16, 40, 63); head.Appearance.Options.UseBackColor = true;
            var t = new LabelControl { UseMnemonic = false, Text = title, Location = new Point(22, 13) };
            t.Appearance.Font = new Font("Segoe UI Semibold", 14f); t.Appearance.ForeColor = Color.White;
            var s = new LabelControl { UseMnemonic = false, Text = subtitle, Location = new Point(23, 44) };
            s.Appearance.Font = new Font("Segoe UI", 9.5f); s.Appearance.ForeColor = Color.FromArgb(180, 200, 215);
            head.Controls.Add(t); head.Controls.Add(s);

            View = new GridView(_grid);
            _grid.MainView = View;
            View.OptionsBehavior.Editable = false; View.OptionsView.ShowGroupPanel = false; View.OptionsView.ShowIndicator = false;
            View.OptionsView.ShowAutoFilterRow = true; View.OptionsView.ShowVerticalLines = DefaultBoolean.False;
            View.RowHeight = 38; View.ColumnPanelRowHeight = 36;
            View.Appearance.Row.Font = new Font("Segoe UI", 10f); View.Appearance.HeaderPanel.Font = new Font("Segoe UI Semibold", 9.75f);
            foreach (var c in cols)
            {
                var col = View.Columns.AddVisible(c.Field, c.Caption);
                if (c.Width > 0) col.Width = c.Width;
                if (c.Format != null)
                {
                    col.DisplayFormat.FormatType = c.Format.Contains("HH") || c.Format.Contains("dd") ? FormatType.DateTime : FormatType.Numeric;
                    col.DisplayFormat.FormatString = c.Format;
                }
                if (c.Right) col.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
            }
            View.RowCellStyle += (_, e) =>
            {
                var c = cols.FirstOrDefault(x => x.Field == e.Column.FieldName);
                if (c == null || !c.Status || e.RowHandle < 0) return;
                var k = ScreenData.StatusColor(View.GetRowCellDisplayText(e.RowHandle, e.Column));
                if (k != null) { e.Appearance.ForeColor = k.Value.Fg; e.Appearance.FontStyleDelta = FontStyle.Bold; }
            };

            var foot = new PanelControl { Dock = DockStyle.Bottom, Height = 62, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
            var btns = new List<SimpleButton>();
            foreach (var a in actions)
            {
                var act = a;
                var b = Button(a.Text, a.Primary);
                b.Click += (_, __) => Do(act);
                btns.Add(b); foot.Controls.Add(b);
            }
            var xls = Button("Excel'e aktar", false);
            xls.Click += (_, __) =>
            {
                var f = Dlg.SaveAs(this, "Excel çalışma kitabı (*.xlsx)|*.xlsx", title.Replace('/', '-').Replace(':', '-') + ".xlsx");
                if (f != null) { _grid.ExportToXlsx(f); Dlg.Launch(f); }
            };
            btns.Add(xls); foot.Controls.Add(xls);
            var close = Button("Kapat", false); close.Click += (_, __) => Close(); foot.Controls.Add(close);
            foot.Resize += (_, __) =>
            {
                int x = 18; foreach (var b in btns) { b.Location = new Point(x, 13); x += b.Width + 8; }
                close.Location = new Point(foot.Width - close.Width - 18, 13);
            };
            View.DoubleClick += (_, __) => { var a = actions.FirstOrDefault(x => x.NeedsRow); if (a != null && View.GetFocusedRow() != null) Do(a); };
            Controls.Add(_grid); Controls.Add(foot); Controls.Add(head);
            ModalBox.Style(this, null, head);
            ReloadRows();
        }

        private void Do(WorkAction a)
        {
            var row = View.GetFocusedRow();
            if (a.NeedsRow && row == null) { Dlg.Info(this, a.Text, "Önce listeden bir kayıt seçin."); return; }
            if (a.Run(row) && !IsDisposed) ReloadRows();
        }

        public void Preview() { if (!Dlg.Test) _grid.ShowRibbonPrintPreview(); }

        public void ReloadRows()
        {
            var h = View.FocusedRowHandle;
            _grid.DataSource = _rows();
            View.RefreshData();
            if (h >= 0 && h < View.RowCount) View.FocusedRowHandle = h;
        }

        private static SimpleButton Button(string text, bool primary)
        {
            var b = new SimpleButton { Text = text, Height = 36 };
            b.Appearance.Font = new Font("Segoe UI", 9.75f, primary ? FontStyle.Bold : FontStyle.Regular); b.Appearance.Options.UseFont = true;
            if (primary) { b.Appearance.BackColor = Color.FromArgb(21, 124, 131); b.Appearance.ForeColor = Color.White; b.Appearance.Options.UseBackColor = b.Appearance.Options.UseForeColor = true; }
            b.Width = TextRenderer.MeasureText(text, b.Appearance.Font).Width + 34;
            return b;
        }

        /// <summary>Bir veritabanı tablosu için ekle / düzenle / sil penceresi.</summary>
        public static WorkWindow Entity(string title, string subtitle, DbErpDataService db, ScreenSpec spec, params WorkAction[] extra)
        {
            WorkWindow w = null!;
            var acts = new List<WorkAction>
            {
                new("Düzenle", r => { using var f = new EditForm(spec, r!, false); if (f.ShowDialog(w) != DialogResult.OK) return false; db.Update(r!); return true; }),
                new(spec.NewLabel, _ =>
                {
                    var o = spec.Create?.Invoke() ?? Activator.CreateInstance(spec.Entity)!;
                    using var f = new EditForm(spec, o, true);
                    if (f.ShowDialog(w) != DialogResult.OK) return false;
                    db.Insert(o); return true;
                }, true, false),
            };
            acts.AddRange(extra);
            acts.Add(new("Sil", r => { if (!Dlg.Ask(w, "Kaydı sil", $"\"{DbErpDataService.Describe(r!)}\" kalıcı olarak silinsin mi?")) return false; db.Delete(r!); return true; }));
            w = new WorkWindow(title, subtitle, () =>
            {
                var typed = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(spec.Entity))!;
                foreach (var o in db.Set(spec.Entity)) if (spec.Filter == null || spec.Filter(o)) typed.Add(o);
                return typed;
            }, spec.Cols, acts.ToArray());
            return w;
        }
    }

    /// <summary>Tek bir DevExpress denetimini (harita, Gantt, takvim, grafik, sohbet...) tam boy gösteren pencere.</summary>
    public sealed class HostWindow : XtraForm
    {
        public HostWindow(string title, Control content, bool big = true)
        {
            Text = title + " — Fırat ERP";
            StartPosition = FormStartPosition.CenterParent;
            var wa = Screen.PrimaryScreen!.WorkingArea;
            Size = big ? new Size((int)(wa.Width * .92), (int)(wa.Height * .92)) : new Size(900, 600);
            ShowInTaskbar = false; KeyPreview = true;
            content.Dock = DockStyle.Fill;
            Controls.Add(content);
            ModalBox.Style(this, title);
        }
    }
}
