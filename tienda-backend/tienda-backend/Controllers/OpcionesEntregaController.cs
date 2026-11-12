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
    public class OpcionesEntregaController : ControllerBase
    {
        private readonly AppDbContext _context;

        public OpcionesEntregaController(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Opciones activas. Con vendedorId devuelve solo las de ese vendedor, que es
        /// lo que pide el bot: cada negocio tiene sus propios puntos de recogida y su
        /// propia entrega a domicilio, y ofrecerle al cliente la de otro no tiene sentido.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] Guid? vendedorId = null)
        {
            var query = _context.OpcionesEntrega.Where(o => o.Activa);

            if (vendedorId.HasValue)
                query = query.Where(o => o.VendedorId == vendedorId.Value);

            var opciones = await query
                .OrderBy(o => o.Nombre)
                .Select(o => new OpcionEntregaResponse
                {
                    Id = o.Id,
                    Nombre = o.Nombre,
                    Descripcion = o.Descripcion,
                    Tipo = o.Tipo.ToString(),
                    Activa = o.Activa
                })
                .ToListAsync();

            return Ok(opciones);
        }

        [HttpGet("vendedor/{vendedorId}")]
        [Authorize]
        public async Task<IActionResult> GetByVendedor(Guid vendedorId)
        {
            // Cada vendedor solo administra las suyas (aquí sí ve las inactivas)
            if (VendedorActual() != vendedorId) return Forbid();

            var opciones = await _context.OpcionesEntrega
                .Where(o => o.VendedorId == vendedorId)
                .Select(o => new OpcionEntregaResponse
                {
                    Id = o.Id,
                    Nombre = o.Nombre,
                    Descripcion = o.Descripcion,
                    Tipo = o.Tipo.ToString(),
                    Activa = o.Activa
                })
                .ToListAsync();

            return Ok(opciones);
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Crear([FromBody] OpcionEntregaRequest request)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            if (!Enum.TryParse<TipoEntrega>(request.Tipo, out var tipo))
                return BadRequest(new { message = "Tipo de entrega inválido. Use 'Domicilio' o 'RecogerEnTienda'" });

            var opcion = new OpcionEntrega
            {
                VendedorId = vendedorId.Value,
                Nombre = request.Nombre,
                Descripcion = request.Descripcion,
                Tipo = tipo,
                Activa = request.Activa
            };

            _context.OpcionesEntrega.Add(opcion);
            await _context.SaveChangesAsync();

            return Ok(Mapear(opcion));
        }

        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> Actualizar(Guid id, [FromBody] OpcionEntregaRequest request)
        {
            var vendedorId = VendedorActual();
            var opcion = await _context.OpcionesEntrega.FindAsync(id);

            if (opcion == null) return NotFound();
            if (vendedorId == null || opcion.VendedorId != vendedorId.Value) return Forbid();

            if (!Enum.TryParse<TipoEntrega>(request.Tipo, out var tipo))
                return BadRequest(new { message = "Tipo de entrega inválido" });

            opcion.Nombre = request.Nombre;
            opcion.Descripcion = request.Descripcion;
            opcion.Tipo = tipo;
            opcion.Activa = request.Activa;

            await _context.SaveChangesAsync();

            return Ok(Mapear(opcion));
        }

        [HttpDelete("{id}")]
        [Authorize]
        public async Task<IActionResult> Eliminar(Guid id)
        {
            var vendedorId = VendedorActual();
            var opcion = await _context.OpcionesEntrega.FindAsync(id);

            if (opcion == null) return NotFound();
            if (vendedorId == null || opcion.VendedorId != vendedorId.Value) return Forbid();

            _context.OpcionesEntrega.Remove(opcion);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [HttpPatch("{id}/toggle")]
        [Authorize]
        public async Task<IActionResult> Toggle(Guid id)
        {
            var vendedorId = VendedorActual();
            var opcion = await _context.OpcionesEntrega.FindAsync(id);

            if (opcion == null) return NotFound();
            if (vendedorId == null || opcion.VendedorId != vendedorId.Value) return Forbid();

            opcion.Activa = !opcion.Activa;
            await _context.SaveChangesAsync();

            return Ok(new { activa = opcion.Activa });
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        /// <summary>Id del vendedor que inició sesión (claim del token), o null.</summary>
        private Guid? VendedorActual() =>
            Guid.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                out var id) ? id : (Guid?)null;

        private static OpcionEntregaResponse Mapear(OpcionEntrega o) => new()
        {
            Id = o.Id,
            Nombre = o.Nombre,
            Descripcion = o.Descripcion,
            Tipo = o.Tipo.ToString(),
            Activa = o.Activa
        };
    }
}
