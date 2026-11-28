using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Infra;
using tienda_backend.Models;
using tienda_backend.Services;

namespace tienda_backend.Controllers
{
    /// <summary>
    /// El perfil del vendedor que está con sesión abierta, y sus locales.
    ///
    /// Nunca recibe un id de vendedor: siempre trabaja sobre el del token. Así
    /// no hay forma de editar el perfil de otro aunque se adivine su id.
    /// </summary>
    [ApiController]
    [Route("api/perfil")]
    [Authorize]
    public class PerfilController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly BotService _bot;
        private readonly ImagenesCloudinaryService _imagenes;
        private readonly EnlacesMapaService _mapas;
        private readonly OpcionesEntregaSync _entregas;
        private readonly ILogger<PerfilController> _log;

        public PerfilController(
            AppDbContext db,
            BotService bot,
            ImagenesCloudinaryService imagenes,
            EnlacesMapaService mapas,
            OpcionesEntregaSync entregas,
            ILogger<PerfilController> log)
        {
            _db = db;
            _bot = bot;
            _imagenes = imagenes;
            _mapas = mapas;
            _entregas = entregas;
            _log = log;
        }

        // ── Perfil ────────────────────────────────────────────────────────────

        [HttpGet]
        public async Task<ActionResult<PerfilResponse>> Obtener()
        {
            var id = VendedorDelToken();
            if (id is null) return Unauthorized();

            var vendedor = await _db.Vendedores
                .Include(v => v.Locales)
                .FirstOrDefaultAsync(v => v.Id == id.Value);

            if (vendedor is null) return NotFound();

            return PerfilResponse.De(vendedor);
        }

        [HttpPut]
        public async Task<ActionResult<PerfilResponse>> Guardar(GuardarPerfilRequest req)
        {
            var id = VendedorDelToken();
            if (id is null) return Unauthorized();

            var vendedor = await _db.Vendedores
                .Include(v => v.Locales)
                .FirstOrDefaultAsync(v => v.Id == id.Value);

            if (vendedor is null) return NotFound();

            // Se recuerda el logo anterior para borrarlo si cambió. Se borra
            // después de guardar: si el guardado falla, la imagen sigue siendo
            // la buena y no hay que haberla destruido.
            var logoAnterior = vendedor.LogoUrl;

            vendedor.Descripcion = (req.Descripcion ?? string.Empty).Trim();
            vendedor.AnioInicio = req.AnioInicio;
            vendedor.LogoUrl = (req.LogoUrl ?? string.Empty).Trim();

            var (aviso, errorAviso) = LeerNumeroAviso(req.NumeroAviso);
            if (errorAviso != null) return BadRequest(new { error = errorAviso });

            vendedor.NumeroAviso = aviso;

            vendedor.HaceEntregas = req.HaceEntregas;
            vendedor.ZonaEntrega = (req.ZonaEntrega ?? string.Empty).Trim();

            // 0 o negativo es "sin límite", igual que vacío: así el vendedor
            // puede quitar el radio borrando el campo sin tener que entender
            // la diferencia entre cero y nada.
            vendedor.RadioEntregaKm = req.RadioEntregaKm > 0 ? req.RadioEntregaKm : null;
            vendedor.CostoEntrega = (req.CostoEntrega ?? string.Empty).Trim();
            vendedor.PedidoMinimo = req.PedidoMinimo;
            vendedor.HorariosEntregaJson = SerializarHorarios(req.HorariosEntrega);

            vendedor.AceptaEfectivo = req.AceptaEfectivo;
            vendedor.AceptaTransferencia = req.AceptaTransferencia;
            vendedor.AceptaTarjeta = req.AceptaTarjeta;

            // El slug se genera la primera vez y ya no se vuelve a tocar: va en
            // la URL de su página y cambiarlo rompería enlaces compartidos.
            if (string.IsNullOrWhiteSpace(vendedor.Slug))
                vendedor.Slug = await GenerarSlugAsync(vendedor.Nombre);

            await _db.SaveChangesAsync();

            // Activar o apagar el reparto cambia lo que el bot le ofrece al
            // cliente al cerrar el pedido
            await _entregas.SincronizarAsync(vendedor.Id);

            await _bot.OlvidarPerfilAsync(vendedor.Id);
            await _imagenes.BorrarSiCambioAsync(logoAnterior, vendedor.LogoUrl);

            return PerfilResponse.De(vendedor);
        }

