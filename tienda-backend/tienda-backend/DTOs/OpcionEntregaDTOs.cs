namespace tienda_backend.DTOs
{
    public class OpcionEntregaResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public bool Activa { get; set; }
    }

    public class OpcionEntregaRequest
    {
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public bool Activa { get; set; } = true;
    }
}