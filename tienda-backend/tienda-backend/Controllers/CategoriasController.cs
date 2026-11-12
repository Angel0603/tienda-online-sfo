using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Models;

namespace tienda_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CategoriasController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CategoriasController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var categorias = await _context.Categorias
                .Where(c => c.Activa)
                .Select(c => new CategoriaResponse
                {
                    Id = c.Id,
                    Nombre = c.Nombre,
                    Descripcion = c.Descripcion,
                    Activa = c.Activa
                })
                .ToListAsync();

            return Ok(categorias);
        }

        [HttpGet("vendedor/{vendedorId}")]
        [Authorize]
        public async Task<IActionResult> GetByVendedor(Guid vendedorId)
        {
            var categorias = await _context.Categorias
                .Where(c => c.VendedorId == vendedorId)
                .Select(c => new CategoriaResponse
                {
                    Id = c.Id,
                    Nombre = c.Nombre,
                    Descripcion = c.Descripcion,
                    Activa = c.Activa
                })
                .ToListAsync();

            return Ok(categorias);
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Crear([FromBody] CategoriaRequest request)
        {
            var vendedorId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (vendedorId == null) return Unauthorized();

            var categoria = new Categoria
            {
                VendedorId = Guid.Parse(vendedorId),
                Nombre = request.Nombre,
                Descripcion = request.Descripcion,
                Activa = request.Activa
            };

            _context.Categorias.Add(categoria);
            await _context.SaveChangesAsync();

            return Ok(new CategoriaResponse
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre,
                Descripcion = categoria.Descripcion,
                Activa = categoria.Activa
            });
        }

        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> Actualizar(Guid id, [FromBody] CategoriaRequest request)
        {
            var vendedorId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var categoria = await _context.Categorias.FindAsync(id);

            if (categoria == null) return NotFound();
            if (categoria.VendedorId.ToString() != vendedorId) return Forbid();

            categoria.Nombre = request.Nombre;
            categoria.Descripcion = request.Descripcion;
            categoria.Activa = request.Activa;

            await _context.SaveChangesAsync();

            return Ok(new CategoriaResponse
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre,
                Descripcion = categoria.Descripcion,
                Activa = categoria.Activa
            });
        }

        [HttpDelete("{id}")]
        [Authorize]
        public async Task<IActionResult> Eliminar(Guid id)
        {
            var vendedorId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var categoria = await _context.Categorias.FindAsync(id);

            if (categoria == null) return NotFound();
            if (categoria.VendedorId.ToString() != vendedorId) return Forbid();

            _context.Categorias.Remove(categoria);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}