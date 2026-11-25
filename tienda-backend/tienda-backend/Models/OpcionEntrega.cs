namespace tienda_backend.Models
{
    public enum TipoEntrega
    {
        Domicilio,
        RecogerEnTienda
    }

    /// <summary>
    /// Una forma de recibir el pedido, de las que el bot le ofrece al cliente al
    /// cerrar la compra.
    ///
    /// El vendedor ya NO las captura: se generan de su perfil. Hay una de
    /// domicilio si tiene el reparto activado, y una por cada local activo.
    /// Antes se llenaban a mano en otra pantalla, y eran los mismos datos que
    /// los locales del perfil escritos dos veces.
    ///
    /// Siguen siendo una tabla, y no se calculan al vuelo, porque
    /// <see cref="Pedido.OpcionEntregaId"/> apunta aquí: un pedido de hace tres
    /// meses debe seguir diciendo cómo se entregó, aunque ese local ya no exista.
    /// Por eso tampoco se borran nunca, solo se desactivan.
    /// </summary>
    public class OpcionEntrega
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public TipoEntrega Tipo { get; set; }
        public bool Activa { get; set; } = true;

        /// <summary>
        /// El local del que salió esta opción, o null si es la entrega a
        /// domicilio (o una de las antiguas, capturadas a mano).
        ///
        /// Es un Guid suelto, sin clave foránea, a propósito: si el vendedor
        /// borra el local, la opción se desactiva pero sobrevive, y los pedidos
        /// que la usaron conservan su dato.
        /// </summary>
        public Guid? LocalId { get; set; }

        /// <summary>Orden en que el bot las lista. El domicilio va primero.</summary>
        public int Orden { get; set; }

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
    }
}