using System.ComponentModel.DataAnnotations;

namespace tienda_backend.DTOs
{
    /// <summary>
    /// Una categoría tal como la ve la tienda o el panel del vendedor.
    /// Subcategorias viene lleno solo cuando se pide el árbol.
    /// </summary>
    public class CategoriaResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public Guid? CategoriaPadreId { get; set; }
        public int Orden { get; set; }
        public bool Activa { get; set; }

        /// <summary>Solo en el árbol: las subcategorías de esta principal.</summary>
        public List<CategoriaResponse> Subcategorias { get; set; } = new();
    }

    /// <summary>
    /// Resultado del buscador que usa el vendedor al escribir. Lleva el nombre
    /// de la categoría padre para distinguir subcategorías que se llaman igual
    /// en ramas distintas, como "Ropa Deportiva" o "Herramientas Industriales".
    /// </summary>
    public class CategoriaSugerenciaResponse
    {
        public Guid Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        /// <summary>Nombre de la principal, o vacío si esta ya lo es.</summary>
        public string Padre { get; set; } = string.Empty;
        /// <summary>"Herramientas › Herramientas Eléctricas", para mostrar de una.</summary>
        public string Ruta { get; set; } = string.Empty;
        public bool EsPrincipal { get; set; }
    }

    // ── Administración ────────────────────────────────────────────────────────

    public class CategoriaRequest
    {
        [Required, MaxLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [MaxLength(300)]
        public string Descripcion { get; set; } = string.Empty;

        /// <summary>Null crea una categoría principal; con valor, una subcategoría.</summary>
        public Guid? CategoriaPadreId { get; set; }

        public int Orden { get; set; }

        public bool Activa { get; set; } = true;
    }

    public class CambiarActivaRequest
    {
        public bool Activa { get; set; }
    }
}
