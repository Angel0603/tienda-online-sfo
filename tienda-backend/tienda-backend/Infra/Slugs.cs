using System.Globalization;
using System.Text;

namespace tienda_backend.Infra
{
    /// <summary>
    /// Convierte un nombre en algo que se puede poner en una URL.
    /// </summary>
    public static class Slugs
    {
        /// <summary>
        /// "Abarrotes Lupita" → "abarrotes-lupita".
        ///
        /// Quita acentos en lugar de borrar las letras acentuadas, para que
        /// "Peluquería Ramírez" no quede como "peluquera-ramrez".
        /// </summary>
        public static string Generar(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return string.Empty;

            // FormD separa la letra de su acento; se descartan los acentos
            var descompuesto = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);

            var sb = new StringBuilder(descompuesto.Length);
            foreach (var c in descompuesto)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;

                if (char.IsLetterOrDigit(c))
                    sb.Append(c);
                else if (c == ' ' || c == '-' || c == '_' || c == '.')
                    sb.Append('-');
                // cualquier otra cosa se descarta
            }

            var slug = sb.ToString();

            // Guiones repetidos o en los extremos se ven mal en una URL
            while (slug.Contains("--")) slug = slug.Replace("--", "-");
            slug = slug.Trim('-');

            return slug.Length > 70 ? slug[..70].Trim('-') : slug;
        }

        /// <summary>
        /// El slug del nombre, y si ya está ocupado, el mismo con un número.
        /// <paramref name="existe"/> decide si un candidato está tomado.
        /// </summary>
        public static string GenerarUnico(string texto, Func<string, bool> existe)
        {
            var baseSlug = Generar(texto);
            if (string.IsNullOrEmpty(baseSlug)) baseSlug = "vendedor";

            if (!existe(baseSlug)) return baseSlug;

            for (var i = 2; i < 1000; i++)
            {
                var intento = $"{baseSlug}-{i}";
                if (!existe(intento)) return intento;
            }

            // Prácticamente imposible, pero no se devuelve algo que choque
            return $"{baseSlug}-{Guid.NewGuid():N}"[..70];
        }
    }
}
