namespace tienda_backend.Models
{
    public enum TipoPrecio
    {
        Menudeo,
        Mayoreo
    }

    public class ItemPedido
    {
        public Guid Id { get; set; }
        public Guid PedidoId { get; set; }
        public Guid ProductoId { get; set; }
        public int Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public TipoPrecio TipoPrecio { get; set; } = TipoPrecio.Menudeo;

        // Navegación
        public Pedido Pedido { get; set; } = null!;
        public Producto Producto { get; set; } = null!;
    }
}