using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace FiratERP.Desktop.Data
{
    /// <summary>
    /// SQL Server bağlantısı ve modellerden otomatik tablo eşlemesi.
    /// Her model sınıfı bir tabloya karşılık gelir; tablo yoksa oluşturulur, eksik sütunlar eklenir.
    /// Basit tipler kendi sütun tipine, liste/dizi gibi karmaşık tipler JSON metnine yazılır.
    /// Her satırın gizli bir RowId birincil anahtarı vardır.
    /// </summary>
    public sealed class Db
    {
        public string ConnectionString { get; }
        public string Server { get; }
        public string Database { get; }

        private Db(string cs)
        {
            ConnectionString = cs;
            var b = new SqlConnectionStringBuilder(cs);
            Server = b.DataSource; Database = b.InitialCatalog;
        }

        /// <summary>Ayar dosyası (firaterp.json) veya bilinen yerel sunucular denenir; ilk bağlanan kullanılır.</summary>
        public static Db? Connect(out string log)
        {
            var sb = new StringBuilder();
            var candidates = new List<string>();
            var cfg = Path.Combine(AppContext.BaseDirectory, "firaterp.json");
            if (File.Exists(cfg))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(cfg));
                    if (doc.RootElement.TryGetProperty("ConnectionString", out var v) && !string.IsNullOrWhiteSpace(v.GetString()))
                        candidates.Add(v.GetString()!);
                }
                catch (Exception ex) { sb.AppendLine("firaterp.json okunamadı: " + ex.Message); }
            }
            foreach (var srv in new[] { @".\SQLEXPRESS", @"(localdb)\MSSQLLocalDB", "." })
                candidates.Add($"Server={srv};Database={Environment.GetEnvironmentVariable("FIRATERP_DB") ?? "FiratERP"};Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;Connect Timeout=4");

            foreach (var cs in candidates)
            {
                try
                {
                    var b = new SqlConnectionStringBuilder(cs);
                    var dbName = string.IsNullOrEmpty(b.InitialCatalog) ? "FiratERP" : b.InitialCatalog;
                    var master = new SqlConnectionStringBuilder(cs) { InitialCatalog = "master" }.ConnectionString;
                    using (var c = new SqlConnection(master))
                    {
                        c.Open();
                        using var cmd = c.CreateCommand();
                        cmd.CommandText = $"IF DB_ID(@n) IS NULL EXEC('CREATE DATABASE [{dbName}] COLLATE Turkish_100_CI_AS')";
                        cmd.Parameters.AddWithValue("@n", dbName);
                        cmd.ExecuteNonQuery();
                    }
                    b.InitialCatalog = dbName;
                    using (var c = new SqlConnection(b.ConnectionString)) c.Open();
                    sb.AppendLine("Bağlandı: " + b.DataSource + " / " + dbName);
                    log = sb.ToString();
                    return new Db(b.ConnectionString);
                }
                catch (Exception ex) { sb.AppendLine("Bağlanılamadı (" + new SqlConnectionStringBuilder(cs).DataSource + "): " + ex.Message.Split('\n')[0]); }
            }
            log = sb.ToString();
            return null;
        }

        public SqlConnection Open() { var c = new SqlConnection(ConnectionString); c.Open(); return c; }

        public int Execute(string sql, params (string, object?)[] p)
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
            return cmd.ExecuteNonQuery();
        }

        public object? Scalar(string sql, params (string, object?)[] p)
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
            var r = cmd.ExecuteScalar();
            return r == DBNull.Value ? null : r;
        }

        // ------------------------------------------------------------------ eşleme
        private static readonly ConditionalWeakTable<object, StrongBox<int>> RowIds = new();
        public static int RowIdOf(object o) => RowIds.TryGetValue(o, out var b) ? b.Value : 0;
        private static void SetRowId(object o, int id) { RowIds.Remove(o); RowIds.Add(o, new StrongBox<int>(id)); }

        public static string TableOf(Type t) => t.Name;

        public static PropertyInfo[] Columns(Type t) =>
            t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
             .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && p.SetMethod!.IsPublic)
             .ToArray();

        private static bool IsSimple(Type t)
        {
            t = Nullable.GetUnderlyingType(t) ?? t;
            return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(TimeSpan) || t == typeof(Guid);
        }

        private static string SqlType(Type t)
        {
            var u = Nullable.GetUnderlyingType(t) ?? t;
            if (u == typeof(int) || u == typeof(short) || u == typeof(byte)) return "INT";
            if (u == typeof(long)) return "BIGINT";
            if (u == typeof(bool)) return "BIT";
            if (u == typeof(double) || u == typeof(float)) return "FLOAT";
            if (u == typeof(decimal)) return "DECIMAL(19,4)";
            if (u == typeof(DateTime)) return "DATETIME2";
            if (u == typeof(TimeSpan)) return "TIME";
            if (u == typeof(Guid)) return "UNIQUEIDENTIFIER";
            return "NVARCHAR(MAX)";
        }

        private static object ToDb(PropertyInfo p, object? v)
        {
            if (v == null) return DBNull.Value;
            var u = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            if (u.IsEnum) return v.ToString()!;
            if (!IsSimple(u)) return JsonSerializer.Serialize(v, p.PropertyType);
            return v;
        }

        private static object? FromDb(PropertyInfo p, object v)
        {
            if (v == DBNull.Value) return p.PropertyType.IsValueType && Nullable.GetUnderlyingType(p.PropertyType) == null ? Activator.CreateInstance(p.PropertyType) : null;
            var u = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            if (u.IsEnum) return Enum.TryParse(u, v.ToString(), out var e) ? e : Activator.CreateInstance(u);
            if (!IsSimple(u)) return JsonSerializer.Deserialize((string)v, p.PropertyType);
            if (u == typeof(float)) return Convert.ToSingle(v);
            if (u == typeof(short)) return Convert.ToInt16(v);
            if (u == typeof(byte)) return Convert.ToByte(v);
            return v;
        }

        /// <summary>Tabloyu oluşturur veya eksik sütunları ekler. Yeni oluşturulduysa true.</summary>
        public bool EnsureTable(Type t)
        {
            var name = TableOf(t);
            var cols = Columns(t);
            var exists = Scalar("SELECT OBJECT_ID(@n, 'U')", ("@n", "dbo." + name)) != null;
            if (!exists)
            {
                var defs = string.Join(",\n  ", cols.Select(c => $"[{c.Name}] {SqlType(c.PropertyType)} NULL"));
                Execute($"CREATE TABLE dbo.[{name}] (\n  RowId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,\n  {defs}\n)");
                return true;
            }
            var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var c = Open())
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sys.columns WHERE object_id = OBJECT_ID(@n)";
                cmd.Parameters.AddWithValue("@n", "dbo." + name);
                using var r = cmd.ExecuteReader();
                while (r.Read()) have.Add(r.GetString(0));
            }
            foreach (var col in cols.Where(c => !have.Contains(c.Name)))
                Execute($"ALTER TABLE dbo.[{name}] ADD [{col.Name}] {SqlType(col.PropertyType)} NULL");
            return false;
        }

        public string CreateScript(Type t)
        {
            var defs = string.Join(",\n  ", Columns(t).Select(c => $"[{c.Name}] {SqlType(c.PropertyType)} NULL"));
            return $"CREATE TABLE dbo.[{TableOf(t)}] (\n  RowId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,\n  {defs}\n);\nGO\n";
        }

        public int Count(Type t) => Convert.ToInt32(Scalar($"SELECT COUNT(*) FROM dbo.[{TableOf(t)}]"));

        public IList Load(Type t)
        {
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(t))!;
            var cols = Columns(t).ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = $"SELECT * FROM dbo.[{TableOf(t)}] ORDER BY RowId";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var o = Activator.CreateInstance(t)!;
                for (int i = 0; i < r.FieldCount; i++)
                {
                    var n = r.GetName(i);
                    if (n == "RowId") { SetRowId(o, r.GetInt32(i)); continue; }
                    if (cols.TryGetValue(n, out var p))
                        try { p.SetValue(o, FromDb(p, r.GetValue(i))); } catch { }
                }
                list.Add(o);
            }
            return list;
        }

        public void Insert(object o, SqlConnection? shared = null, SqlTransaction? tx = null)
        {
            var t = o.GetType();
            var cols = Columns(t);
            var c = shared ?? Open();
            try
            {
                using var cmd = c.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = $"INSERT INTO dbo.[{TableOf(t)}] ({string.Join(",", cols.Select(x => $"[{x.Name}]"))}) " +
                                  $"VALUES ({string.Join(",", cols.Select((x, i) => "@p" + i))}); SELECT CAST(SCOPE_IDENTITY() AS INT);";
                for (int i = 0; i < cols.Length; i++) cmd.Parameters.AddWithValue("@p" + i, ToDb(cols[i], cols[i].GetValue(o)));
                SetRowId(o, (int)cmd.ExecuteScalar()!);
            }
            finally { if (shared == null) c.Dispose(); }
        }

        public void Update(object o)
        {
            var id = RowIdOf(o);
            if (id == 0) { Insert(o); return; }
            var t = o.GetType();
            var cols = Columns(t);
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = $"UPDATE dbo.[{TableOf(t)}] SET {string.Join(",", cols.Select((x, i) => $"[{x.Name}]=@p{i}"))} WHERE RowId=@id";
            for (int i = 0; i < cols.Length; i++) cmd.Parameters.AddWithValue("@p" + i, ToDb(cols[i], cols[i].GetValue(o)));
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }

        public void Delete(object o)
        {
            var id = RowIdOf(o);
            if (id == 0) return;
            Execute($"DELETE FROM dbo.[{TableOf(o.GetType())}] WHERE RowId=@id", ("@id", id));
        }

        /// <summary>Boş tabloya başlangıç verisini tek işlemde yazar.</summary>
        public void Seed(IEnumerable items)
        {
            using var c = Open();
            using var tx = c.BeginTransaction();
            foreach (var o in items) Insert(o, c, tx);
            tx.Commit();
        }
    }
}
