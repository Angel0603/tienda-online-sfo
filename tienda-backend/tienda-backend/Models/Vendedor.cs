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

        // Navegación
        public ICollection<Producto> Productos { get; set; } = new List<Producto>();
        public ICollection<Pedido> Pedidos { get; set; } = new List<Pedido>();
    }
}
