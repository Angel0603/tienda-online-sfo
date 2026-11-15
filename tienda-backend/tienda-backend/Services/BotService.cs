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

        /// <summary>
        /// Le pide al bot que vuelva a atender a un cliente antes de que se cumplan
        /// las 12 horas de pausa.
        ///
        /// Cuando un chat pasa al vendedor, el bot se calla con ese cliente. Si el
        /// vendedor ya terminó de atenderlo, esto devuelve la conversación al bot
        /// sin esperar, en vez de depender de que el cliente escriba "menú".
        /// </summary>
        public async Task<bool> ReactivarChatAsync(string telefono, string? instancia)
        {
            if (string.IsNullOrWhiteSpace(instancia))
            {
                _log.LogWarning(
                    "No se reactivó el chat de {Telefono}: el vendedor no tiene instancia de WhatsApp.",
                    telefono);
                return false;
            }

            try
            {
                var req = new HttpRequestMessage(HttpMethod.Post, "reactivar")
                {
                    Content = JsonContent.Create(new { telefono, instancia })
                };
                req.Headers.Add("X-Bot-Key", _apiKey);

                var resp = await _http.SendAsync(req);
                if (!resp.IsSuccessStatusCode)
                    _log.LogWarning("El bot rechazó la reactivación de {Telefono} ({Instancia}): {Codigo}",
                        telefono, instancia, (int)resp.StatusCode);

                return resp.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error reactivando el chat de {Telefono}", telefono);
                return false;
            }
        }

        /// <summary>
        /// Le dice al bot que tire su copia del perfil de este vendedor.
        ///
        /// El bot guarda el perfil unos minutos para no pedirlo en cada pregunta
        /// del cliente. Sin este avisito, un horario recién cambiado tardaría en
        /// notarse, y el vendedor pensaría que no se guardó.
        ///
        /// Si falla no pasa nada grave: la copia caduca sola. Por eso no
        /// propaga la excepción ni hace fallar el guardado del perfil.
        /// </summary>
        public async Task OlvidarPerfilAsync(Guid vendedorId)
        {
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Post, "perfil-cambio")
                {
                    Content = JsonContent.Create(new { vendedorId })
                };
                req.Headers.Add("X-Bot-Key", _apiKey);

                var resp = await _http.SendAsync(req);
                if (!resp.IsSuccessStatusCode)
                    _log.LogWarning("El bot no pudo olvidar el perfil de {Vendedor}: {Codigo}",
                        vendedorId, (int)resp.StatusCode);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex,
                    "No se avisó al bot del cambio de perfil de {Vendedor}; su copia caducará sola.",
                    vendedorId);
            }
        }
    }
}
