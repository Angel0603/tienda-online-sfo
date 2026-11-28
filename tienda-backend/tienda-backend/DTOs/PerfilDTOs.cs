using System.ComponentModel.DataAnnotations;
using tienda_backend.Models;

namespace tienda_backend.DTOs
{
    // ── Horarios ──────────────────────────────────────────────────────────────

    /// <summary>Un día tal como viaja por la API.</summary>
    public class HorarioDiaDto
    {
        [Range(0, 6)]
        public int Dia { get; set; }

        public bool Abierto { get; set; }

        /// <summary>"HH:mm". Vacío si está cerrado.</summary>
        [MaxLength(5)]
        public string Abre { get; set; } = string.Empty;

        [MaxLength(5)]
        public string Cierra { get; set; } = string.Empty;

        [MaxLength(200)]
        public string Aviso { get; set; } = string.Empty;

        public HorarioDia AModelo() => new()
        {
            Dia = Dia,
            Abierto = Abierto,
            Abre = Abierto ? (Abre ?? string.Empty).Trim() : string.Empty,
            Cierra = Abierto ? (Cierra ?? string.Empty).Trim() : string.Empty,
            Aviso = (Aviso ?? string.Empty).Trim()
        };

        public static HorarioDiaDto De(HorarioDia h) => new()
        {
            Dia = h.Dia,
            Abierto = h.Abierto,
            Abre = h.Abre,
            Cierra = h.Cierra,
            Aviso = h.Aviso
        };
    }

    // ── Locales ───────────────────────────────────────────────────────────────

