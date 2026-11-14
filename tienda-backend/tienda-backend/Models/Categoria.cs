namespace tienda_backend.Models
{
    /// <summary>
    /// Categoría del catálogo, global a toda la tienda.
    ///
    /// Antes cada vendedor creaba las suyas, lo que producía categorías
    /// duplicadas con nombres parecidos y hacía imposible filtrar el catálogo
    /// por categoría: "Herramientas" de un vendedor no era la de otro. Ahora el
    /// catálogo lo administra el dueño de la tienda y los vendedores solo eligen.
    ///
    /// Dos niveles: una categoría con CategoriaPadreId en null es principal; con
    /// padre, es subcategoría. No se anidan más niveles.
    /// </summary>
    public class Categoria
    {
        public Guid Id { get; set; }

        public string Nombre { get; set; } = string.Empty;

        /// <summary>
        /// Identificador estable y legible, único en toda la tabla
        /// ("herramientas", "herramientas--herramientas-electricas"). Permite
        /// volver a sembrar sin duplicar y, más adelante, URLs amigables.
        /// </summary>
        public string Slug { get; set; } = string.Empty;

        public string Descripcion { get; set; } = string.Empty;

        /// <summary>Null = categoría principal. Con valor = subcategoría.</summary>
        public Guid? CategoriaPadreId { get; set; }

        /// <summary>Posición dentro de su nivel, para no depender del alfabeto.</summary>
        public int Orden { get; set; }

        /// <summary>
        /// Inactiva = no se ofrece al vendedor ni aparece en la tienda, pero no
        /// se borra. Es la forma de quitar del catálogo lo que no aplica a este
        /// negocio sin perder los productos que ya estuvieran asignados.
        /// </summary>
        public bool Activa { get; set; } = true;

        // Navegación
        public Categoria? CategoriaPadre { get; set; }
        public ICollection<Categoria> Subcategorias { get; set; } = new List<Categoria>();
        public ICollection<ProductoCategoria> ProductoCategorias { get; set; } = new List<ProductoCategoria>();
    }

    public class ProductoCategoria
    {
        public Guid ProductoId { get; set; }
        public Guid CategoriaId { get; set; }

        // Navegación
        public Producto Producto { get; set; } = null!;
        public Categoria Categoria { get; set; } = null!;
    }
}
