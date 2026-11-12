using System.Security.Cryptography;
using System.Text;

namespace tienda_backend.Infra
{
    /// <summary>
    /// Comprobación de la clave compartida con el bot (Bot:ApiKey, encabezado X-Bot-Key).
    /// Comparación en tiempo fijo para no filtrar la clave carácter por carácter.
    /// </summary>
    public static class BotAuth
    {
        public const string Encabezado = "X-Bot-Key";

        public static bool EsBot(HttpRequest request, IConfiguration config)
        {
            var esperada = config["Bot:ApiKey"];
            if (string.IsNullOrEmpty(esperada)) return false;
            if (!request.Headers.TryGetValue(Encabezado, out var recibida)) return false;

            var a = Encoding.UTF8.GetBytes(esperada);
            var b = Encoding.UTF8.GetBytes(recibida.ToString());
            return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
        }
    }
}