        // ── Locales ───────────────────────────────────────────────────────────

        [HttpPost("locales")]
        public async Task<ActionResult<LocalResponse>> CrearLocal(LocalRequest req)
        {
            var id = VendedorDelToken();
            if (id is null) return Unauthorized();

            if (!await _db.Vendedores.AnyAsync(v => v.Id == id.Value))
                return NotFound();

            var local = new LocalVendedor { VendedorId = id.Value };

            var (ok, error) = await AplicarAsync(req, local);
            if (!ok) return BadRequest(new { error });

            // Si no mandaron orden, va al final
            if (req.Orden == 0)
                local.Orden = await _db.LocalesVendedor
                    .Where(l => l.VendedorId == id.Value)
                    .CountAsync();

            _db.LocalesVendedor.Add(local);
            await _db.SaveChangesAsync();

            await _entregas.SincronizarAsync(local.VendedorId);
            await _bot.OlvidarPerfilAsync(local.VendedorId);

            return CreatedAtAction(nameof(ObtenerLocal), new { localId = local.Id },
                                   LocalResponse.De(local));
        }

        [HttpGet("locales/{localId:guid}")]
        public async Task<ActionResult<LocalResponse>> ObtenerLocal(Guid localId)
        {
            var local = await MiLocalAsync(localId);
            if (local is null) return NotFound();

            return LocalResponse.De(local);
        }

        [HttpPut("locales/{localId:guid}")]
        public async Task<ActionResult<LocalResponse>> ActualizarLocal(Guid localId, LocalRequest req)
        {
            var local = await MiLocalAsync(localId);
            if (local is null) return NotFound();

            var fotoAnterior = local.FotoUrl;

            var (ok, error) = await AplicarAsync(req, local);
            if (!ok) return BadRequest(new { error });

            await _db.SaveChangesAsync();

            await _entregas.SincronizarAsync(local.VendedorId);
            await _bot.OlvidarPerfilAsync(local.VendedorId);
            await _imagenes.BorrarSiCambioAsync(fotoAnterior, local.FotoUrl);

            return LocalResponse.De(local);
        }

        [HttpDelete("locales/{localId:guid}")]
        public async Task<IActionResult> EliminarLocal(Guid localId)
        {
            var local = await MiLocalAsync(localId);
            if (local is null) return NotFound();

            var foto = local.FotoUrl;

            _db.LocalesVendedor.Remove(local);
            await _db.SaveChangesAsync();

            // La opción de ese local se desactiva, no se borra: los pedidos que
            // la usaron conservan su dato
            await _entregas.SincronizarAsync(local.VendedorId);
            await _bot.OlvidarPerfilAsync(local.VendedorId);

            // El local ya no existe, así que su foto no la usa nadie
            await _imagenes.BorrarPorUrlAsync(foto);

            return NoContent();
        }

        // ── Interno ───────────────────────────────────────────────────────────

        /// <summary>
        /// El local solo si es de quien pide. Devolver NotFound y no Forbid es a
        /// propósito: así no se puede averiguar qué ids existen.
        /// </summary>
        private async Task<LocalVendedor?> MiLocalAsync(Guid localId)
        {
            var id = VendedorDelToken();
            if (id is null) return null;

            return await _db.LocalesVendedor
                .FirstOrDefaultAsync(l => l.Id == localId && l.VendedorId == id.Value);
        }

