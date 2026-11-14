using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Models;

namespace tienda_backend.Controllers
{
    /// <summary>
    /// Catálogo de categorías, global a toda la tienda.
    ///
    /// Lectura abierta: la usan la tienda para filtrar y el vendedor para elegir
    /// las de sus productos. Escritura solo para el administrador: los vendedores
    /// ya no crean categorías propias.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class CategoriasController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CategoriasController(AppDbContext context)
        {
            _context = context;
        }

        // ── Lectura ───────────────────────────────────────────────────────────

        /// <summary>
        /// Lista plana de categorías activas. Es lo que ya consumía la tienda,
        /// así que sigue respondiendo igual que antes.
        ///
        /// Con soloPrincipales=true devuelve las de primer nivel, que es lo que
        /// el catálogo muestra en su carrusel.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool soloPrincipales = false)
        {
            var query = _context.Categorias.Where(c => c.Activa);

            if (soloPrincipales)
                query = query.Where(c => c.CategoriaPadreId == null);

            var categorias = await query
                .OrderBy(c => c.Orden).ThenBy(c => c.Nombre)
                .Select(c => new CategoriaResponse
                {
                    Id = c.Id,
                    Nombre = c.Nombre,
                    Slug = c.Slug,
                    Descripcion = c.Descripcion,
                    CategoriaPadreId = c.CategoriaPadreId,
                    Orden = c.Orden,
                    Activa = c.Activa
                })
                .ToListAsync();

            return Ok(categorias);
        }

