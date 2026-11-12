namespace tienda_backend.DTOs
{
    // ── Carrito agrupado por vendedor ─────────────────────────────────────────
    //
    // Un carrito de la web puede tener productos de varios vendedores. Cada grupo
    // se convierte en un pedido aparte, que el cliente cierra en el chat de ese
    // vendedor usando el mismo código.

    /// <summary>Un producto del carrito, con los datos tomados de la tabla de productos.</summary>
    public class ItemCarritoResponse
    {
        public Guid ProductoId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        /// <summary>Precio unitario que aplica según la cantidad (menudeo o mayoreo).</summary>
        public decimal Precio { get; set; }
        public bool Disponible { get; set; }
    }

    /// <summary>Resumen de un vendedor al que el cliente todavía tiene que escribirle.</summary>
    public class OtroVendedorResponse
    {
        public Guid VendedorId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string WhatsappNumero { get; set; } = string.Empty;
        public int CantidadProductos { get; set; }
        /// <summary>true si a ese vendedor ya se le hizo el pedido con este código.</summary>
        public bool YaUsado { get; set; }
    }

    /// <summary>La parte del carrito que le toca a un vendedor. Es lo que pide el bot.</summary>
    public class CarritoVendedorResponse
    {
        public string Codigo { get; set; } = string.Empty;
        public Guid VendedorId { get; set; }
        public string VendedorNombre { get; set; } = string.Empty;
        /// <summary>Total de ESTE grupo, no del carrito completo.</summary>
        public decimal Total { get; set; }
        /// <summary>true si este vendedor ya recibió el pedido de este código.</summary>
        public bool YaUsado { get; set; }
        public List<ItemCarritoResponse> Items { get; set; } = new();
        public List<OtroVendedorResponse> OtrosVendedores { get; set; } = new();
    }

    /// <summary>Un grupo completo, para que la tienda pinte el carrito separado por vendedor.</summary>
    public class GrupoVendedorResponse
    {
        public Guid VendedorId { get; set; }
        public string VendedorNombre { get; set; } = string.Empty;
        public string WhatsappNumero { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public bool YaUsado { get; set; }
        public List<ItemCarritoResponse> Items { get; set; } = new();
    }

    /// <summary>El carrito completo, agrupado. Es lo que pide la tienda.</summary>
    public class CarritoAgrupadoResponse
    {
        public string Codigo { get; set; } = string.Empty;
        public decimal Total { get; set; }
        public DateTime ExpiraEn { get; set; }
        public List<GrupoVendedorResponse> Grupos { get; set; } = new();
    }
}