        /// <summary>
        /// Pasa el request al local, resolviendo el enlace del mapa.
        ///
        /// Es asíncrono porque un enlace corto de Google obliga a salir a la red
        /// para seguir su redirección.
        /// </summary>
        private async Task<(bool Ok, string Error)> AplicarAsync(LocalRequest req, LocalVendedor local)
        {
            local.Nombre = (req.Nombre ?? string.Empty).Trim();
            local.Direccion = (req.Direccion ?? string.Empty).Trim();
            local.Referencia = (req.Referencia ?? string.Empty).Trim();
            local.Encargado = (req.Encargado ?? string.Empty).Trim();
            local.FotoUrl = (req.FotoUrl ?? string.Empty).Trim();
            local.Activo = req.Activo;
            local.HorariosJson = SerializarHorarios(req.Horarios);

            if (req.Orden > 0) local.Orden = req.Orden;

            if (string.IsNullOrWhiteSpace(local.Nombre))
                return (false, "Ponle un nombre al local.");

            // Coordenadas explícitas ganan sobre el enlace: la pantalla puede
            // dejar que el vendedor arrastre el punto en el mapa.
            if (req.Latitud.HasValue && req.Longitud.HasValue)
            {
                if (req.Latitud is < -90 or > 90 || req.Longitud is < -180 or > 180)
                    return (false, "Las coordenadas están fuera de rango.");

                local.Latitud = req.Latitud;
                local.Longitud = req.Longitud;
                return (true, string.Empty);
            }

            if (!string.IsNullOrWhiteSpace(req.MapaUrl))
            {
                // Resuelve también los enlaces cortos de "Compartir", que son los
                // que manda cualquiera desde el teléfono
                var punto = await _mapas.ResolverAsync(req.MapaUrl);

                if (punto is null)
                {
                    Mapas.Leer(req.MapaUrl, out var motivo);
                    return (false, string.IsNullOrWhiteSpace(motivo)
                        ? "No pude sacar la ubicación de ese enlace."
                        : motivo);
                }

                local.Latitud = punto.Value.Lat;
                local.Longitud = punto.Value.Lng;
                return (true, string.Empty);
            }

            // Sin enlace ni coordenadas se guarda sin punto en el mapa: un local
            // sin ubicación exacta sigue sirviendo, y Pendientes lo señala.
            local.Latitud = null;
            local.Longitud = null;

            return (true, string.Empty);
        }

        /// <summary>
        /// Deja el número de avisos en diez dígitos, o null si viene vacío.
        ///
        /// Vacío es una respuesta válida y frecuente: quien atiende desde el
        /// mismo WhatsApp del negocio no necesita segundo número, y ahí los
        /// avisos no se mandan porque el bot se los estaría enviando a sí mismo.
        /// </summary>
        private static (string? numero, string? error) LeerNumeroAviso(string? crudo)
        {
            var digitos = new string((crudo ?? string.Empty).Where(char.IsDigit).ToArray());

            if (digitos.Length == 0) return (null, null);

            // Las mismas formas que acepta el resto del sistema: +52, el 1 de
            // móvil y los prefijos viejos
            if (digitos.Length > 10 && (digitos.StartsWith("044") || digitos.StartsWith("045")))
                digitos = digitos[3..];
            else if (digitos.Length > 10 && digitos.StartsWith("01"))
                digitos = digitos[2..];

            if (digitos.Length == 13 && digitos.StartsWith("521")) digitos = digitos[3..];
            else if (digitos.Length == 12 && digitos.StartsWith("52")) digitos = digitos[2..];
            else if (digitos.Length == 11 && digitos.StartsWith("1")) digitos = digitos[1..];

            if (digitos.Length != 10)
                return (null, "El número para avisos debe tener 10 dígitos.");

            return (digitos, null);
        }

        private static string SerializarHorarios(List<HorarioDiaDto>? dtos)
        {
            // Siempre se guardan los siete días, aunque lleguen menos: así nada
            // más adelante tiene que adivinar qué pasa con un día ausente.
            var dias = (dtos ?? new List<HorarioDiaDto>())
                .Select(d => d.AModelo())
                .ToList();

            var completos = Enumerable.Range(0, 7)
                .Select(d => dias.FirstOrDefault(h => h.Dia == d)
                             ?? new HorarioDia { Dia = d, Abierto = false })
                .ToList();

            return Horarios.Escribir(completos);
        }

        private async Task<string> GenerarSlugAsync(string nombre)
        {
            var tomados = await _db.Vendedores
                .Where(v => v.Slug != null)
                .Select(v => v.Slug!)
                .ToListAsync();

            var set = tomados.ToHashSet(StringComparer.OrdinalIgnoreCase);

            return Slugs.GenerarUnico(nombre, s => set.Contains(s));
        }

        private Guid? VendedorDelToken()
        {
            var bruto = User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? User.FindFirstValue("sub")
                        ?? User.FindFirstValue("id");

            return Guid.TryParse(bruto, out var id) ? id : null;
        }
    }
}
