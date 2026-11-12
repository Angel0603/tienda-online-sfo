using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Models;
using System.Security.Claims;

namespace tienda_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductosController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ProductosController(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Catálogo público. Con vendedorId devuelve solo los de ese vendedor: es lo
        /// que pide el bot, porque en el chat de un vendedor no debe cotizar productos
        /// de otro. Siempre se excluyen los vendedores inactivos.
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
                query = query.Where(p => p.ProductoCategorias
                    .Any(pc => pc.CategoriaId == categoriaId.Value));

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
                query = query.Where(p => p.ProductoCategorias
                    .Any(pc => pc.CategoriaId == categoriaId.Value));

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

            // Asignar categorías (solo las propias: una categoría es de un vendedor)
            if (request.CategoriaIds.Any())
            {
                var propias = await _context.Categorias
                    .Where(c => request.CategoriaIds.Contains(c.Id) && c.VendedorId == vendedorId.Value)
                    .Select(c => c.Id)
                    .ToListAsync();

                foreach (var categoriaId in propias)
                {
                    _context.ProductoCategorias.Add(new ProductoCategoria
                    {
                        ProductoId = producto.Id,
                        CategoriaId = categoriaId
                    });
                }
                await _context.SaveChangesAsync();
            }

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

            producto.Nombre = request.Nombre;
            producto.Descripcion = request.Descripcion;
            producto.ImagenUrl = request.ImagenUrl;
            producto.PrecioMenudeo = request.PrecioMenudeo;
            producto.PrecioMayoreo = request.PrecioMayoreo;
            producto.CantidadMayoreo = request.CantidadMayoreo;
            producto.Disponible = request.Disponible;

            // Actualizar categorías (solo las del propio vendedor)
            var propias = await _context.Categorias
                .Where(c => request.CategoriaIds.Contains(c.Id) && c.VendedorId == vendedorId.Value)
                .Select(c => c.Id)
                .ToListAsync();

            _context.ProductoCategorias.RemoveRange(producto.ProductoCategorias);
            foreach (var categoriaId in propias)
            {
                _context.ProductoCategorias.Add(new ProductoCategoria
                {
                    ProductoId = producto.Id,
                    CategoriaId = categoriaId
                });
            }

            await _context.SaveChangesAsync();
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

            _context.Productos.Remove(producto);
            await _context.SaveChangesAsync();
            return NoContent();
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
                        Descripcion = pc.Categoria?.Descripcion ?? string.Empty,
                        Activa = pc.Categoria?.Activa ?? false
                    }).ToList()
            };
        }
    }
}
