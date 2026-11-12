namespace tienda_backend.Models
{
    public enum TipoEntrega
    {
        Domicilio,
        RecogerEnTienda
    }

    public class OpcionEntrega
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public TipoEntrega Tipo { get; set; }
        public bool Activa { get; set; } = true;

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
    }
}