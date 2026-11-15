namespace tienda_backend.Infra
{
    /// <summary>
    /// Saca el identificador de una imagen de Cloudinary a partir de su URL.
    ///
    /// Es la misma regla que aplica el frontend en cloudinary.service.ts. Están
    /// en dos lados porque los dos la necesitan y no comparten código; si algún
    /// día cambia el formato de las URLs, hay que tocar ambos.
    /// </summary>
    public static class CloudinaryIds
    {
        private const string Marca = "/upload/";

        /// <summary>Prefijos de los parámetros de transformación de Cloudinary.</summary>
        private static readonly string[] PrefijosTransformacion =
        {
            "a_", "ar_", "b_", "bo_", "c_", "co_", "d_", "dpr_", "e_", "f_", "fl_",
            "g_", "h_", "l_", "o_", "q_", "r_", "t_", "u_", "w_", "x_", "y_", "z_"
        };

        /// <summary>
        /// El public_id, o cadena vacía si no se puede averiguar.
        ///
        /// Vacío para una URL que no es de Cloudinary o que viene rara. Quien
        /// borre debe tratarlo como "no borrar": una imagen huérfana cuesta
        /// unos kilobytes, borrar la equivocada no se deshace.
        /// </summary>
        public static string PublicIdDe(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return string.Empty;

            var limpia = url.Trim();

            var corte = limpia.IndexOf(Marca, StringComparison.Ordinal);
            if (corte < 0) return string.Empty;

            var resto = limpia[(corte + Marca.Length)..];
            if (string.IsNullOrWhiteSpace(resto)) return string.Empty;

            // Se quita lo que venga después de ? o #, por si la URL trae añadidos
            var interrogacion = resto.IndexOfAny(new[] { '?', '#' });
            if (interrogacion >= 0) resto = resto[..interrogacion];

            var segmentos = new List<string>(resto.Split('/'));

            // Por delante se descartan transformaciones y versión; lo que queda
            // es la carpeta y el nombre del archivo
            while (segmentos.Count > 1 && EsDescartable(segmentos[0]))
                segmentos.RemoveAt(0);

            var ruta = string.Join('/', segmentos);
            if (string.IsNullOrWhiteSpace(ruta)) return string.Empty;

            // El public_id incluye la carpeta, pero no la extensión
            var punto = ruta.LastIndexOf('.');
            if (punto > 0) ruta = ruta[..punto];

            return ruta;
        }

        private static bool EsDescartable(string segmento)
        {
            if (string.IsNullOrEmpty(segmento)) return false;

            // Versión: v seguido de dígitos
            if (segmento.Length > 1 && segmento[0] == 'v'
                && segmento.Skip(1).All(char.IsDigit))
                return true;

            // Transformación: parámetros separados por coma, cada uno con su
            // prefijo. Se exigen TODOS para no confundirla con una carpeta que
            // lleve coma en el nombre.
            var parametros = segmento.Split(',');
            return parametros.All(p =>
                PrefijosTransformacion.Any(prefijo =>
                    p.StartsWith(prefijo, StringComparison.Ordinal)));
        }
    }
}
