using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using FiratERP.Core.Services;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Admin.Modules
{
    /// <summary>
    /// Tüm yönetim modüllerinin tabanı: üstte sayfa başlığı, altında dikey yerleşim (VStack).
    /// Alt sınıflar <see cref="Build"/> içinde içeriği oluşturur.
    /// </summary>
    public abstract class ModuleBase : XtraUserControl
    {
        protected readonly IErpDataService Data;
        protected readonly VStack Body = new() { Dock = DockStyle.Fill, Padding = new Padding(22, 8, 22, 22), AutoScroll = true };
        public Action<string>? Navigate { get; set; }

        protected ModuleBase(IErpDataService data, string crumb, string title, string subtitle, params Control[] actions)
        {
            Data = data;
            BackColor = Theme.Canvas;
            Padding = new Padding(0);
            var header = new PageHeader(crumb, title, subtitle, actions) { Padding = new Padding(22, 14, 22, 0), Height = 92 };
            Controls.Add(Body);
            Controls.Add(header);
            Body.BringToFront();
            Build();
        }

        protected abstract void Build();

        public virtual void RefreshData()
        {
            SuspendLayout();
            Body.Controls.Clear();
            Build();
            ResumeLayout(true);
        }

        protected GridControl? FirstGrid() => FindGrid(this);
        private static GridControl? FindGrid(Control c)
        {
            if (c is GridControl g) return g;
            foreach (Control ch in c.Controls) { var r = FindGrid(ch); if (r != null) return r; }
            return null;
        }

        public virtual void ExportToExcel()
        {
            var grid = FirstGrid();
            if (grid == null) { XtraMessageBox.Show("Bu ekranda dışa aktarılacak tablo yok."); return; }
            using var dlg = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = Name + ".xlsx" };
            if (dlg.ShowDialog(this) == DialogResult.OK) grid.ExportToXlsx(dlg.FileName);
        }

        public virtual void PrintPreview()
        {
            var grid = FirstGrid();
            if (grid == null) { XtraMessageBox.Show("Bu ekranda yazdırılacak tablo yok."); return; }
            grid.ShowRibbonPrintPreview();
        }

        protected SimpleButton Btn(string text, bool primary = false, Action? click = null) => Ui.Button(text, primary, click == null ? null : (_, __) => click());

        protected void Toast(string text) => XtraMessageBox.Show(this, text, "Fırat ERP", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
