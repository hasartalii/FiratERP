using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Tasarımdaki tablo kartının üstüne yerleşen gerçek DevExpress GridControl.
    /// Görünüm tasarıma uyarlanmıştır (Segoe UI, 36 px satır, açık başlık, durum rozetleri);
    /// gruplama, filtre satırı, sıralama, arama, Excel/PDF dışa aktarma ve çift tıklayarak düzenleme çalışır.
    /// </summary>
    public sealed class DataGridOverlay : GridControl
    {
        public ScreenSpec Spec { get; }
        public GridView View { get; }
        private readonly DbErpDataService? _db;
        public event Action<object>? RowDoubleClick;

        private readonly float _z;
        private float Pt(float px) => (float)(px * _z * 72.0 / DesignRegion.ScreenDpi);
        /// <summary>DevExpress satır yüksekliğini Windows ölçeğiyle ayrıca çarptığı için önceden bölünür.</summary>
        private int Row(float px) => (int)Math.Round(px * _z * 96f / DesignRegion.ScreenDpi);
        private int Z(float px) => (int)Math.Round(px * _z);

        public DataGridOverlay(ScreenSpec spec, DbErpDataService? db, float zoom = 1f)
        {
            Spec = spec; _db = db; _z = zoom;
            View = new GridView(this);
            MainView = View;
            ViewCollection.Add(View);
            LookAndFeel.UseDefaultLookAndFeel = true;

            var font = new Font("Segoe UI", Pt(12.5f));
            View.Appearance.Row.Font = font;
            View.Appearance.Row.ForeColor = Color.FromArgb(27, 31, 36);
            View.Appearance.HeaderPanel.Font = new Font("Segoe UI Semibold", Pt(12f));
            View.Appearance.HeaderPanel.ForeColor = Color.FromArgb(87, 96, 106);
            View.Appearance.GroupPanel.Font = new Font("Segoe UI", Pt(12f));
            View.Appearance.GroupPanel.ForeColor = Color.FromArgb(120, 128, 138);
            View.Appearance.FooterPanel.Font = new Font("Segoe UI", Pt(12f));
            View.Appearance.FocusedRow.BackColor = Color.FromArgb(232, 244, 244);
            View.Appearance.FocusedRow.ForeColor = Color.FromArgb(27, 31, 36);
            View.Appearance.HideSelectionRow.BackColor = Color.FromArgb(240, 247, 247);
            View.Appearance.FocusedRow.Options.UseBackColor = true;
            View.RowHeight = Row(36);
            View.ColumnPanelRowHeight = Row(34);
            View.Appearance.HeaderPanel.BackColor = Color.FromArgb(248, 249, 250); View.Appearance.HeaderPanel.Options.UseBackColor = true;
            View.Appearance.HorzLine.BackColor = Color.FromArgb(234, 236, 239);
            View.GroupPanelText = "Gruplamak için bir sütun başlığını buraya sürükleyin";
            View.OptionsView.ShowGroupPanel = spec.ShowGroupPanel;
            View.OptionsView.ShowAutoFilterRow = true;
            View.OptionsView.ShowIndicator = false;
            View.OptionsView.ShowVerticalLines = DefaultBoolean.False;
            View.OptionsView.ShowFooter = true;
            View.OptionsView.EnableAppearanceEvenRow = false;
            View.OptionsBehavior.Editable = false;
            View.OptionsBehavior.ReadOnly = true;
            View.OptionsFind.AlwaysVisible = false;
            View.OptionsSelection.EnableAppearanceFocusedCell = false;
            View.OptionsMenu.EnableColumnMenu = true;
            View.FocusRectStyle = DrawFocusRectStyle.RowFocus;
            View.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

            int vi = 0;
            foreach (var c in spec.Cols)
            {
                var col = View.Columns.AddVisible(c.Field, c.Caption);
                col.VisibleIndex = vi++;
                if (c.Width > 0) col.Width = Z(c.Width);
                if (c.Format != null)
                {
                    col.DisplayFormat.FormatType = c.Format.Contains("HH") || c.Format.Contains("dd") ? FormatType.DateTime : FormatType.Numeric;
                    col.DisplayFormat.FormatString = c.Format;
                }
                if (c.Right) col.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
                col.OptionsFilter.AutoFilterCondition = DevExpress.XtraGrid.Columns.AutoFilterCondition.Contains;
            }
            if (spec.Cols.Length > 0)
            {
                var first = View.Columns[0];
                first.Summary.Add(SummaryItemType.Count, first.FieldName, "{0} kayıt");
                first.AppearanceCell.Font = new Font("Segoe UI Semibold", Pt(12.5f));
            }
            View.CustomDrawCell += DrawStatus;
            View.DoubleClick += (s, e) =>
            {
                var hit = View.CalcHitInfo(PointToClient(MousePosition));
                if (hit.InRow && View.GetRow(hit.RowHandle) is object row) RowDoubleClick?.Invoke(row);
            };
            Reload();
        }

        /// <summary>Durum sütunlarında tasarımdaki gibi renkli rozet çizer.</summary>
        private void DrawStatus(object sender, DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
        {
            var spec = Spec.Cols.FirstOrDefault(c => c.Field == e.Column.FieldName);
            if (spec == null || !spec.Status) return;
            var text = e.DisplayText;
            var colors = ScreenData.StatusColor(text);
            if (colors == null) return;
            e.DefaultDraw();
            var g = e.Cache;
            var font = new Font("Segoe UI Semibold", Pt(11.5f));
            var size = g.CalcTextSize(text, font);
            int h = Z(22);
            var r = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + (e.Bounds.Height - h) / 2, (int)size.Width + Z(24), h);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.FillRectangle(View.Appearance.Row.BackColor.IsEmpty ? Color.White : View.Appearance.Row.BackColor, e.Bounds);
            if (View.FocusedRowHandle == e.RowHandle) g.FillRectangle(View.Appearance.FocusedRow.BackColor, e.Bounds);
            using (var path = Rounded(r, h / 2)) using (var b = new SolidBrush(colors.Value.Bg)) g.Graphics.FillPath(b, path);
            using (var dot = new SolidBrush(colors.Value.Fg)) g.Graphics.FillEllipse(dot, r.X + Z(8), r.Y + (h - Z(6)) / 2, Z(6), Z(6));
            g.DrawString(text, font, new SolidBrush(colors.Value.Fg), new Rectangle(r.X + Z(18), r.Y, r.Width - Z(18), r.Height),
                new StringFormat { LineAlignment = StringAlignment.Center });
            e.Handled = true;
        }

        private static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle r, int rad)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            p.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            p.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            p.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
            p.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        public void Reload()
        {
            var handle = View.FocusedRowHandle;
            IList source = _db != null ? _db.Set(Spec.Entity) : Array.Empty<object>();
            if (Spec.Entity == typeof(Core.Models.AuditEntry))
                source = source.Cast<Core.Models.AuditEntry>().OrderByDescending(a => a.Time).ToList();
            var typed = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Spec.Entity))!;
            foreach (var o in source) if (Spec.Filter == null || Spec.Filter(o)) typed.Add(o);
            DataSource = typed;
            View.RefreshData();
            if (handle >= 0 && handle < View.RowCount) View.FocusedRowHandle = handle;
        }

        /// <summary>Tablo, verilen teker yönünde kendi içinde daha kaydırılabilir mi?</summary>
        public bool CanScroll(int delta)
        {
            if (delta > 0) return View.TopRowIndex > 0;
            return View.RowCount > 0 && View.IsRowVisible(View.GetVisibleRowHandle(View.RowCount - 1)) != RowVisibleState.Visible;
        }

        public object? Selected => View.GetFocusedRow();

    }
}
