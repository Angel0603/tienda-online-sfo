using System.Globalization;
using System.Text.RegularExpressions;

namespace tienda_backend.Infra
{
    /// <summary>
    /// Saca las coordenadas del enlace que pega el vendedor desde Google Maps o
    /// Maps de iPhone, y del que pega el cliente al corregir su domicilio.
    ///
    /// Se hace aquí y no en el navegador para que valga igual cuando el perfil se
    /// llene desde la pantalla, desde el bot o desde una herramienta.
    ///
    /// Hay dos familias de enlace largo y se ven distintas. La de un *lugar* —un
    /// negocio, una calle con número— trae el tramo "/@21.175,-98.590,17z". La de
    /// un *pin suelto*, que es lo que sale al mantener apretado un punto del mapa,
    /// no trae arroba en ninguna parte: el punto está en el blob "data=" como
    /// !3d!4d, y el nombre del sitio son las propias coordenadas en grados,
    /// minutos y segundos. Las dos se leen aquí.
    /// </summary>
    public static class Mapas
    {
        // El orden importa: !3d!4d es el punto marcado, mientras que la arroba es
        // el centro de la vista. Casi siempre coinciden, pero si el usuario movió
        // el mapa antes de copiar el enlace, la arroba queda corrida y el paquete
        // se iría a la cuadra de al lado.
        private static readonly Regex[] Patrones =
        {
            new(@"!3d(-?\d{1,3}\.\d+)!4d(-?\d{1,3}\.\d+)", RegexOptions.Compiled),

            // El separador admite + y %20 además de espacio: Google devuelve
            // "/search/21.17,+-98.60", con el espacio codificado como +
            new(@"[/@](-?\d{1,3}\.\d+),(?:\s|\+|%20)*(-?\d{1,3}\.\d+)", RegexOptions.Compiled),

            new(@"[?&](?:q|ll|coordinate|daddr|sll|center|destination|query)=" +
                @"(-?\d{1,3}\.\d+),(?:\s|\+|%20)*(-?\d{1,3}\.\d+)",
                RegexOptions.Compiled | RegexOptions.IgnoreCase)
        };

        /// <summary>
        /// Coordenadas en grados, minutos y segundos: 21°10'30.2"N 98°35'25.7"W.
        ///
        /// Es el nombre que Google le pone a un pin suelto. Sirve de red por
        /// abajo: aunque cambie el formato del blob "data=", el nombre sigue
        /// siendo las coordenadas y de ahí se reconstruyen.
        /// </summary>
        private static readonly Regex Dms = new(
            @"(\d{1,3})\s*°\s*(\d{1,2})\s*'\s*(?:(\d{1,2}(?:[.,]\d+)?)\s*[""″])?\s*([NSEWO])",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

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

            // Se busca en el enlace tal cual y en su versión decodificada. Lo
            // segundo es lo que destapa los grados y las comillas del pin suelto,
            // que viajan como %C2%B0 y %22.
            foreach (var version in new[] { texto, Decodificar(texto) })
            {
                foreach (var patron in Patrones)
                {
                    var m = patron.Match(version);
                    if (m.Success && Armar(m, out var punto))
                        return punto;
                }

                var enGrados = LeerDms(version);
                if (enGrados is not null) return enGrados;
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
        /// lugares, y devolverían el punto equivocado. Los grados tampoco entran
        /// aquí, por lo mismo: una página de Maps menciona varios sitios.
        /// </summary>
        public static (double Lat, double Lng)? LeerDeHtml(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return null;

            // !3d!4d es el par exacto del lugar; /@ es el centro del mapa
            foreach (var patron in new[] { Patrones[0], Patrones[1] })
            {
                var m = patron.Match(html);
                if (m.Success && Armar(m, out var punto))
                    return punto;
            }

            return null;
        }

        /// <summary>
        /// El enlace con los %XX resueltos, o tal cual si venía mal formado.
        /// </summary>
        private static string Decodificar(string texto)
        {
            try
            {
                // El + de Google es un espacio, y separa los dos grupos de grados
                return Uri.UnescapeDataString(texto).Replace('+', ' ');
            }
            catch (UriFormatException)
            {
                return texto;
            }
        }

        /// <summary>Las coordenadas escritas en grados, minutos y segundos.</summary>
        private static (double Lat, double Lng)? LeerDms(string texto)
        {
            double? lat = null, lng = null;

            foreach (Match m in Dms.Matches(texto))
            {
                var grados = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                var minutos = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);

                var segundos = 0.0;
                if (m.Groups[3].Success)
                {
                    double.TryParse(m.Groups[3].Value.Replace(',', '.'), NumberStyles.Float,
                                    CultureInfo.InvariantCulture, out segundos);
                }

                var valor = grados + minutos / 60 + segundos / 3600;

                var rumbo = char.ToUpperInvariant(m.Groups[4].Value[0]);
                if (rumbo is 'S' or 'W' or 'O') valor = -valor;

                if (rumbo is 'N' or 'S') lat ??= valor;
                else lng ??= valor;
            }

            if (lat is null || lng is null) return null;
            if (lat is < -90 or > 90 || lng is < -180 or > 180) return null;

            return (lat.Value, lng.Value);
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
