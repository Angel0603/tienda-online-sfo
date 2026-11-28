namespace tienda_backend.Models
{
    public class Vendedor
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;

        /// <summary>Número de WhatsApp del negocio, 10 dígitos. Es el que ve el cliente
        /// en la tienda y el que está vinculado a la instancia de Evolution: desde ahí
        /// contesta el bot.</summary>
        public string WhatsappNumero { get; set; } = string.Empty;

        /// <summary>
        /// Número personal al que el bot manda el resumen cuando un chat pasa al
        /// vendedor. Opcional: si está vacío, el vendedor atiende desde el mismo
        /// WhatsApp del negocio y no hace falta avisarle a otro lado, porque la
        /// conversación con el cliente ya está en su teléfono.
        /// </summary>
        public string? NumeroAviso { get; set; }

        /// <summary>Nombre de la instancia de Evolution de este vendedor
        /// (p. ej. "tienda-local"). Único. Es lo que llega en data.instance del webhook.</summary>
        public string? EvolutionInstance { get; set; }

        public RolUsuario Rol { get; set; } = RolUsuario.Vendedor;

        /// <summary>Inactivo = no aparece en la tienda y el bot no atiende su instancia.</summary>
        public bool Activo { get; set; } = true;

        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

        // ── Perfil público ────────────────────────────────────────────────────

        /// <summary>
        /// Identificador legible para la URL de su página: "abarrotes-lupita".
        /// Único. Se genera del nombre y el vendedor no lo cambia, para no romper
        /// enlaces que ya se hayan compartido.
        /// </summary>
        public string? Slug { get; set; }

        /// <summary>El negocio en palabras del vendedor. Es lo que da confianza.</summary>
        public string Descripcion { get; set; } = string.Empty;

        /// <summary>Año en que abrió. Null si no lo quiso poner.</summary>
        public int? AnioInicio { get; set; }

        /// <summary>Logo o foto del negocio, en Cloudinary.</summary>
        public string LogoUrl { get; set; } = string.Empty;

        // ── Entregas a domicilio ──────────────────────────────────────────────

        public bool HaceEntregas { get; set; } = false;

        /// <summary>Hasta dónde llega: "todo el municipio", "centro y colonias cercanas".</summary>
        public string ZonaEntrega { get; set; } = string.Empty;

        /// <summary>
        /// Distancia máxima de reparto en kilómetros, medida en línea recta
        /// desde el local principal. Null = sin límite.
        ///
        /// Es el hermano comprobable de ZonaEntrega: "todo el municipio" le
        /// sirve al cliente que lee la página, pero no hay forma de contrastarlo
        /// con un punto del mapa, y el vendedor se enteraba de que el pedido
        /// estaba a 85 km cuando ya lo tenía confirmado. El número vive aquí y
        /// no en la configuración del bot porque cada vendedor llega hasta donde
        /// llega: uno reparte en todo el municipio y otro solo en el centro.
        /// </summary>
        public int? RadioEntregaKm { get; set; }

        /// <summary>
        /// Texto y no un número: lo más común es "depende de la zona" o "gratis
        /// arriba de $300", y un decimal obligaría a mentir.
        /// </summary>
        public string CostoEntrega { get; set; } = string.Empty;

        /// <summary>
        /// Los siete días de reparto como JSON, en el mismo formato que el horario
        /// de un local. Se lee con Horarios.Leer().
        ///
        /// Es aparte del horario del local porque son dos cosas distintas: hay
        /// quien abre a las 8 pero solo reparte por la tarde, y quien reparte
        /// todo el día sin tener local. El aviso de cada día sirve para lo de
        /// siempre: "hoy no hay reparto", "solo entregas en el centro".
        /// </summary>
        public string HorariosEntregaJson { get; set; } = string.Empty;

        /// <summary>Monto mínimo para entregar a domicilio. Null = no hay mínimo.</summary>
        public decimal? PedidoMinimo { get; set; }

        // ── Formas de pago ────────────────────────────────────────────────────

        public bool AceptaEfectivo { get; set; } = true;
        public bool AceptaTransferencia { get; set; } = false;
        public bool AceptaTarjeta { get; set; } = false;

        // ── Calculadas ────────────────────────────────────────────────────────

        /// <summary>
        /// A dónde mandar el aviso de traspaso, o null si no hay que mandarlo.
        ///
        /// Es null cuando no hay número de aviso, o cuando es el mismo del negocio:
        /// en ese caso el bot se estaría mandando el mensaje a sí mismo, y además
        /// sería inútil, porque el chat del cliente ya está en ese teléfono.
        /// </summary>
        public string? NumeroAvisoEfectivo =>
            !string.IsNullOrWhiteSpace(NumeroAviso) && NumeroAviso != WhatsappNumero
                ? NumeroAviso
                : null;

        /// <summary>
        /// True cuando el perfil tiene lo mínimo para que el bot conteste bien:
        /// algún local con horario, o reparto con horario. Sin una de las dos, el
        /// bot no sabría qué responder a "¿a qué hora abren?".
        ///
        /// Necesita que Locales venga cargado (Include). Si no, los locales se
        /// ven vacíos y solo cuenta el reparto.
        /// </summary>
        public bool PerfilCompleto =>
            Locales.Any(l => l.Activo && Horarios.Leer(l.HorariosJson).Any(h => h.Abierto))
            || (HaceEntregas && Horarios.Leer(HorariosEntregaJson).Any(h => h.Abierto));

        // Navegación
        public ICollection<Producto> Productos { get; set; } = new List<Producto>();
        public ICollection<Pedido> Pedidos { get; set; } = new List<Pedido>();
        public ICollection<LocalVendedor> Locales { get; set; } = new List<LocalVendedor>();
    }
}
