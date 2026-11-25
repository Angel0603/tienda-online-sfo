using tienda_backend.Infra;

namespace tienda_backend.Services
{
    /// <summary>
    /// Resuelve el enlace de mapa que pega el vendedor, incluidos los cortos.
    ///
    /// Un enlace de "Compartir" de Google Maps en el teléfono es siempre corto
    /// (maps.app.goo.gl) y no trae coordenadas: hay que seguir la redirección
    /// para llegar al largo. Eso lo hace el servidor y no el navegador del
    /// vendedor, porque desde la página web otro dominio bloquea la petición.
    ///
    /// Pedirle al vendedor que abra el enlace y copie el largo funcionaba, pero
    /// es justo el paso donde alguien que no está acostumbrado abandona.
    /// </summary>
    public class EnlacesMapaService
    {
        private const int MaxRedirecciones = 5;

        // Suficiente para encontrar las coordenadas sin tragarse una página entera
        private const int MaxBytesHtml = 400_000;

        private readonly HttpClient _http;
        private readonly ILogger<EnlacesMapaService> _log;

        public EnlacesMapaService(HttpClient http, ILogger<EnlacesMapaService> log)
        {
            _http = http;
            _log = log;
        }

        /// <summary>
        /// Las coordenadas del enlace, o null con un motivo en palabras que la
        /// pantalla le puede mostrar al vendedor.
        /// </summary>
        public async Task<(double Lat, double Lng)?> ResolverAsync(
            string? enlace, CancellationToken ct = default)
        {
            var punto = Mapas.Leer(enlace, out _);
            if (punto is not null) return punto;

            if (string.IsNullOrWhiteSpace(enlace)) return null;

            // Solo se sale a la red por un enlace corto conocido. Cualquier otro
            // texto no dispara una petición a un sitio arbitrario.
            if (!Mapas.EsCorto(enlace)) return null;

            return await SeguirAsync(enlace.Trim(), ct);
        }

        private async Task<(double Lat, double Lng)?> SeguirAsync(string url, CancellationToken ct)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var actual)) return null;
            if (actual.Scheme != Uri.UriSchemeHttps && actual.Scheme != Uri.UriSchemeHttp)
                return null;

            try
            {
                for (var salto = 0; salto < MaxRedirecciones; salto++)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, actual);

                    // Sin un navegador reconocible, Google responde una página de
                    // consentimiento en lugar de redirigir
                    req.Headers.TryAddWithoutValidation(
                        "User-Agent",
                        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
                        "(KHTML, like Gecko) Chrome/122.0 Safari/537.36");
                    req.Headers.TryAddWithoutValidation("Accept-Language", "es-MX,es;q=0.9");

                    using var resp = await _http.SendAsync(
                        req, HttpCompletionOption.ResponseHeadersRead, ct);

                    var destino = resp.Headers.Location;
                    if (destino is not null)
                    {
                        actual = destino.IsAbsoluteUri ? destino : new Uri(actual, destino);

                        // La URL de destino suele traer ya las coordenadas
                        var enDestino = Mapas.Leer(actual.ToString(), out _);
                        if (enDestino is not null) return enDestino;

                        continue;
                    }

                    // Sin redirección: la respuesta final. Las coordenadas pueden
                    // estar en la URL a la que se llegó o dentro del HTML.
                    var enUrl = Mapas.Leer(actual.ToString(), out _);
                    if (enUrl is not null) return enUrl;

                    if (!resp.IsSuccessStatusCode)
                    {
                        _log.LogInformation(
                            "El enlace de mapa respondió {Codigo} y no trae coordenadas.",
                            (int)resp.StatusCode);
                        return null;
                    }

                    var html = await LeerPrincipioAsync(resp, ct);
                    return Mapas.LeerDeHtml(html);
                }

                _log.LogInformation("El enlace de mapa dio más de {Max} redirecciones.",
                    MaxRedirecciones);
                return null;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Que no se pueda resolver no es un fallo del guardado: el local
                // se guarda sin punto en el mapa y el vendedor lo puede reintentar
                _log.LogWarning(ex, "No se pudo resolver el enlace de mapa.");
                return null;
            }
        }

        /// <summary>Lee solo el principio del HTML: ahí vienen las coordenadas.</summary>
        private static async Task<string> LeerPrincipioAsync(
            HttpResponseMessage resp, CancellationToken ct)
        {
            await using var flujo = await resp.Content.ReadAsStreamAsync(ct);

            var buffer = new byte[MaxBytesHtml];
            var leidos = 0;

            while (leidos < buffer.Length)
            {
                var n = await flujo.ReadAsync(buffer.AsMemory(leidos), ct);
                if (n == 0) break;
                leidos += n;
            }

            return System.Text.Encoding.UTF8.GetString(buffer, 0, leidos);
        }
    }
}
