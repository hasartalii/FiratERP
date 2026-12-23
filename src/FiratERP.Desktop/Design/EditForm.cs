using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using DevExpress.XtraDataLayout;
using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Her varlık için otomatik oluşturulan DevExpress düzenleme formu (DataLayoutControl).
    /// Kaydın bir kopyası üzerinde çalışır; "Kaydet" denince değişiklikler kayda ve veritabanına yazılır.
    /// </summary>
    public sealed class EditForm : XtraForm
    {
        private readonly object _target;
        private readonly object _copy;
        private readonly ScreenSpec _spec;

        public EditForm(ScreenSpec spec, object target, bool isNew)
        {
            _spec = spec; _target = target;
            _copy = Activator.CreateInstance(target.GetType())!;
            Copy(target, _copy);

            Text = (isNew ? spec.NewLabel : DbErpDataService.Label(spec.Entity) + " · " + DbErpDataService.Describe(target)) + " — Fırat ERP";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);

            var header = new PanelControl { Dock = DockStyle.Top, Height = 64, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
            header.Appearance.BackColor = Color.FromArgb(16, 40, 63); header.Appearance.Options.UseBackColor = true;
            var title = new LabelControl { Text = isNew ? spec.NewLabel : "Kaydı düzenle", Location = new Point(20, 12), AutoSizeMode = LabelAutoSizeMode.Default };
            title.Appearance.Font = new Font("Segoe UI Semibold", 13f); title.Appearance.ForeColor = Color.White;
            var sub = new LabelControl { Text = DbErpDataService.Label(spec.Entity) + (isNew ? " · yeni kayıt" : " · " + DbErpDataService.Describe(target)), Location = new Point(21, 38) };
            sub.Appearance.Font = new Font("Segoe UI", 9f); sub.Appearance.ForeColor = Color.FromArgb(180, 200, 215);
            header.Controls.Add(title); header.Controls.Add(sub);

            var layout = new DataLayoutControl { Dock = DockStyle.Fill, AllowCustomization = false };
            var bs = new BindingSource { DataSource = _copy };
            layout.DataSource = bs;
            layout.RetrieveFields();
            foreach (var item in layout.Root.Items.OfType<LayoutControlItem>().ToList())
            {
                var field = (item.Control as BaseEdit)?.DataBindings.Count > 0 ? item.Control.DataBindings[0].BindingMemberInfo.BindingField : item.Text;
                if (spec.Fields.Count > 0 && !spec.Fields.ContainsKey(field)) { layout.Root.Remove(item); item.Control?.Dispose(); continue; }
                if (spec.Fields.TryGetValue(field, out var cap)) item.Text = cap;
                item.TextLocation = DevExpress.Utils.Locations.Top;
                if (item.Control is BaseEdit be) be.Properties.Appearance.Font = new Font("Segoe UI", 10f);
                if (item.Control is DateEdit de)
                {
                    de.Properties.CalendarTimeEditing = DevExpress.Utils.DefaultBoolean.True;
                    de.Properties.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
                    de.Properties.EditFormat.FormatString = "dd.MM.yyyy HH:mm";
                    de.Properties.EditMask = "dd.MM.yyyy HH:mm";
                }
            }
            layout.BestFit();

            var foot = new PanelControl { Dock = DockStyle.Bottom, Height = 60, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
            var save = new SimpleButton { Text = isNew ? "Oluştur" : "Kaydet", Size = new Size(120, 36), Anchor = AnchorStyles.Right | AnchorStyles.Top };
            save.Appearance.BackColor = Color.FromArgb(21, 124, 131); save.Appearance.ForeColor = Color.White; save.Appearance.Font = new Font("Segoe UI Semibold", 10f);
            save.Appearance.Options.UseBackColor = true;
            var cancel = new SimpleButton { Text = "Vazgeç", Size = new Size(100, 36), Anchor = AnchorStyles.Right | AnchorStyles.Top, DialogResult = DialogResult.Cancel };
            foot.Controls.Add(save); foot.Controls.Add(cancel);
            foot.Resize += (_, __) => { save.Location = new Point(foot.Width - 140, 12); cancel.Location = new Point(foot.Width - 250, 12); };
            save.Click += (_, __) => Save(bs);
            AcceptButton = save; CancelButton = cancel;

            int fields = spec.Fields.Count > 0 ? spec.Fields.Count : 8;
            ClientSize = new Size(fields > 9 ? 760 : 520, Math.Min(760, 64 + 60 + 40 + (fields > 9 ? (fields + 1) / 2 : fields) * 62));
            if (fields > 9)
            {
                // iki sütunlu düzen
                var items = layout.Root.Items.OfType<LayoutControlItem>().ToList();
                for (int i = 1; i < items.Count; i += 2) items[i].Move(items[i - 1], DevExpress.XtraLayout.Utils.InsertType.Right);
            }
            Controls.Add(layout); Controls.Add(foot); Controls.Add(header);
            ModalBox.Style(this, null, header);
        }

        private void Save(BindingSource bs)
        {
            bs.EndEdit();
            var first = _spec.Fields.Keys.FirstOrDefault();
            if (first != null && _copy.GetType().GetProperty(first)?.GetValue(_copy) is string s && string.IsNullOrWhiteSpace(s.Trim().TrimEnd('-')))
            {
                XtraMessageBox.Show(this, $"\"{_spec.Fields[first]}\" alanı boş bırakılamaz.", "Eksik bilgi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Copy(_copy, _target);
            DialogResult = DialogResult.OK;
            Close();
        }

        public static void Copy(object from, object to)
        {
            foreach (var p in Db.Columns(from.GetType()))
                p.SetValue(to, p.GetValue(from));
        }
    }
}
