using System.Globalization;
using System.Text;

namespace tienda_backend.Infra
{
    /// <summary>
    /// Lo que hace falta para buscar productos como escribe la gente.
    ///
    /// Nadie teclea "Audífonos" con acento en el buscador, ni respeta
    /// mayúsculas. Por eso cada producto guarda una versión normalizada de su
    /// nombre y las búsquedas se comparan contra esa.
    /// </summary>
    public static class Buscador
    {
        /// <summary>
        /// "Audífonos 1Hora AUT216" → "audifonos 1hora aut216".
        ///
        /// Minúsculas, sin acentos y con los espacios colapsados. La ñ se
        /// conserva: en español distingue palabras ("año" y "ano"), y quien
        /// busca "piñata" la escribe con ñ.
        /// </summary>
        public static string Normalizar(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return string.Empty;

            var descompuesto = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(descompuesto.Length);

            foreach (var c in descompuesto)
            {
                // Se descartan los acentos ya separados de su letra
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;

                sb.Append(c);
            }

            var limpio = sb.ToString().Normalize(NormalizationForm.FormC);

            // Varios espacios seguidos cuentan como uno
            return string.Join(' ', limpio.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>
        /// Distancia de edición: cuántos cambios de una letra separan dos
        /// palabras. "bosina" y "bocina" están a 1.
        ///
        /// Se usa para el "quizás quisiste decir", y corta en cuanto se pasa
        /// del máximo aceptable: comparar hasta el final una palabra que ya no
        /// se parece es trabajo tirado.
        /// </summary>
        public static int Distancia(string a, string b, int maximo = int.MaxValue)
        {
            if (a == b) return 0;
            if (a.Length == 0) return b.Length;
            if (b.Length == 0) return a.Length;

            if (Math.Abs(a.Length - b.Length) > maximo) return maximo + 1;

            var anterior = new int[b.Length + 1];
            var actual = new int[b.Length + 1];

            for (var j = 0; j <= b.Length; j++) anterior[j] = j;

            for (var i = 1; i <= a.Length; i++)
            {
                actual[0] = i;
                var mejorDeLaFila = actual[0];

                for (var j = 1; j <= b.Length; j++)
                {
                    var costo = a[i - 1] == b[j - 1] ? 0 : 1;

                    actual[j] = Math.Min(
                        Math.Min(actual[j - 1] + 1, anterior[j] + 1),
                        anterior[j - 1] + costo);

                    if (actual[j] < mejorDeLaFila) mejorDeLaFila = actual[j];
                }

                // Ninguna celda de esta fila baja del máximo: ya no puede mejorar
                if (mejorDeLaFila > maximo) return maximo + 1;

                (anterior, actual) = (actual, anterior);
            }

            return anterior[b.Length];
        }

        /// <summary>
        /// Cuántos cambios se toleran según el largo de la palabra.
        ///
        /// Dos letras de diferencia en "bocina" es una errata; en "pc" son dos
        /// palabras distintas. Sin esta escala, el buscador sugeriría cualquier
        /// cosa ante una búsqueda corta.
        /// </summary>
        public static int ToleranciaPara(string palabra) => palabra.Length switch
        {
            <= 3 => 0,
            <= 5 => 1,
            <= 8 => 2,
            _ => 3
        };

        /// <summary>
        /// La palabra del catálogo más parecida a la escrita, o null si
        /// ninguna se parece lo suficiente.
        /// </summary>
        public static string? MasParecida(string palabra, IEnumerable<string> candidatas)
        {
            var tolerancia = ToleranciaPara(palabra);
            if (tolerancia == 0) return null;

            string? mejor = null;
            var mejorDistancia = int.MaxValue;

            foreach (var candidata in candidatas)
            {
                if (candidata == palabra) return null;   // está bien escrita

                var d = Distancia(palabra, candidata, tolerancia);
                if (d <= tolerancia && d < mejorDistancia)
                {
                    mejor = candidata;
                    mejorDistancia = d;

                    if (d == 1) break;   // no va a haber nada mejor
                }
            }

            return mejor;
        }

        /// <summary>
        /// Palabras que no dicen nada sobre qué se busca.
        ///
        /// Exigirlas sería absurdo —"martillo con mango de metal" no encontraría
        /// "Martillo de metal" por culpa de "con"— y puntuarlas, peor: harían
        /// ganar a cualquier producto cuya descripción lleve "de".
        /// </summary>
        private static readonly HashSet<string> Vacias = new()
        {
            "de", "del", "la", "el", "los", "las", "un", "una", "unos", "unas",
            "con", "sin", "para", "por", "y", "o", "en", "al", "a", "que",
            "mi", "su", "lo", "es"
        };

        /// <summary>Las palabras que de verdad dicen qué se busca.</summary>
        public static List<string> Palabras(string? texto) =>
            Normalizar(texto)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(p => p.Length >= 2 && !Vacias.Contains(p))
                .ToList();

        /// <summary>
        /// Qué tanto se parece un producto a lo que se buscó. 0 = nada.
        ///
        /// Se puntúa en vez de exigir todas las palabras, porque la gente
        /// escribe como habla: "martillo con mango de metal" debe encontrar
        /// "Martillo de metal 16oz" aunque no diga "mango". Exigiéndolas todas,
        /// una palabra de más deja la pantalla vacía y el cliente se va.
        ///
        /// Cuenta más la palabra que empieza igual que la que solo aparece
        /// dentro, y se acepta una errata por palabra.
        /// </summary>
        public static int Puntuar(string? nombreBusqueda, IReadOnlyList<string> palabras)
        {
            if (string.IsNullOrWhiteSpace(nombreBusqueda) || palabras.Count == 0) return 0;

            var delProducto = nombreBusqueda
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            var puntos = 0;

            foreach (var palabra in palabras)
            {
                var mejor = 0;

                foreach (var suya in delProducto)
                {
                    if (suya == palabra) { mejor = 4; break; }

                    // "marti" encuentra "martillo": así sirve mientras se escribe
                    if (suya.StartsWith(palabra, StringComparison.Ordinal)) { mejor = Math.Max(mejor, 3); continue; }

                    if (suya.Contains(palabra, StringComparison.Ordinal)) { mejor = Math.Max(mejor, 2); continue; }

                    var tolerancia = ToleranciaPara(palabra);
                    if (tolerancia > 0 && Distancia(palabra, suya, tolerancia) <= tolerancia)
                        mejor = Math.Max(mejor, 1);
                }

                puntos += mejor;
            }

            return puntos;
        }
    }
}
