using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Models;

namespace tienda_backend.Controllers
{
    /// <summary>
    /// Opciones de entrega. SOLO LECTURA.
    ///
    /// Ya no se capturan a mano: las genera OpcionesEntregaSync a partir del
    /// perfil del vendedor, con una opción de domicilio si tiene el reparto
    /// activado y una por cada local activo. Antes había una pantalla para
    /// escribirlas, y eran los mismos datos que los locales, escritos dos veces.
    /// </summary>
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

            // Por Orden y no por nombre: el domicilio va primero y los locales
            // en el orden en que el vendedor los acomodó en su perfil
            var opciones = await query
                .OrderBy(o => o.Orden)
                .ThenBy(o => o.Nombre)
                .Select(o => new OpcionEntregaResponse
                {
                    Id = o.Id,
                    Nombre = o.Nombre,
                    Descripcion = o.Descripcion,
                    Tipo = o.Tipo.ToString(),
                    Activa = o.Activa,
                    LocalId = o.LocalId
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
                .OrderBy(o => o.Orden)
                .Select(o => new OpcionEntregaResponse
                {
                    Id = o.Id,
                    Nombre = o.Nombre,
                    Descripcion = o.Descripcion,
                    Tipo = o.Tipo.ToString(),
                    Activa = o.Activa,
                    LocalId = o.LocalId
                })
                .ToListAsync();

            return Ok(opciones);
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        /// <summary>Id del vendedor que inició sesión (claim del token), o null.</summary>
        private Guid? VendedorActual() =>
            Guid.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                out var id) ? id : (Guid?)null;
    }
}
