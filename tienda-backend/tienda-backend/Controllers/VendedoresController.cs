using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Infra;

namespace tienda_backend.Controllers
{
    /// <summary>
    /// Endpoints de vendedores que no son de administración: el listado público que
    /// usa la tienda para los botones de WhatsApp, y la resolución por instancia
    /// que usa el bot para saber a nombre de quién está atendiendo.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class VendedoresController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;

        public VendedoresController(AppDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        /// <summary>Vendedores activos. Público: solo nombre y número, nada más.</summary>
        [HttpGet]
        public async Task<IActionResult> GetActivos()
        {
            var vendedores = await _context.Vendedores
                .Where(v => v.Activo)
                .OrderBy(v => v.Nombre)
                .Select(v => new VendedorPublicoResponse
                {
                    Id = v.Id,
                    Nombre = v.Nombre,
                    WhatsappNumero = v.WhatsappNumero,
                    HaceEntregas = v.HaceEntregas,
                    PedidoMinimo = v.PedidoMinimo
                })
                .ToListAsync();

            return Ok(vendedores);
        }

        /// <summary>
        /// El bot manda la instancia que vino en data.instance del webhook y recibe
        /// de vuelta el vendedor dueño de esa instancia. Protegido con X-Bot-Key.
        /// </summary>
        [HttpGet("por-instancia/{instancia}")]
        public async Task<IActionResult> GetPorInstancia(string instancia)
        {
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();

            var vendedor = await _context.Vendedores
                .FirstOrDefaultAsync(v => v.EvolutionInstance == instancia);

            if (vendedor == null || !vendedor.Activo)
                return NotFound(new { message = "No hay un vendedor activo para esa instancia" });

            return Ok(new VendedorPorInstanciaResponse
            {
                Id = vendedor.Id,
                Nombre = vendedor.Nombre,
                Instancia = instancia,
                // Vacío cuando no hay a quién avisar: el vendedor atiende desde el
                // mismo WhatsApp del negocio, así que el bot no manda nada y el
                // chat del cliente ya le queda a la vista.
                NumeroAviso = vendedor.NumeroAvisoEfectivo ?? string.Empty,
                Activo = vendedor.Activo
            });
        }
    }
}
