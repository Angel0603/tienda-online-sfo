namespace tienda_backend.Models
{
    public class Cliente
    {
        public Guid Id { get; set; }
        public string WhatsappNumero { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string Direccion { get; set; } = string.Empty;
        public DateTime PrimerContacto { get; set; } = DateTime.UtcNow;

        // Navegación
        public ICollection<Pedido> Pedidos { get; set; } = new List<Pedido>();
    }
}