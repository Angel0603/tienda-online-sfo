using System.ComponentModel.DataAnnotations;

namespace tienda_backend.DTOs
{
    // ── Público (la tienda) ───────────────────────────────────────────────────

    /// <summary>Lo que la tienda necesita para pintar el botón de WhatsApp de cada vendedor.</summary>
    public class VendedorPublicoResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string WhatsappNumero { get; set; } = string.Empty;

        /// <summary>Si lleva pedidos a domicilio. Sin esto, el mínimo no significa nada.</summary>
        public bool HaceEntregas { get; set; }

        /// <summary>
        /// Monto mínimo para que lleve el pedido a domicilio, o null si no tiene.
        ///
        /// Viaja en la lista pública para que la tienda pueda decirle al
        /// cliente cuánto le falta mientras compra, y no cuando ya está
        /// cerrando el pedido por WhatsApp. Enterarse tarde de un mínimo es de
        /// las cosas que hacen abandonar un carrito.
        /// </summary>
        public decimal? PedidoMinimo { get; set; }
    }

    // ── Bot ───────────────────────────────────────────────────────────────────

    /// <summary>Lo que el bot resuelve a partir de la instancia que viene en el webhook.</summary>
    public class VendedorPorInstanciaResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Instancia { get; set; } = string.Empty;

        /// <summary>
        /// Número al que mandar el aviso de traspaso, ya resuelto. Viene vacío
        /// cuando no hay que avisar a nadie: el vendedor atiende desde el mismo
        /// WhatsApp del negocio y el chat del cliente ya está en su teléfono.
        /// </summary>
        public string NumeroAviso { get; set; } = string.Empty;

        public bool Activo { get; set; }
    }

    // ── Administración ────────────────────────────────────────────────────────

    public class VendedorAdminResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string WhatsappNumero { get; set; } = string.Empty;
        /// <summary>Vacío si el vendedor atiende desde el mismo WhatsApp del negocio.</summary>
        public string NumeroAviso { get; set; } = string.Empty;
        public string? EvolutionInstance { get; set; }
        public string Rol { get; set; } = string.Empty;
        public bool Activo { get; set; }
        public DateTime CreadoEn { get; set; }
        /// <summary>Estado en Evolution: open, connecting, close, desconocido o sin-instancia.</summary>
        public string EstadoWhatsapp { get; set; } = "desconocido";
    }

    public class CrearVendedorRequest
    {
        [Required, MaxLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [Required, EmailAddress, MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required, MinLength(8), MaxLength(100)]
        public string Password { get; set; } = string.Empty;

        /// <summary>WhatsApp del negocio. Se acepta con espacios o guiones y se guardan 10 dígitos.</summary>
        [Required]
        public string WhatsappNumero { get; set; } = string.Empty;

        /// <summary>
        /// Número personal para los avisos de traspaso. Opcional: déjalo vacío si
        /// el vendedor va a atender desde el mismo WhatsApp del negocio.
        /// </summary>
        public string? NumeroAviso { get; set; }

        /// <summary>Nombre de la instancia de Evolution. Si viene vacío se genera del nombre.</summary>
        [MaxLength(60)]
        public string? EvolutionInstance { get; set; }

        /// <summary>Marcar solo si esta cuenta también va a administrar.</summary>
        public bool EsAdmin { get; set; } = false;
    }

    public class ActualizarVendedorRequest
    {
        [Required, MaxLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [Required]
        public string WhatsappNumero { get; set; } = string.Empty;

        /// <summary>Vacío para quitar el aviso y atender desde el WhatsApp del negocio.</summary>
        public string? NumeroAviso { get; set; }
    }

    public class CambiarActivoRequest
    {
        public bool Activo { get; set; }
    }

    public class QrResponse
    {
        /// <summary>Imagen del QR en base64 (data:image/png;base64,...). Null si ya está conectado.</summary>
        public string? Qr { get; set; }
        public string Estado { get; set; } = "desconocido";
    }
}
