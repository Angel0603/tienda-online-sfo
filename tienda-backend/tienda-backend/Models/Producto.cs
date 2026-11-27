namespace tienda_backend.Models
{
    public class Producto
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string ImagenUrl { get; set; } = string.Empty;
        public decimal PrecioMenudeo { get; set; }
        public decimal PrecioMayoreo { get; set; }
        public int CantidadMayoreo { get; set; }
        public bool Disponible { get; set; } = true;

        /// <summary>
        /// Piezas en existencia, o null si este producto no lleva inventario.
        ///
        /// Null es el valor normal y significa "no me lleves la cuenta": el
        /// vendedor marca a mano con Disponible cuando algo se acaba. Es lo
        /// adecuado para lo que se surte a diario, donde mantener un número
        /// exacto sería más trabajo que el que ahorra, y un número equivocado
        /// miente peor que un interruptor.
        ///
        /// Con un número, el sistema lo descuenta al hacerse el pedido, lo
        /// devuelve si se cancela, y marca el producto como no disponible al
        /// llegar a cero.
        /// </summary>
        public int? Existencias { get; set; }

        /// <summary>
        /// El nombre y la descripción en minúsculas y sin acentos, para buscar.
        ///
        /// Se guarda en lugar de normalizar al vuelo porque la comparación la
        /// hace Postgres: sin una columna ya normalizada habría que traerse el
        /// catálogo entero a memoria en cada búsqueda. Lo llena el backend al
        /// guardar, con <see cref="Infra.Buscador.Normalizar"/>.
        /// </summary>
        public string NombreBusqueda { get; set; } = string.Empty;

        /// <summary>
        /// Las demás fotos de esta presentación, como JSON.
        ///
        /// ImagenUrl sigue siendo la principal y es la que usan el catálogo, el
        /// carrito y el bot: así nada de eso tuvo que cambiar. Esta lista es
        /// para la galería de la página de detalle, y la incluye a ella primero.
        ///
        /// Se lee con <see cref="Imagenes"/>.
        /// </summary>
        public string ImagenesJson { get; set; } = string.Empty;

        /// <summary>Todas las fotos en orden, empezando por la principal.</summary>
        public List<string> Galeria => Models.Imagenes.Leer(ImagenesJson, ImagenUrl);

        /// <summary>
        /// True si a las fotos se les quitó el fondo.
        ///
        /// Es solo para pintarlas: un recorte sobre blanco se ve flotando, y
        /// con un fondo tenue detrás el objeto se ve asentado. No se puede
        /// deducir de la imagen —un PNG con transparencia puede no estar
        /// recortado, y un recorte guardado en JPG ya no la tiene—, así que lo
        /// marca el vendedor al subirla.
        /// </summary>
        public bool SinFondo { get; set; }

        /// <summary>
        /// Grupo al que pertenece, o null si se vende en una sola presentación.
        ///
        /// Los productos de un grupo son el mismo artículo en distintos colores,
        /// tallas o medidas. El catálogo muestra una tarjeta por grupo y la
        /// página de detalle deja cambiar entre ellos.
        /// </summary>
        public Guid? GrupoId { get; set; }

        /// <summary>
        /// Lo que distingue a esta presentación, como JSON: Color = Rojo,
        /// Talla = M. Se lee con <see cref="Atributos"/>.
        /// </summary>
        public string AtributosJson { get; set; } = string.Empty;

        /// <summary>En qué orden aparece dentro de su grupo.</summary>
        public int OrdenEnGrupo { get; set; }

        /// <summary>"Rojo · M", para nombrar esta presentación en una línea.</summary>
        public string ResumenAtributos => Models.Atributos.Resumen(AtributosJson);

        /// <summary>True si lleva inventario y ya no queda nada.</summary>
        public bool Agotado => Existencias is <= 0;

        /// <summary>Si alcanza para esa cantidad. Sin inventario, siempre sí.</summary>
        public bool Alcanza(int cantidad) => Existencias is null || Existencias >= cantidad;

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
        public GrupoProducto? Grupo { get; set; }
        public ICollection<ItemPedido> ItemsPedido { get; set; } = new List<ItemPedido>();
        public ICollection<ProductoCategoria> ProductoCategorias { get; set; } = new List<ProductoCategoria>();
    }
}