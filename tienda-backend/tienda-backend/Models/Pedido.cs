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