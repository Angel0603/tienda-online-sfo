using System.Net.Http.Headers;

namespace tienda_backend.Services
{
    public class BgClearService
    {
        private readonly HttpClient _http;
        private readonly ILogger<BgClearService> _logger;

        public BgClearService(HttpClient http, ILogger<BgClearService> logger)
        {
            _http = http;
            _logger = logger;
        }

        public async Task<byte[]?> QuitarFondoAsync(IFormFile archivo, CancellationToken ct)
        {
            using var contenido = new MultipartFormDataContent();
            using var stream = archivo.OpenReadStream();

            var imagen = new StreamContent(stream);
            imagen.Headers.ContentType = new MediaTypeHeaderValue(archivo.ContentType);

            contenido.Add(imagen, "image_file", archivo.FileName);
            contenido.Add(new StringContent("preview"), "size");   // gratis, máx. 800 px
            contenido.Add(new StringContent("png"), "format");
            contenido.Add(new StringContent("false"), "store");    // no guarda el resultado en su cuenta (la foto igual se sube para procesarse)

            using var request = new HttpRequestMessage(HttpMethod.Post, "remove") { Content = contenido };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/png"));

            try
            {
                using var response = await _http.SendAsync(request, ct);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("BGClear respondió {Status}", (int)response.StatusCode);
                    return null;
                }

                return await response.Content.ReadAsByteArrayAsync(ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogWarning(ex, "No se pudo contactar a BGClear");
                return null;
            }
        }
    }
}