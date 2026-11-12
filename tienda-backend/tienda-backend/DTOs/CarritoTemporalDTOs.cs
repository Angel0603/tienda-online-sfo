namespace tienda_backend.DTOs
{
    public class GuardarCarritoRequest
    {
        public Guid VendedorId { get; set; }
        public decimal Total { get; set; }
        public List<ItemCarritoTemporal> Items { get; set; } = new();
    }

    public class ItemCarritoTemporal
    {
        public Guid ProductoId { get; set; }
        public int Cantidad { get; set; }
        public decimal Precio { get; set; }
        public string Nombre { get; set; } = string.Empty;
    }

    public class GuardarCarritoResponse
    {
        public string Codigo { get; set; } = string.Empty;
    }

    public class CarritoTemporalResponse
    {
        public string Codigo { get; set; } = string.Empty;
        public Guid VendedorId { get; set; }
        public decimal Total { get; set; }
        public List<ItemCarritoTemporal> Items { get; set; } = new();
    }
}