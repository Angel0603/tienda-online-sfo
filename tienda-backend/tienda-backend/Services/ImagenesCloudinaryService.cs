using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using tienda_backend.Infra;

namespace tienda_backend.Services
{
    /// <summary>
    /// Borra imágenes en Cloudinary.
    ///
    /// Vive en el backend y no en el navegador porque borrar exige firmar la
    /// petición con el API Secret, y ese secreto no puede salir del servidor:
    /// quien lo tenga puede borrar cualquier imagen de la cuenta.
    ///
    /// El navegador sí borra lo que acaba de subir, con el delete_token, pero
    /// ese token caduca en unas horas. Para una imagen que se reemplaza meses
    /// después, el único camino es este.
    /// </summary>
    public class ImagenesCloudinaryService
    {
        private readonly HttpClient _http;
        private readonly string _cloudName;
        private readonly string _apiKey;
        private readonly string _apiSecret;
        private readonly ILogger<ImagenesCloudinaryService> _log;

        public ImagenesCloudinaryService(
            HttpClient http,
            IConfiguration config,
            ILogger<ImagenesCloudinaryService> log)
        {
            _http = http;
            _cloudName = config["Cloudinary:CloudName"] ?? string.Empty;
            _apiKey = config["Cloudinary:ApiKey"] ?? string.Empty;
            _apiSecret = config["Cloudinary:ApiSecret"] ?? string.Empty;
            _log = log;
        }

        private bool Configurado =>
            !string.IsNullOrWhiteSpace(_cloudName)
            && !string.IsNullOrWhiteSpace(_apiKey)
            && !string.IsNullOrWhiteSpace(_apiSecret);

        /// <summary>
        /// Borra la imagen de esa URL, si se puede averiguar cuál es.
        ///
        /// No borra, y no es un error, cuando la URL está vacía, no es de
        /// Cloudinary, o no se le puede sacar el public_id. Es deliberado:
        /// dejar una imagen huérfana cuesta unos kilobytes, y borrar la
        /// equivocada no se puede deshacer.
        ///
        /// Nunca lanza. Un fallo al borrar no debe tumbar el guardado que lo
        /// provocó: el vendedor ya cambió su logo y eso es lo que importa.
        /// </summary>
        public async Task<bool> BorrarPorUrlAsync(string? url)
        {
            var publicId = CloudinaryIds.PublicIdDe(url);
            if (string.IsNullOrEmpty(publicId)) return false;

            return await BorrarAsync(publicId);
        }

        /// <summary>
        /// Borra, pero solo si la URL vieja y la nueva apuntan a imágenes
        /// distintas. Evita borrar la que se acaba de guardar cuando el
        /// vendedor guarda el formulario sin haber cambiado la foto.
        /// </summary>
        public async Task<bool> BorrarSiCambioAsync(string? urlVieja, string? urlNueva)
        {
            var vieja = CloudinaryIds.PublicIdDe(urlVieja);
            if (string.IsNullOrEmpty(vieja)) return false;

            var nueva = CloudinaryIds.PublicIdDe(urlNueva);
            if (string.Equals(vieja, nueva, StringComparison.Ordinal)) return false;

            return await BorrarAsync(vieja);
        }

        public async Task<bool> BorrarAsync(string publicId)
        {
            if (string.IsNullOrWhiteSpace(publicId)) return false;

            if (!Configurado)
            {
                _log.LogWarning(
                    "No se borró {PublicId} en Cloudinary: faltan Cloudinary:CloudName, " +
                    "ApiKey o ApiSecret en la configuración.", publicId);
                return false;
            }

            try
            {
                // Cloudinary firma así: los parámetros en orden alfabético, unidos
                // por &, con el API Secret pegado al final, y de todo eso SHA-1
                var marca = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                    .ToString(CultureInfo.InvariantCulture);

                var firma = Sha1($"public_id={publicId}&timestamp={marca}{_apiSecret}");

                var contenido = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["public_id"] = publicId,
                    ["timestamp"] = marca,
                    ["api_key"] = _apiKey,
                    ["signature"] = firma
                });

                var url = $"https://api.cloudinary.com/v1_1/{_cloudName}/image/destroy";
                var resp = await _http.PostAsync(url, contenido);
                var cuerpo = await resp.Content.ReadAsStringAsync();

                // Cloudinary responde 200 con {"result":"not found"} cuando la
                // imagen ya no estaba: no es un fallo que valga la pena gritar
                if (resp.IsSuccessStatusCode && cuerpo.Contains("\"ok\""))
                {
                    _log.LogInformation("Imagen borrada en Cloudinary: {PublicId}", publicId);
                    return true;
                }

                _log.LogWarning("Cloudinary no borró {PublicId}: {Codigo} {Cuerpo}",
                    publicId, (int)resp.StatusCode, Recortar(cuerpo));
                return false;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Error borrando {PublicId} en Cloudinary", publicId);
                return false;
            }
        }

        private static string Sha1(string texto)
        {
            var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(texto));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        private static string Recortar(string texto) =>
            texto.Length <= 200 ? texto : texto[..200];
    }
}
