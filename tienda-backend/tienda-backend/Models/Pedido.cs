namespace tienda_backend.Models
{
    public enum EstadoPedido
    {
        Pendiente,
        Confirmado,
        EnCamino,
        Entregado,
        Cancelado
    }

    public class Pedido
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }
        public Guid ClienteId { get; set; }
        public Guid? OpcionEntregaId { get; set; }
        public string? FechaRecogida { get; set; } // solo si se elige recoger en tienda
        public OpcionEntrega? OpcionEntrega { get; set; }
        public EstadoPedido Estado { get; set; } = EstadoPedido.Pendiente;
        public string DireccionEntrega { get; set; } = string.Empty;
        /// <summary>
        /// Cómo encontrar el domicilio: "casa azul con portón negro", "frente
        /// al Oxxo". Null cuando no aplica o el cliente no dio ninguna.
        ///
        /// Va aparte de DireccionEntrega porque se reutiliza: al siguiente
        /// pedido el bot ofrece las dos y el cliente no vuelve a escribirlas.
        /// </summary>
        public string? Referencia { get; set; }

        /// <summary>
        /// El punto exacto de la entrega, cuando el cliente lo compartió.
        ///
        /// Se guardan en columnas y no dentro del texto de la dirección: así el
        /// panel sabe si hay punto sin tener que buscarle un enlace adentro, y
        /// el texto puede volver a ser legible. Null en los pedidos donde el
        /// cliente escribió su dirección en palabras.
        /// </summary>
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }

        public string? NumeroAlterno { get; set; } // teléfono alterno (10 dígitos), opcional
        public decimal Total { get; set; }
        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
        public DateTime ActualizadoEn { get; set; } = DateTime.UtcNow;
        public int NumeroPedido { get; set; }

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
        public Cliente Cliente { get; set; } = null!;
        public ICollection<ItemPedido> Items { get; set; } = new List<ItemPedido>();
        public ICollection<AvisoPedido> Avisos { get; set; } = new List<AvisoPedido>();
    }
}