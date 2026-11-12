namespace tienda_backend.DTOs
{
    public class ProductoResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string ImagenUrl { get; set; } = string.Empty;
        public decimal PrecioMenudeo { get; set; }
        public decimal PrecioMayoreo { get; set; }
        public int CantidadMayoreo { get; set; }
        public bool Disponible { get; set; }
        public Guid VendedorId { get; set; }
        public List<CategoriaResponse> Categorias { get; set; } = new();
    }

    public class ProductoRequest
    {
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string ImagenUrl { get; set; } = string.Empty;
        public decimal PrecioMenudeo { get; set; }
        public decimal PrecioMayoreo { get; set; }
        public int CantidadMayoreo { get; set; }
        public bool Disponible { get; set; } = true;
        public List<Guid> CategoriaIds { get; set; } = new();
    }
}