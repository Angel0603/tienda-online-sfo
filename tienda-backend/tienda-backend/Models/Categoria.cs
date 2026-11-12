namespace tienda_backend.Models
{
    public class Categoria
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public bool Activa { get; set; } = true;

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
        public ICollection<ProductoCategoria> ProductoCategorias { get; set; } = new List<ProductoCategoria>();
    }

    public class ProductoCategoria
    {
        public Guid ProductoId { get; set; }
        public Guid CategoriaId { get; set; }

        // Navegación
        public Producto Producto { get; set; } = null!;
        public Categoria Categoria { get; set; } = null!;
    }
}