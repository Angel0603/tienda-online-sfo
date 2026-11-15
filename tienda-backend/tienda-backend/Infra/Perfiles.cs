using tienda_backend.Models;

namespace tienda_backend.Infra
{
    /// <summary>
    /// Cosas que se derivan del perfil y que piden tanto la página pública como
    /// el bot. Viven aquí para que las dos digan exactamente lo mismo.
    /// </summary>
    public static class Perfiles
    {
        /// <summary>Las formas de pago en palabras, para mostrar o para leer en voz alta.</summary>
        public static List<string> FormasPago(Vendedor v)
        {
            var formas = new List<string>();
            if (v.AceptaEfectivo) formas.Add("Efectivo");
            if (v.AceptaTransferencia) formas.Add("Transferencia");
            if (v.AceptaTarjeta) formas.Add("Tarjeta");
            return formas;
        }

        /// <summary>
        /// "12 años" a partir del año de apertura, o null si no lo puso.
        ///
        /// Se calcula aquí y no en la página para que el número no cambie según
        /// el reloj del teléfono de quien la abre.
        /// </summary>
        public static string? Antiguedad(Vendedor v, DateTime? ahora = null)
        {
            if (v.AnioInicio is null) return null;

            var anio = (ahora ?? DateTime.UtcNow).Year;
            var anios = anio - v.AnioInicio.Value;

            if (anios < 0) return null;
            if (anios == 0) return "Recién abierto";
            if (anios == 1) return "1 año";
            return $"{anios} años";
        }
    }
}
