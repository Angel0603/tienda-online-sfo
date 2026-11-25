using System.Globalization;
using System.Text.RegularExpressions;

namespace tienda_backend.Infra
{
    /// <summary>
    /// Saca las coordenadas del enlace que pega el vendedor desde Google Maps o
    /// Maps de iPhone.
    ///
    /// Se hace aquí y no en el navegador para que valga igual cuando el perfil se
    /// llene desde la pantalla, desde el bot o desde una herramienta.
    /// </summary>
    public static class Mapas
    {
        // Los formatos que usa Google: /@lat,lng,17z  ·  !3dlat!4dlng  ·  ?q=lat,lng
        // y los de Apple: ?ll=lat,lng  ·  &coordinate=lat,lng
        private static readonly Regex[] Patrones =
        {
            // El separador admite + y %20 además de espacio: Google devuelve
            // "/search/21.17,+-98.60", con el espacio codificado como +
            new(@"[/@](-?\d{1,3}\.\d+),(?:\s|\+|%20)*(-?\d{1,3}\.\d+)", RegexOptions.Compiled),
            new(@"!3d(-?\d{1,3}\.\d+)!4d(-?\d{1,3}\.\d+)", RegexOptions.Compiled),
            new(@"[?&](?:q|ll|coordinate|daddr|sll)=(-?\d{1,3}\.\d+),(?:\s|\+|%20)*(-?\d{1,3}\.\d+)",
                RegexOptions.Compiled | RegexOptions.IgnoreCase)
        };

        /// <summary>Dominios que no traen las coordenadas: hay que seguir la redirección.</summary>
        public static readonly string[] Acortadores =
        {
            "maps.app.goo.gl", "goo.gl/maps", "g.co/kgs", "maps.apple.com/p/"
        };

        /// <summary>True si el enlace es de los que hay que resolver antes de leer.</summary>
        public static bool EsCorto(string? enlace) =>
            !string.IsNullOrWhiteSpace(enlace)
            && Acortadores.Any(a => enlace.Contains(a, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Las coordenadas del enlace, o null si no las trae.
        ///
        /// <paramref name="motivo"/> explica el null en palabras que la pantalla
        /// le puede mostrar al vendedor, porque "no se pudo" a secas no le dice
        /// qué hacer.
        /// </summary>
        public static (double Lat, double Lng)? Leer(string? enlace, out string motivo)
        {
            motivo = string.Empty;

            if (string.IsNullOrWhiteSpace(enlace))
            {
                motivo = "No llegó ningún enlace.";
                return null;
            }

            var texto = enlace.Trim();

            // El vendedor puede pegar nada más "19.4326, -99.1332"
            var sueltas = Regex.Match(texto, @"^\s*(-?\d{1,3}\.\d+)\s*,\s*(-?\d{1,3}\.\d+)\s*$");
            if (sueltas.Success && Armar(sueltas, out var directo))
                return directo;

            foreach (var patron in Patrones)
            {
                var m = patron.Match(texto);
                if (m.Success && Armar(m, out var punto))
                    return punto;
            }

            if (EsCorto(texto))
            {
                // El servidor lo resuelve siguiendo la redirección; este motivo
                // solo se ve si eso falló
                motivo = "No pude abrir ese enlace corto. Ábrelo tú en el navegador y " +
                         "copia el enlace largo que aparece arriba.";
                return null;
            }

            motivo = "El enlace no trae coordenadas. En Google Maps mantén presionado " +
                     "el punto del local y usa Compartir, o escribe los números " +
                     "separados por coma.";
            return null;
        }

        /// <summary>
        /// Busca coordenadas dentro del HTML de una página de Maps.
        ///
        /// Solo usa los dos patrones que Google escribe en el cuerpo y que no se
        /// confunden con otra cosa. Los de la barra de direcciones (?q=, ?ll=) se
        /// dejan fuera a propósito: dentro de un HTML aparecen en enlaces a otros
        /// lugares, y devolverían el punto equivocado.
        /// </summary>
        public static (double Lat, double Lng)? LeerDeHtml(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return null;

            // !3d!4d es el par exacto del lugar; /@ es el centro del mapa
            foreach (var patron in new[] { Patrones[1], Patrones[0] })
            {
                var m = patron.Match(html);
                if (m.Success && Armar(m, out var punto))
                    return punto;
            }

            return null;
        }

        private static bool Armar(Match m, out (double Lat, double Lng)? punto)
        {
            punto = null;

            // InvariantCulture a propósito: el enlace trae punto decimal aunque
            // el servidor esté en español, donde la coma es el separador.
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float,
                                 CultureInfo.InvariantCulture, out var lat)) return false;
            if (!double.TryParse(m.Groups[2].Value, NumberStyles.Float,
                                 CultureInfo.InvariantCulture, out var lng)) return false;

            // Fuera de rango significa que se emparejó un número que no era una
            // coordenada, por ejemplo el nivel de zoom
            if (lat is < -90 or > 90 || lng is < -180 or > 180) return false;

            punto = (lat, lng);
            return true;
        }
    }
}
