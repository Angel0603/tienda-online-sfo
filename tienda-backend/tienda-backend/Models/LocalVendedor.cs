namespace tienda_backend.Models
{
    /// <summary>
    /// Un local del vendedor. Son varios porque un negocio puede tener más de
    /// una sucursal, cada una con su dirección y su encargado.
    ///
    /// Un vendedor puede no tener ninguno: hay quien solo entrega a domicilio.
    /// </summary>
    public class LocalVendedor
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }

        /// <summary>Cómo lo llama la gente: "Sucursal Centro", "La tienda de la plaza".</summary>
        public string Nombre { get; set; } = string.Empty;

        public string Direccion { get; set; } = string.Empty;

        /// <summary>Cómo llegar, en palabras: "frente a la iglesia", "portón azul".</summary>
        public string Referencia { get; set; } = string.Empty;

        /// <summary>
        /// Coordenadas, extraídas del enlace de Google Maps o Apple Maps que pegue
        /// el vendedor. Se guardan en columnas y no como enlace: así el mapa de la
        /// tienda puede marcar el punto sin depender de que el enlace siga vivo,
        /// y el bot puede armar su propio enlace para el cliente.
        /// </summary>
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }

        /// <summary>Quién atiende ahí. Le da cara al negocio.</summary>
        public string Encargado { get; set; } = string.Empty;

        public string FotoUrl { get; set; } = string.Empty;

        /// <summary>
        /// Los siete días de atención de este local como JSON. Se lee con
        /// Horarios.Leer().
        ///
        /// Vive en el local y no en el vendedor porque cada sucursal puede abrir
        /// distinto, y el bot necesita poder decir "la del centro cierra a las 8,
        /// la de la plaza a las 6".
        /// </summary>
        public string HorariosJson { get; set; } = string.Empty;

        /// <summary>Posición en la lista. El primero es el principal.</summary>
        public int Orden { get; set; }

        /// <summary>Inactivo = no se muestra, pero no se pierde.</summary>
        public bool Activo { get; set; } = true;

        /// <summary>True si tiene punto en el mapa.</summary>
        public bool TieneUbicacion => Latitud.HasValue && Longitud.HasValue;

        /// <summary>True si al menos un día de la semana se atiende aquí.</summary>
        public bool TieneHorario => Horarios.Leer(HorariosJson).Any(h => h.Abierto);

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
    }
}
