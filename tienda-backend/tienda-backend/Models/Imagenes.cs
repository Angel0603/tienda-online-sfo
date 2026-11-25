using System.Text.Json;

namespace tienda_backend.Models
{
    /// <summary>
    /// Lee y escribe la galería de fotos de un producto, que se guarda como JSON.
    ///
    /// Va en una columna y no en una tabla porque las fotos siempre se leen y
    /// escriben junto con el producto, nunca por separado, y no hay nada que
    /// consultar sobre ellas. Es la misma decisión que con los horarios y los
    /// atributos.
    ///
    /// La primera de la lista es la principal, y es la que se copia a
    /// Producto.ImagenUrl: el catálogo, el carrito y el bot siguen usando ese
    /// campo sin enterarse de que ahora hay más.
    /// </summary>
    public static class Imagenes
    {
        /// <summary>Tope por presentación. Más que esto nadie las mira, y pesan.</summary>
        public const int Maximo = 6;

        /// <summary>
        /// Las fotos guardadas, o la principal sola si no hay galería.
        ///
        /// El respaldo importa: los productos creados antes de esto tienen
        /// ImagenUrl y ningún JSON, y deben seguir mostrando su foto.
        /// </summary>
        public static List<string> Leer(string? json, string? principal = null)
        {
            var lista = new List<string>();

            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    lista = JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
                }
                catch (JsonException)
                {
                    // Un JSON corrupto no debe dejar al producto sin foto
                    lista = new List<string>();
                }
            }

            lista = lista
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => u.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(Maximo)
                .ToList();

            if (lista.Count == 0 && !string.IsNullOrWhiteSpace(principal))
                lista.Add(principal.Trim());

            return lista;
        }

        /// <summary>
        /// Deja la galería lista para guardar: sin vacíos, sin repetidas y con
        /// la principal al frente.
        /// </summary>
        public static List<string> Normalizar(IEnumerable<string>? urls, string? principal = null)
        {
            var lista = (urls ?? Enumerable.Empty<string>())
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => u.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(Maximo)
                .ToList();

            if (!string.IsNullOrWhiteSpace(principal))
            {
                var p = principal.Trim();

                // Si la principal venía en otra posición, se mueve al frente en
                // vez de duplicarla
                lista.RemoveAll(u => string.Equals(u, p, StringComparison.OrdinalIgnoreCase));
                lista.Insert(0, p);

                if (lista.Count > Maximo) lista = lista.Take(Maximo).ToList();
            }

            return lista;
        }

        public static string Escribir(IEnumerable<string>? urls, string? principal = null)
        {
            var lista = Normalizar(urls, principal);
            return lista.Count == 0 ? string.Empty : JsonSerializer.Serialize(lista);
        }
    }
}
