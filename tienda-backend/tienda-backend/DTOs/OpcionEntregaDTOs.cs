namespace tienda_backend.DTOs
{
    public class OpcionEntregaResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public bool Activa { get; set; }

        /// <summary>
        /// El local del que salió esta opción, o null si es la de domicilio.
        ///
        /// Con él, el bot encuentra el local en el perfil y puede decirle al
        /// cliente la dirección y el horario reales de esa sucursal. Sin él
        /// habría que emparejarlos por nombre, que se rompe en cuanto el
        /// vendedor renombra uno.
        /// </summary>
        public Guid? LocalId { get; set; }
    }

    public class OpcionEntregaRequest
    {
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public bool Activa { get; set; } = true;
    }
}