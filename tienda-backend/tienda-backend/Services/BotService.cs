using System.Net.Http.Json;

namespace tienda_backend.Services
{
    public class BotService
    {
        private readonly HttpClient _http;
        private readonly string _apiKey;
        private readonly ILogger<BotService> _log;

        public BotService(HttpClient http, IConfiguration config, ILogger<BotService> log)
        {
            _http = http;
            _apiKey = config["Bot:ApiKey"] ?? string.Empty;
            _log = log;
        }

        /// <summary>
        /// Manda un aviso al cliente por WhatsApp a través del bot.
        ///
        /// La instancia es obligatoria: con varios vendedores, es lo que decide desde
        /// qué número sale el mensaje. El bot rechaza la petición si falta, para no
        /// mandarle al cliente un aviso desde el número de otro negocio.
        /// </summary>
        public async Task<bool> EnviarAvisoAsync(string telefono, string texto, string? instancia)
        {
            if (string.IsNullOrWhiteSpace(instancia))
            {
                _log.LogWarning(
                    "No se envió el aviso a {Telefono}: el vendedor no tiene instancia de WhatsApp.",
                    telefono);
                return false;
            }

            try
            {
                var req = new HttpRequestMessage(HttpMethod.Post, "avisos")
                {
                    Content = JsonContent.Create(new { telefono, texto, instancia })
                };
                req.Headers.Add("X-Bot-Key", _apiKey);

                var resp = await _http.SendAsync(req);
                if (!resp.IsSuccessStatusCode)
                    _log.LogWarning("El bot rechazó el aviso a {Telefono} ({Instancia}): {Codigo}",
                        telefono, instancia, (int)resp.StatusCode);

                return resp.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error enviando el aviso a {Telefono}", telefono);
                return false;
            }
        }
    }
}