        /// <summary>
        /// El árbol completo: principales con sus subcategorías dentro. Lo usa el
        /// catálogo cuando el cliente abre una categoría, y el panel de
        /// administración para mostrarlas agrupadas.
        /// </summary>
        [HttpGet("arbol")]
        public async Task<IActionResult> GetArbol([FromQuery] bool incluirInactivas = false)
        {
            // Si se piden las inactivas, solo para un administrador: en la tienda
            // no deben verse categorías apagadas.
            if (incluirInactivas && !User.IsInRole(nameof(RolUsuario.Admin)))
                return Forbid();

            var todas = await _context.Categorias
                .Where(c => incluirInactivas || c.Activa)
                .OrderBy(c => c.Orden).ThenBy(c => c.Nombre)
                .ToListAsync();

            var porPadre = todas
                .Where(c => c.CategoriaPadreId != null)
                .GroupBy(c => c.CategoriaPadreId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            var arbol = todas
                .Where(c => c.CategoriaPadreId == null)
                .Select(p => new CategoriaResponse
                {
                    Id = p.Id,
                    Nombre = p.Nombre,
                    Slug = p.Slug,
                    Descripcion = p.Descripcion,
                    CategoriaPadreId = null,
                    Orden = p.Orden,
                    Activa = p.Activa,
                    Subcategorias = (porPadre.TryGetValue(p.Id, out var hijas) ? hijas : new List<Categoria>())
                        .Select(h => new CategoriaResponse
                        {
                            Id = h.Id,
                            Nombre = h.Nombre,
                            Slug = h.Slug,
                            Descripcion = h.Descripcion,
                            CategoriaPadreId = h.CategoriaPadreId,
                            Orden = h.Orden,
                            Activa = h.Activa
                        })
                        .ToList()
                })
                .ToList();

            return Ok(arbol);
        }

        /// <summary>Las subcategorías de una principal.</summary>
        [HttpGet("{id}/subcategorias")]
        public async Task<IActionResult> GetSubcategorias(Guid id)
        {
            var subcategorias = await _context.Categorias
                .Where(c => c.CategoriaPadreId == id && c.Activa)
                .OrderBy(c => c.Orden).ThenBy(c => c.Nombre)
                .Select(c => new CategoriaResponse
                {
                    Id = c.Id,
                    Nombre = c.Nombre,
                    Slug = c.Slug,
                    Descripcion = c.Descripcion,
                    CategoriaPadreId = c.CategoriaPadreId,
                    Orden = c.Orden,
                    Activa = c.Activa
                })
                .ToListAsync();

            return Ok(subcategorias);
        }

        /// <summary>
        /// Buscador para el vendedor: escribe y se le sugieren categorías.
        ///
        /// Como ya no puede crear las suyas, esto es lo único que le queda para
        /// encontrar la correcta entre más de cuatrocientas. Se devuelve la ruta
        /// completa porque hay nombres que se repiten en ramas distintas, como
        /// "Ropa Deportiva" o "Herramientas Industriales".
        /// </summary>
        [HttpGet("buscar")]
        public async Task<IActionResult> Buscar([FromQuery] string q, [FromQuery] int limite = 10)
        {
            var texto = (q ?? "").Trim();
            if (texto.Length < 2)
                return Ok(new List<CategoriaSugerenciaResponse>());

            limite = Math.Clamp(limite, 1, 50);

            var coincidencias = await _context.Categorias
                .Include(c => c.CategoriaPadre)
                .Where(c => c.Activa && EF.Functions.ILike(c.Nombre, $"%{texto}%"))
                .ToListAsync();

            // Las que empiezan con lo escrito van primero: es lo que la persona
            // suele estar buscando. Después, las principales antes que las hijas.
            var ordenadas = coincidencias
                .OrderByDescending(c => c.Nombre.StartsWith(texto, StringComparison.OrdinalIgnoreCase))
                .ThenBy(c => c.CategoriaPadreId == null ? 0 : 1)
                .ThenBy(c => c.Nombre.Length)
                .ThenBy(c => c.Nombre)
                .Take(limite)
                .Select(c => new CategoriaSugerenciaResponse
                {
                    Id = c.Id,
                    Nombre = c.Nombre,
                    Padre = c.CategoriaPadre?.Nombre ?? string.Empty,
                    Ruta = c.CategoriaPadre == null
                        ? c.Nombre
                        : $"{c.CategoriaPadre.Nombre} › {c.Nombre}",
                    EsPrincipal = c.CategoriaPadreId == null
                })
                .ToList();

            return Ok(ordenadas);
        }

        // ── Administración ────────────────────────────────────────────────────

        [HttpPost]
        [Authorize(Roles = nameof(RolUsuario.Admin))]
        public async Task<IActionResult> Crear([FromBody] CategoriaRequest request)
        {
            var nombre = request.Nombre.Trim();
            if (nombre.Length < 2)
                return BadRequest(new { message = "El nombre es demasiado corto." });

            // Solo dos niveles: una subcategoría no puede colgar de otra
            Categoria? padre = null;
            if (request.CategoriaPadreId.HasValue)
            {
                padre = await _context.Categorias.FindAsync(request.CategoriaPadreId.Value);
                if (padre == null)
                    return BadRequest(new { message = "La categoría padre no existe." });
                if (padre.CategoriaPadreId != null)
                    return BadRequest(new { message = "Solo se permiten dos niveles de categorías." });
            }

            var slug = GenerarSlug(nombre, padre?.Slug);
            if (await _context.Categorias.AnyAsync(c => c.Slug == slug))
                return BadRequest(new { message = $"Ya existe una categoría «{nombre}» en ese nivel." });

            var categoria = new Categoria
            {
                Nombre = nombre,
                Slug = slug,
                Descripcion = request.Descripcion?.Trim() ?? string.Empty,
                CategoriaPadreId = request.CategoriaPadreId,
                Orden = request.Orden,
                Activa = request.Activa
            };

            _context.Categorias.Add(categoria);
            await _context.SaveChangesAsync();

            return Ok(Mapear(categoria));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = nameof(RolUsuario.Admin))]
        public async Task<IActionResult> Actualizar(Guid id, [FromBody] CategoriaRequest request)
        {
            var categoria = await _context.Categorias.FindAsync(id);
            if (categoria == null) return NotFound();

            var nombre = request.Nombre.Trim();
            if (nombre.Length < 2)
                return BadRequest(new { message = "El nombre es demasiado corto." });

            // El slug no se recalcula al renombrar: es el identificador estable
            // con el que la siembra reconoce lo que ya existe.
            categoria.Nombre = nombre;
            categoria.Descripcion = request.Descripcion?.Trim() ?? string.Empty;
            categoria.Orden = request.Orden;
            categoria.Activa = request.Activa;

            await _context.SaveChangesAsync();

            return Ok(Mapear(categoria));
        }

