namespace tienda_backend.Models
{
    public class Producto
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string ImagenUrl { get; set; } = string.Empty;
        public decimal PrecioMenudeo { get; set; }
        public decimal PrecioMayoreo { get; set; }
        public int CantidadMayoreo { get; set; }
        public bool Disponible { get; set; } = true;

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
        public ICollection<ItemPedido> ItemsPedido { get; set; } = new List<ItemPedido>();
        public ICollection<ProductoCategoria> ProductoCategorias { get; set; } = new List<ProductoCategoria>();
    }
}