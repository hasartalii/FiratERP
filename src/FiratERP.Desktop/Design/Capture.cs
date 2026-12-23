using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FiratERP.Desktop.Design
{
    /// <summary>Bir ekran durumunun meta verisi (dönüştürücünün ürettiği meta.json).</summary>
    public sealed class CaptureMeta
    {
        public string screen { get; set; } = "";
        public string state { get; set; } = "";
        public int W { get; set; }
        public int H { get; set; }
        public List<ClickMeta> clicks { get; set; } = new();
        public List<InputMeta> inputs { get; set; } = new();
        public List<string> images { get; set; } = new();
        public List<TableMeta> tables { get; set; } = new();
        /// <summary>Canlı kartların yerleri (içeriği şablondan çıkarılmıştır, <see cref="LiveCard"/> çizer).</summary>
        public List<RectMeta> cards { get; set; } = new();
        /// <summary>Gösterge kartlarının değişen metinleri (öğe z sırası).</summary>
        public List<KpiMeta> kpis { get; set; } = new();
        public string headSub { get; set; } = "";
    }

    public sealed class KpiMeta { public string label { get; set; } = ""; public string value { get; set; } = ""; public string sub { get; set; } = ""; }

    public sealed class RectMeta { public double x { get; set; } public double y { get; set; } public double w { get; set; } public double h { get; set; } }

    /// <summary>Tasarımdaki veri tablosu: kartın ve tablonun konumu, sütun başlıkları.</summary>
    public sealed class TableMeta
    {
        public RectMeta card { get; set; } = new();
        public RectMeta table { get; set; } = new();
        public List<string> headers { get; set; } = new();
        public double radius { get; set; }
    }

    public sealed class ClickMeta
    {
        public string id { get; set; } = "";
        public string tag { get; set; } = "";
        public string label { get; set; } = "";
        public double x { get; set; }
        public double y { get; set; }
        public double w { get; set; }
        public double h { get; set; }
        public string href { get; set; } = "";
        public bool Contains(double px, double py) => px >= x && px <= x + w && py >= y && py <= y + h;
    }

    public sealed class InputMeta
    {
        public string name { get; set; } = "";
        public string type { get; set; } = "text";
        public string placeholder { get; set; } = "";
        public string value { get; set; } = "";
        public double fontSize { get; set; } = 13;
        public string color { get; set; } = "";
        public string bg { get; set; } = "";
        public string weight { get; set; } = "normal";
        public double x { get; set; }
        public double y { get; set; }
        public double w { get; set; }
        public double h { get; set; }
        public List<string>? select { get; set; }
    }

    /// <summary>
    /// Tasarımdan dönüştürülmüş bir ekran durumu: HTML şablonu, CSS, görseller ve meta.
    /// Görseller DevExpress HTML şablonuna ${rN} bağlamasıyla, <see cref="ImageContext"/> üzerinden verilir.
    /// </summary>
    public sealed class DesignState : IDisposable
    {
        public string Folder { get; }
        public CaptureMeta Meta { get; }
        public string Body { get; }
        public string Styles { get; }
        public ImageContext Images { get; }

        private static readonly Dictionary<string, DesignState> Cache = new();
        private static readonly LinkedList<string> Lru = new();
        private const int CacheSize = 8;

        private DesignState(string key)
        {
            Folder = key; var today = DateTime.Today.ToString("dd.MM.yyyy");
            Meta = JsonSerializer.Deserialize<CaptureMeta>(Pack.Text(key + "/meta.json").Replace("19.12.2026", today)) ?? new CaptureMeta();
            Body = Pack.Text(key + "/body"); Styles = Pack.Text(key + "/styles"); Images = new ImageContext(key + "/img/", Meta.images);
        }

        /// <summary>Ekran tasarımları tek pakette durur: Assets/ekranlar.pak (tools/paketle.py üretir).</summary>
        private static class Pack
        {
            private static readonly System.IO.Compression.ZipArchive? Zip = Open();
            private static System.IO.Compression.ZipArchive? Open() { var f = Path.Combine(AppContext.BaseDirectory, "Assets", "ekranlar.pak"); return File.Exists(f) ? new System.IO.Compression.ZipArchive(new MemoryStream(File.ReadAllBytes(f)), System.IO.Compression.ZipArchiveMode.Read) : null; }
            public static bool Has(string name) => Zip?.GetEntry(name) != null;
            public static byte[]? Bytes(string name) { var e = Zip?.GetEntry(name); if (e == null) return null; lock (Zip!) { using var s = e.Open(); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); } }
            public static string Text(string name) => System.Text.Encoding.UTF8.GetString(Bytes(name) ?? throw new FileNotFoundException("Ekran paketinde yok: " + name)).TrimStart('\uFEFF');
        }
        internal static byte[]? ReadPacked(string name) => Pack.Bytes(name);

        /// <summary>Çalışma anında kurulan sayfa (<see cref="Pg"/>).</summary>
        public DesignState(CaptureMeta meta, string body, string styles, Dictionary<string, Image?> images)
        {
            Folder = ""; Meta = meta; Body = body; Styles = styles; Images = new ImageContext(images);
        }

        public static bool Exists(string screen, string state = "main") => Pack.Has(screen + "/" + state + "/meta.json");

        /// <summary>Ekran durumunu yükler (son kullanılan 8 durum bellekte tutulur).</summary>
        public static DesignState Load(string screen, string state = "main")
        {
            var key = screen + "/" + state;
            if (Cache.TryGetValue(key, out var c)) { Lru.Remove(key); Lru.AddFirst(key); return c; }
            c = new DesignState(key);
            Cache[key] = c; Lru.AddFirst(key);
            while (Lru.Count > CacheSize)
            {
                var old = Lru.Last!.Value; Lru.RemoveLast();
                if (Cache.Remove(old, out var o)) o.Dispose();
            }
            return c;
        }

        /// <summary>Tüm ekran şablonu; yalnızca istenen giriş kutularının &lt;input&gt; etiketleri bırakılır.</summary>
        public string BodyWithInputs(ISet<string> keepInputs) =>
            Regex.Replace(Body, "<input name=\"(in\\d+)\"[^>]*/>", m => keepInputs.Contains(m.Groups[1].Value) ? m.Value : "");

        public void Dispose() => Images.Dispose();
    }

    /// <summary>
    /// DevExpress HTML şablonunun DataContext'i: her raster görsel bir özellik (${r12} gibi).
    /// Görseller ilk istendiğinde dosyadan okunur.
    /// </summary>
    public sealed class ImageContext : CustomTypeDescriptor, IDisposable
    {
        private readonly string _dir;
        private readonly Dictionary<string, Image?> _images = new();
        private readonly PropertyDescriptorCollection _props;

        public ImageContext(string dir, IEnumerable<string> names)
        {
            _dir = dir;
            _props = new PropertyDescriptorCollection(names.Select(n => (PropertyDescriptor)new ImageProperty(n)).ToArray());
        }

        public ImageContext(Dictionary<string, Image?> ready)
        {
            _dir = ""; _images = ready;
            _props = new PropertyDescriptorCollection(ready.Keys.Select(n => (PropertyDescriptor)new ImageProperty(n)).ToArray());
        }

        public Image? Get(string name)
        {
            if (_images.TryGetValue(name, out var img)) return img;
            if (_dir != "" && DesignState.ReadPacked(_dir + name + ".png") is { } data) img = new Bitmap(new MemoryStream(data));
            _images[name] = img;
            return img;
        }

        public override PropertyDescriptorCollection GetProperties() => _props;
        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes) => _props;

        public void Dispose()
        {
            foreach (var i in _images.Values) i?.Dispose();
            _images.Clear();
        }

        private sealed class ImageProperty : PropertyDescriptor
        {
            public ImageProperty(string name) : base(name, null) { }
            public override Type ComponentType => typeof(ImageContext);
            public override bool IsReadOnly => true;
            public override Type PropertyType => typeof(Image);
            public override bool CanResetValue(object component) => false;
            public override object? GetValue(object? component) => (component as ImageContext)?.Get(Name);
            public override void ResetValue(object component) { }
            public override void SetValue(object? component, object? value) { }
            public override bool ShouldSerializeValue(object component) => false;
        }
    }
}
