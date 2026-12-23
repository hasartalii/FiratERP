using System;

namespace FiratERP.Desktop.Data
{
    /// <summary>
    /// Kendi tablosu olmayan operasyon kayıtları (talep, mesaj, abonelik, zamanlama, taslak...). Kind alanı türü belirler;
    /// her tür kendi penceresinde listelenir, atanır ve tamamlanır.
    /// </summary>
    public sealed class ActionItem
    {
        public string Kind { get; set; } = "";
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Assignee { get; set; } = "";
        public DateTime Due { get; set; } = DateTime.Today.AddDays(1);
        public string Status { get; set; } = "Açık";
        public string CreatedBy { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