        /// <summary>
        /// Activa o desactiva. Desactivar una principal apaga también sus
        /// subcategorías: dejarlas vivas sin su padre las volvería inalcanzables
        /// en el catálogo pero seguirían apareciendo en el buscador del vendedor.
        /// </summary>
        [HttpPatch("{id}/activa")]
        [Authorize(Roles = nameof(RolUsuario.Admin))]
        public async Task<IActionResult> CambiarActiva(Guid id, [FromBody] CambiarActivaRequest request)
        {
            var categoria = await _context.Categorias.FindAsync(id);
            if (categoria == null) return NotFound();

            categoria.Activa = request.Activa;

            if (categoria.CategoriaPadreId == null)
            {
                await _context.Categorias
                    .Where(c => c.CategoriaPadreId == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.Activa, request.Activa));
            }

            await _context.SaveChangesAsync();
            return Ok(Mapear(categoria));
        }

        /// <summary>
        /// Borra una categoría. Se niega si tiene productos o subcategorías:
        /// con un catálogo compartido, borrar arrastraría productos de varios
        /// vendedores sin que ellos se enteren. Para quitarla del catálogo está
        /// desactivarla.
        /// </summary>
        [HttpDelete("{id}")]
        [Authorize(Roles = nameof(RolUsuario.Admin))]
        public async Task<IActionResult> Eliminar(Guid id)
        {
            var categoria = await _context.Categorias.FindAsync(id);
            if (categoria == null) return NotFound();

            if (await _context.Categorias.AnyAsync(c => c.CategoriaPadreId == id))
                return BadRequest(new
                {
                    message = "Esta categoría tiene subcategorías. Bórralas primero o desactívala."
                });

            var productos = await _context.ProductoCategorias.CountAsync(pc => pc.CategoriaId == id);
            if (productos > 0)
                return BadRequest(new
                {
                    message = $"Hay {productos} producto(s) en esta categoría. Desactívala en vez de borrarla."
                });

            _context.Categorias.Remove(categoria);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        private static CategoriaResponse Mapear(Categoria c) => new()
        {
            Id = c.Id,
            Nombre = c.Nombre,
            Slug = c.Slug,
            Descripcion = c.Descripcion,
            CategoriaPadreId = c.CategoriaPadreId,
            Orden = c.Orden,
            Activa = c.Activa
        };

        /// <summary>
        /// Mismo formato que el archivo de siembra: minúsculas sin acentos, y
        /// las subcategorías con el slug del padre delante separado por «--».
        /// </summary>
        private static string GenerarSlug(string nombre, string? slugPadre)
        {
            var sinAcentos = nombre.Trim().ToLowerInvariant()
                .Replace('á', 'a').Replace('é', 'e').Replace('í', 'i')
                .Replace('ó', 'o').Replace('ú', 'u').Replace('ü', 'u')
                .Replace('ñ', 'n');

            var limpio = System.Text.RegularExpressions.Regex
                .Replace(sinAcentos, @"[^a-z0-9]+", "-")
                .Trim('-');

            if (limpio.Length > 80) limpio = limpio[..80].Trim('-');

            return string.IsNullOrEmpty(slugPadre) ? limpio : $"{slugPadre}--{limpio}";
        }
    }
}
