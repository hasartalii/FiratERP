using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace FiratERP.Desktop.Common
{
    /// <summary>
    /// İsteğe bağlı dış yapay zekâ bağlantısı. Yalnız FIRATERP_AI_KEY ortam değişkeni tanımlıysa ve yerleşik motor
    /// soruyu kayıtlarla eşleştiremediyse kullanılır. Anahtar kodda veya veritabanında saklanmaz.
    /// Açıkken soru metni ve kısa kayıt özeti servise gönderilir; KVKK değerlendirmesi yapılmadan açılmamalıdır.
    /// </summary>
    public static class ExternalAssistant
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };
        private static string? Key => Environment.GetEnvironmentVariable("FIRATERP_AI_KEY");
        public static bool Enabled => !string.IsNullOrWhiteSpace(Key);

        public static async Task<string?> Ask(string question, string context)
        {
            try
            {
                var body = JsonSerializer.Serialize(new
                {
                    model = Environment.GetEnvironmentVariable("FIRATERP_AI_MODEL") ?? "claude-haiku-5-5", max_tokens = 500,
                    system = "Fırat Hava Yolları uygulamasının asistanısın. Türkçe, kısa ve net cevap ver. Şirkete özel bilgiyi yalnız aşağıdaki kayıtlardan al; kayıtta yoksa bilmediğini söyle. Kayıtlar: " + context,
                    messages = new[] { new { role = "user", content = question } },
                });
                using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                req.Headers.Add("x-api-key", Key); req.Headers.Add("anthropic-version", "2023-06-01");
                using var res = await Http.SendAsync(req); if (!res.IsSuccessStatusCode) return null;
                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
                return string.Concat(doc.RootElement.GetProperty("content").EnumerateArray().Where(c => c.GetProperty("type").GetString() == "text").Select(c => c.GetProperty("text").GetString()));
            }
            catch { return null; }
        }
    }
}
