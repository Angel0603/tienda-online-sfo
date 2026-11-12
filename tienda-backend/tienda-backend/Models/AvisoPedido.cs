namespace tienda_backend.Models
{
    public class AvisoPedido
    {
        public Guid Id { get; set; }
        public Guid PedidoId { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public bool EnviadoWhatsapp { get; set; }
        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

        public Pedido Pedido { get; set; } = null!;
    }
}