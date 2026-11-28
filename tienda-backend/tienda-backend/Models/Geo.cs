namespace tienda_backend.Models
{
    /// <summary>
    /// Distancias sobre el mapa.
    ///
    /// Vive aparte del vendedor porque hacen falta en tres lados que no se
    /// conocen entre sí: al crear el pedido, al cambiar la dirección desde la
    /// consulta pública, y en el perfil para avisarle al vendedor que su radio
    /// no se puede aplicar.
    /// </summary>
    public static class Geo
    {
        private const double RadioTierraKm = 6371.0;

        /// <summary>
        /// Distancia en línea recta entre dos puntos, en kilómetros (haversine).
        ///
        /// No es la distancia por carretera, que siempre es mayor. Para un
        /// límite de reparto sobra: el que está a 85 km en línea recta no está
        /// más cerca por camino, y pedirle una ruta real a un servicio externo
        /// metería una llamada de red —y una cuenta que pagar— en el camino
        /// crítico de cada pedido.
        /// </summary>
        public static double DistanciaKm(double lat1, double lng1, double lat2, double lng2)
        {
            var dLat = Radianes(lat2 - lat1);
            var dLng = Radianes(lng2 - lng1);

            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                  + Math.Cos(Radianes(lat1)) * Math.Cos(Radianes(lat2))
                  * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);

            return RadioTierraKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        private static double Radianes(double grados) => grados * Math.PI / 180.0;

        /// <summary>
        /// Desde dónde se mide el radio: el primer local activo que tenga punto
        /// en el mapa, en el orden en que el vendedor los acomodó.
        ///
        /// Es el local principal, que es de donde sale el repartidor. Null
        /// cuando no hay ninguno con coordenadas; entonces no hay centro y no
        /// se puede aplicar el límite.
        ///
        /// Necesita Locales cargado (Include). Sin el Include se ve vacío y
        /// devuelve null, que es el lado seguro: no bloquea entregas.
        /// </summary>
        public static (double Lat, double Lng)? CentroReparto(Vendedor? vendedor)
        {
            var local = vendedor?.Locales
                .Where(l => l.Activo && l.Latitud != null && l.Longitud != null)
                .OrderBy(l => l.Orden)
                .FirstOrDefault();

            return local == null ? null : (local.Latitud!.Value, local.Longitud!.Value);
        }

        /// <summary>
        /// True si ese punto queda fuera del radio de reparto del vendedor, con
        /// la distancia medida en <paramref name="distanciaKm"/>.
        ///
        /// Devuelve false —o sea, deja pasar— en todos los casos en que no se
        /// puede medir: sin radio configurado, sin punto del cliente (una
        /// dirección escrita no tiene coordenadas) y sin local con ubicación.
        /// Un dato que falta no es motivo para rechazar un pedido; el vendedor
        /// ve la dirección en su panel y decide.
        /// </summary>
        public static bool FueraDeRadio(Vendedor? vendedor, double? lat, double? lng,
                                        out double distanciaKm)
        {
            distanciaKm = 0;

            var radio = vendedor?.RadioEntregaKm;
            if (radio is null or <= 0) return false;
            if (lat is null || lng is null) return false;

            var centro = CentroReparto(vendedor);
            if (centro is null) return false;

            distanciaKm = DistanciaKm(centro.Value.Lat, centro.Value.Lng, lat.Value, lng.Value);

            return distanciaKm > radio.Value;
        }
    }
}
