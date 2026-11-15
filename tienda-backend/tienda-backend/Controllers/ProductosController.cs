using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Models;
using tienda_backend.Services;
using System.Security.Claims;

namespace tienda_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductosController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ImagenesCloudinaryService _imagenes;

        public ProductosController(AppDbContext context, ImagenesCloudinaryService imagenes)
        {
            _context = context;
            _imagenes = imagenes;
        }

        /// <summary>
        /// Catálogo público. Con vendedorId devuelve solo los productos de ese
        /// vendedor: es lo que pide el bot, porque en el chat de un vendedor no
        /// debe cotizar productos de otro. Siempre se excluyen los vendedores
        /// inactivos.
        ///
        /// categoriaId acepta una principal: en ese caso trae también los
        /// productos de sus subcategorías, porque el cliente que entra a
        /// "Herramientas" espera ver todo lo que hay dentro.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] Guid? categoriaId = null,
            [FromQuery] Guid? vendedorId = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int porPagina = 20)
        {
            pagina = Math.Max(1, pagina);
            porPagina = Math.Clamp(porPagina, 1, 100);

            var query = _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .Where(p => p.Disponible && p.Vendedor.Activo)
                .AsQueryable();

            if (vendedorId.HasValue)
                query = query.Where(p => p.VendedorId == vendedorId.Value);

            if (categoriaId.HasValue)
                query = query.Where(p => p.ProductoCategorias.Any(pc =>
                    pc.CategoriaId == categoriaId.Value ||
                    pc.Categoria.CategoriaPadreId == categoriaId.Value));

            var total = await query.CountAsync();
            var productos = await query
                .OrderBy(p => p.Nombre)
                .Skip((pagina - 1) * porPagina)
                .Take(porPagina)
                .ToListAsync();

            return Ok(new
            {
                total,
                pagina,
                porPagina,
                totalPaginas = (int)Math.Ceiling((double)total / porPagina),
                datos = productos.Select(MapearProducto)
            });
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var producto = await _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (producto == null) return NotFound();
            return Ok(MapearProducto(producto));
        }

        [HttpGet("vendedor/{vendedorId}")]
        [Authorize]
        public async Task<IActionResult> GetByVendedor(
            Guid vendedorId,
            [FromQuery] Guid? categoriaId = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int porPagina = 20)
        {
            // Cada vendedor solo puede ver su propio catálogo (incluye los no disponibles)
            if (VendedorActual() != vendedorId) return Forbid();

            pagina = Math.Max(1, pagina);
            porPagina = Math.Clamp(porPagina, 1, 100);

            var query = _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .Where(p => p.VendedorId == vendedorId)
                .AsQueryable();

            if (categoriaId.HasValue)
                query = query.Where(p => p.ProductoCategorias.Any(pc =>
                    pc.CategoriaId == categoriaId.Value ||
                    pc.Categoria.CategoriaPadreId == categoriaId.Value));

            var total = await query.CountAsync();
            var productos = await query
                .OrderBy(p => p.Nombre)
                .Skip((pagina - 1) * porPagina)
                .Take(porPagina)
                .ToListAsync();

            return Ok(new
            {
                total,
                pagina,
                porPagina,
                totalPaginas = (int)Math.Ceiling((double)total / porPagina),
                datos = productos.Select(MapearProducto)
            });
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Crear([FromBody] ProductoRequest request)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var producto = new Producto
            {
                VendedorId = vendedorId.Value,
                Nombre = request.Nombre,
                Descripcion = request.Descripcion,
                ImagenUrl = request.ImagenUrl,
                PrecioMenudeo = request.PrecioMenudeo,
                PrecioMayoreo = request.PrecioMayoreo,
                CantidadMayoreo = request.CantidadMayoreo,
                Disponible = request.Disponible
            };

            _context.Productos.Add(producto);
            await _context.SaveChangesAsync();

            await AsignarCategoriasAsync(producto.Id, request.CategoriaIds);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = producto.Id }, MapearProducto(producto));
        }

        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> Actualizar(Guid id, [FromBody] ProductoRequest request)
        {
            var vendedorId = VendedorActual();
            var producto = await _context.Productos
                .Include(p => p.ProductoCategorias)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (producto == null) return NotFound();
            if (vendedorId == null || producto.VendedorId != vendedorId.Value) return Forbid();

            // La imagen anterior se borra después de guardar: si el guardado
            // falla, la que sigue en la base de datos es la vieja y no hay que
            // haberla destruido.
            var imagenAnterior = producto.ImagenUrl;

            producto.Nombre = request.Nombre;
            producto.Descripcion = request.Descripcion;
            producto.ImagenUrl = request.ImagenUrl;
            producto.PrecioMenudeo = request.PrecioMenudeo;
            producto.PrecioMayoreo = request.PrecioMayoreo;
            producto.CantidadMayoreo = request.CantidadMayoreo;
            producto.Disponible = request.Disponible;

            _context.ProductoCategorias.RemoveRange(producto.ProductoCategorias);
            await AsignarCategoriasAsync(producto.Id, request.CategoriaIds);

            await _context.SaveChangesAsync();
            await _imagenes.BorrarSiCambioAsync(imagenAnterior, producto.ImagenUrl);

            return Ok(MapearProducto(producto));
        }

        [HttpDelete("{id}")]
        [Authorize]
        public async Task<IActionResult> Eliminar(Guid id)
        {
            var vendedorId = VendedorActual();
            var producto = await _context.Productos.FindAsync(id);

            if (producto == null) return NotFound();
            if (vendedorId == null || producto.VendedorId != vendedorId.Value) return Forbid();

            var imagen = producto.ImagenUrl;

            _context.Productos.Remove(producto);
            await _context.SaveChangesAsync();

            // El producto ya no existe, así que su imagen no la usa nadie
            await _imagenes.BorrarPorUrlAsync(imagen);

            return NoContent();
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        /// <summary>
        /// Asigna las categorías del catálogo global.
        ///
        /// Antes se filtraban por vendedor, porque cada uno tenía las suyas; con
        /// el catálogo compartido ya no aplica. Lo que sí se comprueba es que
        /// existan y estén activas: así un id inventado o una categoría apagada
        /// no entran por la puerta de atrás.
        /// </summary>
        private async Task AsignarCategoriasAsync(Guid productoId, List<Guid>? categoriaIds)
        {
            if (categoriaIds == null || categoriaIds.Count == 0) return;

            var validas = await _context.Categorias
                .Where(c => categoriaIds.Contains(c.Id) && c.Activa)
                .Select(c => c.Id)
                .ToListAsync();

            foreach (var categoriaId in validas)
            {
                _context.ProductoCategorias.Add(new ProductoCategoria
                {
                    ProductoId = productoId,
                    CategoriaId = categoriaId
                });
            }
        }

        /// <summary>Id del vendedor que inició sesión (claim del token), o null.</summary>
        private Guid? VendedorActual() =>
            Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : (Guid?)null;

        private static ProductoResponse MapearProducto(Producto producto)
        {
            return new ProductoResponse
            {
                Id = producto.Id,
                Nombre = producto.Nombre,
                Descripcion = producto.Descripcion,
                ImagenUrl = producto.ImagenUrl,
                PrecioMenudeo = producto.PrecioMenudeo,
                PrecioMayoreo = producto.PrecioMayoreo,
                CantidadMayoreo = producto.CantidadMayoreo,
                Disponible = producto.Disponible,
                VendedorId = producto.VendedorId,
                Categorias = producto.ProductoCategorias
                    .Select(pc => new CategoriaResponse
                    {
                        Id = pc.Categoria?.Id ?? Guid.Empty,
                        Nombre = pc.Categoria?.Nombre ?? string.Empty,
                        Slug = pc.Categoria?.Slug ?? string.Empty,
                        Descripcion = pc.Categoria?.Descripcion ?? string.Empty,
                        CategoriaPadreId = pc.Categoria?.CategoriaPadreId,
                        Orden = pc.Categoria?.Orden ?? 0,
                        Activa = pc.Categoria?.Activa ?? false
                    }).ToList()
            };
        }
    }
}
