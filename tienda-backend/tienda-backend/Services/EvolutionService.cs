using System.Net.Http.Json;
using System.Text.Json;

namespace tienda_backend.Services
{
    /// <summary>
    /// Habla con Evolution API para crear la instancia de WhatsApp de cada vendedor,
    /// registrarle el webhook del bot y consultar su QR y su estado de conexión.
    ///
    /// La apikey global de Evolution vive en user secrets (Evolution:ApiKey) y nunca
    /// sale de aquí: el panel de administración pasa por este backend, no por Evolution.
    /// </summary>
    public class EvolutionService
    {
        private readonly HttpClient _http;
        private readonly IConfiguration _config;
        private readonly ILogger<EvolutionService> _log;

        public EvolutionService(HttpClient http, IConfiguration config, ILogger<EvolutionService> log)
        {
            _http = http;
            _config = config;
            _log = log;
        }

        /// <summary>URL pública del webhook del bot, con el token en la query.</summary>
        private string UrlWebhook()
        {
            var baseUrl = (_config["Bot:WebhookUrl"] ?? "").TrimEnd('/');
            var token = _config["Bot:WebhookToken"] ?? "";
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new InvalidOperationException(
                    "Falta Bot:WebhookUrl (la URL pública del bot, p. ej. la de ngrok en desarrollo).");
            return $"{baseUrl}/webhook/mensaje?token={Uri.EscapeDataString(token)}";
        }

        /// <summary>
        /// Crea la instancia y le deja el webhook puesto. Devuelve el QR en base64
        /// si Evolution lo entrega de una vez; si no, se pide luego con ObtenerQrAsync.
        /// </summary>
        public async Task<string?> CrearInstanciaAsync(string instancia, CancellationToken ct = default)
        {
            var cuerpo = new
            {
                instanceName = instancia,
                qrcode = true,
                integration = "WHATSAPP-BAILEYS",
                webhook = new
                {
                    enabled = true,
                    url = UrlWebhook(),
                    events = new[] { "MESSAGES_UPSERT" }
                }
            };

            using var resp = await _http.PostAsJsonAsync("instance/create", cuerpo, ct);
            var texto = await resp.Content.ReadAsStringAsync(ct);

            if (!resp.IsSuccessStatusCode)
            {
                _log.LogError("Evolution no pudo crear la instancia {Instancia}: {Codigo} {Cuerpo}",
                    instancia, (int)resp.StatusCode, texto);
                throw new InvalidOperationException(
                    $"Evolution respondió {(int)resp.StatusCode} al crear la instancia.");
            }

            // Por si esta versión de Evolution ignoró el webhook del create.
            await RegistrarWebhookAsync(instancia, ct);

            return LeerQr(texto);
        }

        /// <summary>Vuelve a registrar el webhook. Hace falta cada vez que cambia la URL
        /// pública (con ngrok gratis el subdominio cambia en cada reinicio).</summary>
        public async Task RegistrarWebhookAsync(string instancia, CancellationToken ct = default)
        {
            var cuerpo = new
            {
                webhook = new
                {
                    enabled = true,
                    url = UrlWebhook(),
                    events = new[] { "MESSAGES_UPSERT" }
                }
            };

            using var resp = await _http.PostAsJsonAsync($"webhook/set/{instancia}", cuerpo, ct);
            if (!resp.IsSuccessStatusCode)
            {
                var texto = await resp.Content.ReadAsStringAsync(ct);
                _log.LogError("Evolution no pudo registrar el webhook de {Instancia}: {Codigo} {Cuerpo}",
                    instancia, (int)resp.StatusCode, texto);
                throw new InvalidOperationException(
                    $"Evolution respondió {(int)resp.StatusCode} al registrar el webhook.");
            }
        }

        /// <summary>QR para vincular el teléfono del vendedor, en base64. Null si ya está conectado.</summary>
        public async Task<string?> ObtenerQrAsync(string instancia, CancellationToken ct = default)
        {
            using var resp = await _http.GetAsync($"instance/connect/{instancia}", ct);
            var texto = await resp.Content.ReadAsStringAsync(ct);

            if (!resp.IsSuccessStatusCode)
            {
                _log.LogWarning("Evolution no dio QR de {Instancia}: {Codigo} {Cuerpo}",
                    instancia, (int)resp.StatusCode, texto);
                return null;
            }

            return LeerQr(texto);
        }

        /// <summary>Estado de conexión tal cual lo reporta Evolution: open, connecting, close…</summary>
        public async Task<string> ObtenerEstadoAsync(string instancia, CancellationToken ct = default)
        {
            using var resp = await _http.GetAsync($"instance/connectionState/{instancia}", ct);
            if (!resp.IsSuccessStatusCode) return "desconocido";

            var texto = await resp.Content.ReadAsStringAsync(ct);
            try
            {
                using var doc = JsonDocument.Parse(texto);
                if (doc.RootElement.TryGetProperty("instance", out var inst) &&
                    inst.TryGetProperty("state", out var estado))
                    return estado.GetString() ?? "desconocido";
                if (doc.RootElement.TryGetProperty("state", out var estado2))
                    return estado2.GetString() ?? "desconocido";
            }
            catch (JsonException) { }

            return "desconocido";
        }

        /// <summary>Cierra la sesión de WhatsApp sin borrar la instancia.</summary>
        public async Task DesconectarAsync(string instancia, CancellationToken ct = default)
        {
            using var resp = await _http.DeleteAsync($"instance/logout/{instancia}", ct);
            if (!resp.IsSuccessStatusCode)
                _log.LogWarning("No se pudo desconectar {Instancia}: {Codigo}",
                    instancia, (int)resp.StatusCode);
        }

        /// <summary>Borra la instancia. Solo para deshacer un alta que salió mal.</summary>
        public async Task EliminarInstanciaAsync(string instancia, CancellationToken ct = default)
        {
            using var resp = await _http.DeleteAsync($"instance/delete/{instancia}", ct);
            if (!resp.IsSuccessStatusCode)
                _log.LogWarning("No se pudo borrar la instancia {Instancia}: {Codigo}",
                    instancia, (int)resp.StatusCode);
        }

        /// <summary>El QR viene en base64 o en qrcode.base64 según la versión de Evolution.</summary>
        private static string? LeerQr(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var raiz = doc.RootElement;

                if (raiz.TryGetProperty("qrcode", out var qr))
                {
                    if (qr.TryGetProperty("base64", out var b64)) return b64.GetString();
                    if (qr.TryGetProperty("code", out var code)) return code.GetString();
                }
                if (raiz.TryGetProperty("base64", out var b64raiz)) return b64raiz.GetString();
                if (raiz.TryGetProperty("code", out var coderaiz)) return coderaiz.GetString();
            }
            catch (JsonException) { }

            return null;
        }
    }
}
