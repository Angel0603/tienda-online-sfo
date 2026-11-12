namespace tienda_backend.DTOs
{
    public class PedidoResponse
    {
        public Guid Id { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteTelefono { get; set; } = string.Empty;
        public Guid? OpcionEntregaId { get; set; }
        public string? NombreOpcionEntrega { get; set; }
        public string? FechaRecogida { get; set; }
        public string DireccionEntrega { get; set; } = string.Empty;
        public string Estado { get; set; } = string.Empty;
        public decimal Total { get; set; }
        public DateTime CreadoEn { get; set; }
        public List<ItemPedidoResponse> Items { get; set; } = new();
        public int NumeroPedido { get; set; }
        public string? NumeroAlterno { get; set; }
        public List<AvisoResponse> Avisos { get; set; } = new();
    }

    public class ItemPedidoResponse
    {
        public Guid Id { get; set; }
        public Guid ProductoId { get; set; }
        public string NombreProducto { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public string TipoPrecio { get; set; } = string.Empty;
    }

    public class CrearPedidoRequest
    {
        public string ClienteTelefono { get; set; } = string.Empty;
        public string ClienteNombre { get; set; } = string.Empty;
        public Guid? OpcionEntregaId { get; set; }
        public string? FechaRecogida { get; set; }
        public string DireccionEntrega { get; set; } = string.Empty;
        public string? NumeroAlterno { get; set; }
        public Guid VendedorId { get; set; }
        public List<ItemPedidoRequest> Items { get; set; } = new();
    }

    public class ItemPedidoRequest
    {
        public Guid ProductoId { get; set; }
        public int Cantidad { get; set; }
    }

    public class ActualizarEstadoRequest
    {
        public string Estado { get; set; } = string.Empty;
    }

    public class CrearAvisoRequest
    {
        public string Mensaje { get; set; } = string.Empty;
    }

    public class AvisoResponse
    {
        public Guid Id { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public bool EnviadoWhatsapp { get; set; }
        public DateTime CreadoEn { get; set; }
    }
}