namespace tienda_backend.Models
{
    /// <summary>
    /// Un producto que se vende en varias presentaciones: colores, tallas,
    /// medidas, sabores, capacidades, lo que el vendedor necesite.
    ///
    /// Cada presentación sigue siendo un <see cref="Producto"/> con su propio
    /// precio, inventario y foto. El grupo solo los junta para que el catálogo
    /// muestre una tarjeta en vez de cinco, y para que la página de detalle
    /// pueda ofrecer el cambio entre ellas sin salir de ahí.
    ///
    /// Se eligió esto, y no variantes dentro del producto, porque el carrito,
    /// los pedidos, el inventario y el bot ya saben tratar con productos: así
    /// un color se vende, se descuenta y se cotiza igual que siempre.
    /// </summary>
    public class GrupoProducto
    {
        public Guid Id { get; set; }

        public Guid VendedorId { get; set; }

        /// <summary>
        /// El nombre común, sin la variante: "Bocina TWS", no "Bocina TWS roja".
        /// Es lo que se ve en el catálogo y encabeza la página de detalle.
        /// </summary>
        public string Nombre { get; set; } = string.Empty;

        /// <summary>
        /// La descripción compartida. Cada producto puede tener la suya para lo
        /// que cambie entre presentaciones; si está vacía, se usa esta.
        /// </summary>
        public string Descripcion { get; set; } = string.Empty;

        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
        public ICollection<Producto> Productos { get; set; } = new List<Producto>();
    }
}
