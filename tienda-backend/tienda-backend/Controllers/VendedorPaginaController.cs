using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Infra;
using tienda_backend.Models;

namespace tienda_backend.Controllers
{
    /// <summary>
    /// La página pública de un vendedor y el perfil que lee el bot.
    ///
    /// Van juntos porque leen lo mismo, y separados del perfil editable porque
    /// aquí no hay sesión: uno lo abre cualquiera desde la tienda y el otro lo
    /// llama el bot con su llave.
    /// </summary>
    [ApiController]
    public class VendedorPaginaController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly IConfiguration _config;

        public VendedorPaginaController(AppDbContext db, IConfiguration config)
        {
            _db = db;
            _config = config;
        }

        /// <summary>
        /// GET /api/tienda/vendedor/abarrotes-lupita
        ///
        /// Público. No devuelve email ni número de aviso.
        /// </summary>
        [HttpGet("api/tienda/vendedor/{slug}")]
        public async Task<ActionResult<VendedorPaginaResponse>> Pagina(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug)) return NotFound();

            var limpio = slug.Trim().ToLowerInvariant();

            var vendedor = await _db.Vendedores
                .Include(v => v.Locales)
                .FirstOrDefaultAsync(v => v.Slug == limpio && v.Activo);

            if (vendedor is null) return NotFound();

            var productos = await _db.Productos
                .CountAsync(p => p.VendedorId == vendedor.Id);

            return new VendedorPaginaResponse
            {
                Id = vendedor.Id,
                Nombre = vendedor.Nombre,
                Slug = vendedor.Slug ?? limpio,
                Descripcion = vendedor.Descripcion,
                LogoUrl = vendedor.LogoUrl,
                AnioInicio = vendedor.AnioInicio,
                Antiguedad = Perfiles.Antiguedad(vendedor),
                WhatsappNumero = Telefono.ConLada(vendedor.WhatsappNumero),
                HaceEntregas = vendedor.HaceEntregas,
                ZonaEntrega = vendedor.ZonaEntrega,
                RadioEntregaKm = vendedor.RadioEntregaKm,
                CostoEntrega = vendedor.CostoEntrega,
                PedidoMinimo = vendedor.PedidoMinimo,
                HorariosEntrega = Horarios.Leer(vendedor.HorariosEntregaJson)
                    .Select(HorarioDiaDto.De).ToList(),
                FormasPago = Perfiles.FormasPago(vendedor),

                // Solo los locales activos: uno apagado no se perdió, pero no
                // tiene por qué aparecerle al cliente.
                Locales = vendedor.Locales
                    .Where(l => l.Activo)
                    .OrderBy(l => l.Orden)
                    .Select(LocalResponse.De)
                    .ToList(),

                TotalProductos = productos
            };
        }

        /// <summary>
        /// GET /api/perfil-bot/{instancia}
        ///
        /// Solo para el bot, con X-Bot-Key. Trae todo el perfil en una llamada
        /// para que no tenga que pedir tres cosas por cada pregunta del cliente.
        /// </summary>
        [HttpGet("api/perfil-bot/{instancia}")]
        public async Task<ActionResult<PerfilBotResponse>> ParaBot(string instancia)
        {
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();
            if (string.IsNullOrWhiteSpace(instancia)) return NotFound();

            var nombre = instancia.Trim();

            var vendedor = await _db.Vendedores
                .Include(v => v.Locales)
                .FirstOrDefaultAsync(v => v.EvolutionInstance == nombre && v.Activo);

            return vendedor is null ? NotFound() : Armar(vendedor);
        }

        /// <summary>
        /// GET /api/perfil-bot/por-vendedor/{vendedorId}
        ///
        /// Lo mismo, pero por id. Existe porque el bot ya resolvió el vendedor
        /// cuando llega aquí, y así no tiene que arrastrar el nombre de la
        /// instancia hasta el punto donde arma la respuesta.
        /// </summary>
        [HttpGet("api/perfil-bot/por-vendedor/{vendedorId:guid}")]
        public async Task<ActionResult<PerfilBotResponse>> ParaBotPorId(Guid vendedorId)
        {
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();

            var vendedor = await _db.Vendedores
                .Include(v => v.Locales)
                .FirstOrDefaultAsync(v => v.Id == vendedorId && v.Activo);

            return vendedor is null ? NotFound() : Armar(vendedor);
        }

        private static PerfilBotResponse Armar(Vendedor vendedor)
        {
            return new PerfilBotResponse
            {
                VendedorId = vendedor.Id,
                Nombre = vendedor.Nombre,
                Slug = vendedor.Slug,
                Descripcion = vendedor.Descripcion,
                AnioInicio = vendedor.AnioInicio,
                HaceEntregas = vendedor.HaceEntregas,
                ZonaEntrega = vendedor.ZonaEntrega,
                RadioEntregaKm = vendedor.RadioEntregaKm,
                CostoEntrega = vendedor.CostoEntrega,
                PedidoMinimo = vendedor.PedidoMinimo,
                HorariosEntrega = Horarios.Leer(vendedor.HorariosEntregaJson)
                    .Select(HorarioDiaDto.De).ToList(),
                FormasPago = Perfiles.FormasPago(vendedor),
                Locales = vendedor.Locales
                    .Where(l => l.Activo)
                    .OrderBy(l => l.Orden)
                    .Select(LocalResponse.De)
                    .ToList(),
                PerfilCompleto = vendedor.PerfilCompleto
            };
        }
    }
}
