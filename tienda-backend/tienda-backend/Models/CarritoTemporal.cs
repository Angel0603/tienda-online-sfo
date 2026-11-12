namespace tienda_backend.Models
{
    /// <summary>
    /// Carrito de la web, recuperado por código de 6 caracteres desde WhatsApp.
    /// Puede tener productos de varios vendedores: se agrupa al leerlo, usando
    /// el VendedorId de cada producto, y cada grupo se convierte en un pedido aparte.
    /// </summary>
    public class CarritoTemporal
    {
        public Guid Id { get; set; }
        public string Codigo { get; set; } = string.Empty;

        /// <summary>Obsoleto: antes el carrito era de un solo vendedor. Se conserva
        /// para los carritos viejos; los nuevos lo dejan en null.</summary>
        public Guid? VendedorId { get; set; }

        public string ItemsJson { get; set; } = string.Empty;
        public decimal Total { get; set; }
        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
        public DateTime ExpiraEn { get; set; } = DateTime.UtcNow.AddHours(2);

        /// <summary>Obsoleto con carritos mixtos: ahora se marca por vendedor.
        /// Queda en true cuando ya se pidió a todos los vendedores del carrito.</summary>
        public bool Usado { get; set; } = false;

        /// <summary>Ids de los vendedores a los que este carrito ya se convirtió en
        /// pedido, como arreglo JSON. Evita pedidos duplicados con el mismo código.</summary>
        public string VendedoresUsadosJson { get; set; } = "[]";
    }
}
