namespace tienda_backend.DTOs
{
    /// <summary>Lo que distingue a una presentación: Color = Rojo, Talla = M.</summary>
    public class AtributoDto
    {
        public string Nombre { get; set; } = string.Empty;
        public string Valor { get; set; } = string.Empty;
    }

    public class ProductoResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string ImagenUrl { get; set; } = string.Empty;

        /// <summary>
        /// Todas las fotos de esta presentación, empezando por la principal.
        ///
        /// La galería del detalle muestra estas. El catálogo y el carrito
        /// siguen usando ImagenUrl, que es la primera de esta lista.
        /// </summary>
        public List<string> Imagenes { get; set; } = new();

        /// <summary>
        /// True si a las fotos se les quitó el fondo: el catálogo y la galería
        /// les pintan un fondo tenue para que el objeto no se vea flotando.
        /// </summary>
        public bool SinFondo { get; set; }

        public decimal PrecioMenudeo { get; set; }
        public decimal PrecioMayoreo { get; set; }
        public int CantidadMayoreo { get; set; }
        public bool Disponible { get; set; }

        /// <summary>Piezas en existencia, o null si este producto no lleva inventario.</summary>
        public int? Existencias { get; set; }

        /// <summary>Grupo al que pertenece, o null si se vende en una sola presentación.</summary>
        public Guid? GrupoId { get; set; }

        /// <summary>El nombre común del grupo. Vacío si no está en uno.</summary>
        public string GrupoNombre { get; set; } = string.Empty;

        public List<AtributoDto> Atributos { get; set; } = new();

        /// <summary>"Rojo · M", para nombrar esta presentación en una línea.</summary>
        public string ResumenAtributos { get; set; } = string.Empty;

        public int OrdenEnGrupo { get; set; }

        public Guid VendedorId { get; set; }
        public List<CategoriaResponse> Categorias { get; set; } = new();
    }

    public class ProductoRequest
    {
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;

        /// <summary>La foto principal: la que se ve en el catálogo.</summary>
        public string ImagenUrl { get; set; } = string.Empty;

        /// <summary>
        /// La galería completa. Si viene vacía, el producto se queda solo con
        /// ImagenUrl, que es como funcionaba antes de las galerías.
        /// </summary>
        public List<string> Imagenes { get; set; } = new();

        /// <summary>
        /// True si a las fotos se les quitó el fondo: el catálogo y la galería
        /// les pintan un fondo tenue para que el objeto no se vea flotando.
        /// </summary>
        public bool SinFondo { get; set; }

        public decimal PrecioMenudeo { get; set; }
        public decimal PrecioMayoreo { get; set; }
        public int CantidadMayoreo { get; set; }
        public bool Disponible { get; set; } = true;

        /// <summary>
        /// Piezas en existencia. Null (lo normal) apaga el inventario de este
        /// producto: el vendedor sigue marcando a mano con Disponible.
        /// </summary>
        public int? Existencias { get; set; }

        /// <summary>
        /// Grupo al que se suma este producto, si ya existe.
        ///
        /// Tiene que ser un grupo del mismo vendedor; el backend lo comprueba.
        /// </summary>
        public Guid? GrupoId { get; set; }

        /// <summary>
        /// Nombre de un grupo nuevo, cuando el vendedor crea la primera
        /// presentación y el grupo todavía no existe. Se ignora si viene GrupoId.
        /// </summary>
        public string? GrupoNuevo { get; set; }

        /// <summary>
        /// Si se manda vacío con un GrupoId presente, el producto sale del
        /// grupo y vuelve a venderse solo.
        /// </summary>
        public List<AtributoDto> Atributos { get; set; } = new();

        public List<Guid> CategoriaIds { get; set; } = new();
    }

    /// <summary>Una presentación dentro del formulario de variantes.</summary>
    public class VarianteRequest
    {
        /// <summary>Null si es nueva. Con id, se actualiza la que ya existe.</summary>
        public Guid? Id { get; set; }

        public List<AtributoDto> Atributos { get; set; } = new();

        /// <summary>
        /// Las fotos de esta presentación, en orden. La primera es la principal
        /// y es la que se ve en el catálogo.
        /// </summary>
        public List<string> Imagenes { get; set; } = new();

        /// <summary>
        /// True si a las fotos se les quitó el fondo: el catálogo y la galería
        /// les pintan un fondo tenue para que el objeto no se vea flotando.
        /// </summary>
        public bool SinFondo { get; set; }

        public string ImagenUrl { get; set; } = string.Empty;
        public decimal PrecioMenudeo { get; set; }
        public decimal PrecioMayoreo { get; set; }
        public int CantidadMayoreo { get; set; }
        public bool Disponible { get; set; } = true;
        public int? Existencias { get; set; }

        /// <summary>Lo propio de esta presentación. Vacío usa la del grupo.</summary>
        public string Descripcion { get; set; } = string.Empty;
    }

    /// <summary>
    /// Un producto con todas sus presentaciones, como se captura en una sola
    /// pantalla: el nombre y la descripción se escriben una vez, y cada
    /// variante trae su foto, su precio y su inventario.
    /// </summary>
    public class ProductoConVariantesRequest
    {
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public List<Guid> CategoriaIds { get; set; } = new();
        public List<VarianteRequest> Variantes { get; set; } = new();
    }

    /// <summary>Un grupo con lo mínimo para listarlo o elegirlo.</summary>
    public class GrupoResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public int TotalPresentaciones { get; set; }
    }

    /// <summary>Una opción del selector de la página de detalle: Color → Rojo, Azul, Negro.</summary>
    public class OpcionGrupo
    {
        public string Nombre { get; set; } = string.Empty;
        public List<string> Valores { get; set; } = new();
    }

    /// <summary>
    /// Lo que necesita la página de detalle: el producto que se está viendo, sus
    /// hermanos y las opciones para cambiar entre ellos sin salir de ahí.
    /// </summary>
    public class DetalleProductoResponse
    {
        public ProductoResponse Producto { get; set; } = new();

        public Guid? GrupoId { get; set; }
        public string GrupoNombre { get; set; } = string.Empty;
        public string GrupoDescripcion { get; set; } = string.Empty;

        /// <summary>Todas las presentaciones del grupo, incluida la actual.</summary>
        public List<ProductoResponse> Presentaciones { get; set; } = new();

        /// <summary>Los selectores, armados a partir de los atributos de las presentaciones.</summary>
        public List<OpcionGrupo> Opciones { get; set; } = new();
    }
}