    public class LocalResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Direccion { get; set; } = string.Empty;
        public string Referencia { get; set; } = string.Empty;
        public string Encargado { get; set; } = string.Empty;
        public string FotoUrl { get; set; } = string.Empty;
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }
        public int Orden { get; set; }
        public bool Activo { get; set; }
        public List<HorarioDiaDto> Horarios { get; set; } = new();

        public static LocalResponse De(LocalVendedor l) => new()
        {
            Id = l.Id,
            Nombre = l.Nombre,
            Direccion = l.Direccion,
            Referencia = l.Referencia,
            Encargado = l.Encargado,
            FotoUrl = l.FotoUrl,
            Latitud = l.Latitud,
            Longitud = l.Longitud,
            Orden = l.Orden,
            Activo = l.Activo,
            Horarios = Models.Horarios.Leer(l.HorariosJson)
                .Select(HorarioDiaDto.De).ToList()
        };
    }

    public class LocalRequest
    {
        [Required(ErrorMessage = "Ponle un nombre al local.")]
        [MaxLength(120)]
        public string Nombre { get; set; } = string.Empty;

        [MaxLength(300)]
        public string Direccion { get; set; } = string.Empty;

        [MaxLength(300)]
        public string Referencia { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Encargado { get; set; } = string.Empty;

        [MaxLength(500)]
        public string FotoUrl { get; set; } = string.Empty;

        /// <summary>
        /// Enlace de Google Maps o Maps de iPhone. El servidor saca de aquí las
        /// coordenadas. Si ya vienen en Latitud y Longitud, se respetan esas y
        /// esto se ignora.
        /// </summary>
        [MaxLength(1000)]
        public string? MapaUrl { get; set; }

        public double? Latitud { get; set; }
        public double? Longitud { get; set; }

        public int Orden { get; set; }
        public bool Activo { get; set; } = true;

        public List<HorarioDiaDto> Horarios { get; set; } = new();
    }

    // ── Perfil del vendedor ───────────────────────────────────────────────────

    /// <summary>Lo que el vendedor ve y edita de su propio perfil.</summary>
    public class PerfilResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Slug { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public int? AnioInicio { get; set; }
        public string LogoUrl { get; set; } = string.Empty;

        /// <summary>
        /// El número del negocio, donde corre el bot. Solo para mostrarlo: no se
        /// edita desde aquí porque cambiarlo implica rehacer la instancia de
        /// WhatsApp, y eso lo hace el administrador.
        /// </summary>
        public string WhatsappNumero { get; set; } = string.Empty;

        /// <summary>
        /// A dónde le llegan al vendedor los avisos de pedidos, si quiere que
        /// sea un teléfono distinto del negocio.
        ///
        /// Vacío significa que no se mandan: el del negocio es donde vive el
        /// bot, y escribirle ahí sería que se mande mensajes a sí mismo.
        /// </summary>
        public string NumeroAviso { get; set; } = string.Empty;

        public bool HaceEntregas { get; set; }
        public string ZonaEntrega { get; set; } = string.Empty;

        /// <summary>Kilómetros máximos de reparto, o null si no puso límite.</summary>
        public int? RadioEntregaKm { get; set; }

        /// <summary>
        /// False cuando hay radio configurado pero ningún local activo con
        /// punto en el mapa: no hay desde dónde medir, así que el límite no se
        /// está aplicando. La pantalla lo dice en lugar de dejar al vendedor
        /// creyendo que está protegido.
        /// </summary>
        public bool RadioAplicable { get; set; }

        public string CostoEntrega { get; set; } = string.Empty;
        public decimal? PedidoMinimo { get; set; }
        public List<HorarioDiaDto> HorariosEntrega { get; set; } = new();

        public bool AceptaEfectivo { get; set; }
        public bool AceptaTransferencia { get; set; }
        public bool AceptaTarjeta { get; set; }

        public List<LocalResponse> Locales { get; set; } = new();

        public bool PerfilCompleto { get; set; }

        /// <summary>
        /// Qué le falta al perfil, en palabras. La pantalla lo muestra como una
        /// lista de pendientes en lugar de dejar al vendedor adivinando.
        /// </summary>
        public List<string> Pendientes { get; set; } = new();

        public static PerfilResponse De(Vendedor v) => new()
        {
            Id = v.Id,
            Nombre = v.Nombre,
            Slug = v.Slug,
            Descripcion = v.Descripcion,
            AnioInicio = v.AnioInicio,
            LogoUrl = v.LogoUrl,
            WhatsappNumero = v.WhatsappNumero ?? string.Empty,
            NumeroAviso = v.NumeroAviso ?? string.Empty,
            HaceEntregas = v.HaceEntregas,
            ZonaEntrega = v.ZonaEntrega,
            RadioEntregaKm = v.RadioEntregaKm,
            RadioAplicable = Models.Geo.CentroReparto(v) != null,
            CostoEntrega = v.CostoEntrega,
            PedidoMinimo = v.PedidoMinimo,
            HorariosEntrega = Models.Horarios.Leer(v.HorariosEntregaJson)
                .Select(HorarioDiaDto.De).ToList(),
            AceptaEfectivo = v.AceptaEfectivo,
            AceptaTransferencia = v.AceptaTransferencia,
            AceptaTarjeta = v.AceptaTarjeta,
            Locales = v.Locales.OrderBy(l => l.Orden)
                .Select(LocalResponse.De).ToList(),
            PerfilCompleto = v.PerfilCompleto,
            Pendientes = Faltantes(v)
        };

        private static List<string> Faltantes(Vendedor v)
        {
            var faltan = new List<string>();

            var conHorario = v.Locales.Any(l => l.Activo && l.TieneHorario);
            var reparteConHorario = v.HaceEntregas &&
                Models.Horarios.Leer(v.HorariosEntregaJson).Any(h => h.Abierto);

            if (!conHorario && !reparteConHorario)
                faltan.Add("Pon el horario de tu local, o el horario en que llevas a domicilio. " +
                           "Sin uno de los dos el bot no puede contestar a qué hora abres.");

            if (string.IsNullOrWhiteSpace(v.Descripcion))
                faltan.Add("Escribe unas líneas sobre tu negocio. Es lo que le da confianza al cliente.");

            if (!v.Locales.Any(l => l.Activo) && !v.HaceEntregas)
                faltan.Add("Agrega un local, o marca que llevas a domicilio.");

            if (v.Locales.Any(l => l.Activo && !l.TieneUbicacion))
                faltan.Add("Alguno de tus locales no tiene punto en el mapa.");

            if (v.RadioEntregaKm > 0 && Models.Geo.CentroReparto(v) == null)
                faltan.Add("Pusiste un radio de entrega, pero ninguno de tus locales tiene " +
                           "punto en el mapa: sin eso no hay desde dónde medir y el límite " +
                           "no se aplica.");

            if (string.IsNullOrWhiteSpace(v.LogoUrl) && !v.Locales.Any(l => !string.IsNullOrWhiteSpace(l.FotoUrl)))
                faltan.Add("Sube una foto o tu logo.");

            if (!v.AceptaEfectivo && !v.AceptaTransferencia && !v.AceptaTarjeta)
                faltan.Add("Indica al menos una forma de pago.");

            return faltan;
        }
    }

    public class GuardarPerfilRequest
    {
        [MaxLength(1000)]
        public string Descripcion { get; set; } = string.Empty;

        [Range(1900, 2100, ErrorMessage = "Revisa el año en que abriste.")]
        public int? AnioInicio { get; set; }

        [MaxLength(500)]
        public string LogoUrl { get; set; } = string.Empty;

        /// <summary>
        /// Teléfono personal para los avisos, o vacío para no recibirlos por
        /// WhatsApp. El servidor guarda solo los diez dígitos.
        /// </summary>
        [MaxLength(25)]
        public string NumeroAviso { get; set; } = string.Empty;

        public bool HaceEntregas { get; set; }

        [MaxLength(300)]
        public string ZonaEntrega { get; set; } = string.Empty;

        /// <summary>
        /// Radio de reparto en kilómetros, o null para no poner límite. El
        /// tope de 500 no es una regla del negocio: es para que un dedazo
        /// («700» por «70») no quede guardado como un número imposible.
        /// </summary>
        [Range(1, 500, ErrorMessage = "El radio de entrega debe estar entre 1 y 500 km.")]
        public int? RadioEntregaKm { get; set; }

        [MaxLength(200)]
        public string CostoEntrega { get; set; } = string.Empty;

        [Range(0, 1_000_000, ErrorMessage = "El pedido mínimo no puede ser negativo.")]
        public decimal? PedidoMinimo { get; set; }

        public List<HorarioDiaDto> HorariosEntrega { get; set; } = new();

        public bool AceptaEfectivo { get; set; }
        public bool AceptaTransferencia { get; set; }
        public bool AceptaTarjeta { get; set; }
    }

    // ── Página pública ────────────────────────────────────────────────────────

    /// <summary>
    /// Lo que ve cualquiera en /vendedor/{slug}. No lleva email, ni número de
    /// aviso, ni nada que no deba salir de la cuenta del vendedor.
    /// </summary>
    public class VendedorPaginaResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string LogoUrl { get; set; } = string.Empty;
        public int? AnioInicio { get; set; }

        /// <summary>"12 años" o null. Calculado aquí para que la página no haga cuentas.</summary>
        public string? Antiguedad { get; set; }

        /// <summary>El de la tienda, con lada, listo para un enlace de wa.me.</summary>
        public string WhatsappNumero { get; set; } = string.Empty;

        public bool HaceEntregas { get; set; }
        public string ZonaEntrega { get; set; } = string.Empty;
        public int? RadioEntregaKm { get; set; }
        public string CostoEntrega { get; set; } = string.Empty;
        public decimal? PedidoMinimo { get; set; }
        public List<HorarioDiaDto> HorariosEntrega { get; set; } = new();

        public List<string> FormasPago { get; set; } = new();
        public List<LocalResponse> Locales { get; set; } = new();

        public int TotalProductos { get; set; }
    }

    // ── Lo que el bot necesita ────────────────────────────────────────────────

    /// <summary>
    /// El perfil como lo consume el bot: todo lo que puede necesitar para
    /// contestar horarios, entregas y formas de pago, en una sola llamada, para
    /// que no tenga que pedir tres cosas por cada pregunta del cliente.
    /// </summary>
    public class PerfilBotResponse
    {
        public Guid VendedorId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Slug { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public int? AnioInicio { get; set; }

        public bool HaceEntregas { get; set; }
        public string ZonaEntrega { get; set; } = string.Empty;
        public int? RadioEntregaKm { get; set; }
        public string CostoEntrega { get; set; } = string.Empty;
        public decimal? PedidoMinimo { get; set; }
        public List<HorarioDiaDto> HorariosEntrega { get; set; } = new();

        public List<string> FormasPago { get; set; } = new();
        public List<LocalResponse> Locales { get; set; } = new();

        /// <summary>
        /// False cuando el perfil no tiene horarios. El bot lo usa para no
        /// inventar una respuesta y mejor pasarle el chat al vendedor.
        /// </summary>
        public bool PerfilCompleto { get; set; }
    }
}
