using System.Text.Json;

namespace tienda_backend.Models
{
    /// <summary>
    /// Lo que distingue a una presentación de las demás: Color = Rojo,
    /// Talla = M, Peso = 500 g, Capacidad = 128 GB.
    ///
    /// El nombre lo escribe el vendedor. No puede ser una lista fija en el
    /// código: "Color" y "Talla" no le sirven a quien vende carnes frías, que
    /// necesita "Peso", ni a quien vende celulares, que necesita "Capacidad".
    /// </summary>
    public class AtributoProducto
    {
        public string Nombre { get; set; } = string.Empty;
        public string Valor { get; set; } = string.Empty;
    }

    /// <summary>
    /// Lee y escribe los atributos de un producto, que se guardan como JSON.
    ///
    /// Van en una columna y no en una tabla porque siempre se leen y escriben
    /// junto con el producto, y nunca se consultan por separado. Si algún día
    /// hace falta filtrar el catálogo por color, habrá que moverlos a su propia
    /// tabla: eso es lo que esta decisión está dejando para después.
    /// </summary>
    public static class Atributos
    {
        private static readonly JsonSerializerOptions Opciones = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        /// <summary>Los atributos del JSON, o una lista vacía si viene mal.</summary>
        public static List<AtributoProducto> Leer(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<AtributoProducto>();

            try
            {
                var leidos = JsonSerializer.Deserialize<List<AtributoProducto>>(json, Opciones);
                if (leidos is null) return new List<AtributoProducto>();

                // Un atributo sin nombre o sin valor no dice nada y ensuciaría
                // el selector de la página de detalle
                return leidos
                    .Where(a => !string.IsNullOrWhiteSpace(a.Nombre)
                             && !string.IsNullOrWhiteSpace(a.Valor))
                    .Select(a => new AtributoProducto
                    {
                        Nombre = a.Nombre.Trim(),
                        Valor = a.Valor.Trim()
                    })
                    .ToList();
            }
            catch (JsonException)
            {
                // Un JSON corrupto no debe tumbar el catálogo
                return new List<AtributoProducto>();
            }
        }

        public static string Escribir(IEnumerable<AtributoProducto>? atributos)
        {
            var limpios = (atributos ?? Enumerable.Empty<AtributoProducto>())
                .Where(a => !string.IsNullOrWhiteSpace(a.Nombre)
                         && !string.IsNullOrWhiteSpace(a.Valor))
                .Select(a => new AtributoProducto
                {
                    Nombre = a.Nombre.Trim(),
                    Valor = a.Valor.Trim()
                })
                .ToList();

            return limpios.Count == 0 ? string.Empty : JsonSerializer.Serialize(limpios, Opciones);
        }

        /// <summary>
        /// El nombre completo de una presentación: "Audífonos TWS — Rojo".
        ///
        /// Se arma al guardar y se queda en Producto.Nombre, para que el
        /// carrito, el pedido, el panel y el mensaje de WhatsApp digan el color
        /// sin que ninguno tenga que saber que existen los grupos.
        /// </summary>
        public static string NombreDePresentacion(string? nombreGrupo, string? atributosJson)
        {
            var baseNombre = (nombreGrupo ?? string.Empty).Trim();
            var variante = Resumen(atributosJson);

            if (string.IsNullOrEmpty(baseNombre)) return variante;
            if (string.IsNullOrEmpty(variante)) return baseNombre;

            return $"{baseNombre} — {variante}";
        }

        /// <summary>
        /// "Rojo · M" — los valores en un renglón, para nombrar una presentación
        /// en el carrito, en el pedido o en el mensaje de WhatsApp.
        /// </summary>
        public static string Resumen(string? json)
        {
            var atributos = Leer(json);
            return atributos.Count == 0
                ? string.Empty
                : string.Join(" · ", atributos.Select(a => a.Valor));
        }
    }
}
