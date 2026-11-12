using System.Text.RegularExpressions;

namespace tienda_backend.Infra
{
    /// <summary>
    /// Normalización de teléfonos mexicanos a 10 dígitos, con las mismas reglas que
    /// normalizar_telefono_mx del bot: acepta espacios, guiones, paréntesis, +52,
    /// el 1 de móvil y los prefijos viejos 01/044/045.
    /// </summary>
    public static class Telefono
    {
        /// <summary>Devuelve los 10 dígitos, o null si el número no es válido.</summary>
        public static string? NormalizarMx(string? entrada)
        {
            if (string.IsNullOrWhiteSpace(entrada)) return null;

            var d = Regex.Replace(entrada, @"\D", "");

            // Prefijos viejos de larga distancia y celular
            if (d.Length > 10 && (d.StartsWith("044") || d.StartsWith("045"))) d = d[3..];
            else if (d.Length > 10 && d.StartsWith("01")) d = d[2..];

            // Lada de país con o sin el 1 de móvil
            if (d.Length == 13 && d.StartsWith("521")) d = d[3..];
            else if (d.Length == 12 && d.StartsWith("52")) d = d[2..];
            else if (d.Length == 11 && d.StartsWith("1")) d = d[1..];

            if (d.Length != 10) return null;
            if (d[0] == '0' || d[0] == '1') return null;

            // Todos los dígitos iguales: casi siempre un número de relleno
            if (d.Distinct().Count() == 1) return null;

            return d;
        }

        /// <summary>Formato que espera Evolution y wa.me: 52 + 10 dígitos.</summary>
        public static string ConLada(string diezDigitos) => "52" + diezDigitos;
    }
}
