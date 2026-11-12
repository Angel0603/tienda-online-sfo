using System.Text.RegularExpressions;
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
    /// Panel de administración: alta de vendedores con su instancia de WhatsApp,
    /// QR para vincular el teléfono, y activar o desactivar.
    /// Todo exige el rol Admin en el token.
    /// </summary>
    [ApiController]
    [Route("api/admin/vendedores")]
    [Authorize(Roles = nameof(RolUsuario.Admin))]
    public class AdminVendedoresController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly EvolutionService _evolution;
        private readonly ILogger<AdminVendedoresController> _log;

        public AdminVendedoresController(
            AppDbContext context,
            EvolutionService evolution,
            ILogger<AdminVendedoresController> log)
        {
            _context = context;
            _evolution = evolution;
            _log = log;
        }

        /// <summary>Lista de vendedores con su estado de conexión en WhatsApp.</summary>
        [HttpGet]
        public async Task<IActionResult> GetTodos(CancellationToken ct)
        {
            var vendedores = await _context.Vendedores
                .OrderBy(v => v.Nombre)
                .ToListAsync(ct);

            var respuesta = new List<VendedorAdminResponse>(vendedores.Count);
            foreach (var v in vendedores)
                respuesta.Add(await MapearAsync(v, consultarEstado: true, ct));

            return Ok(respuesta);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetPorId(Guid id, CancellationToken ct)
        {
            var vendedor = await _context.Vendedores.FindAsync(new object[] { id }, ct);
            if (vendedor == null) return NotFound();
            return Ok(await MapearAsync(vendedor, consultarEstado: true, ct));
        }

        /// <summary>
        /// Da de alta un vendedor y le crea su instancia de Evolution con el webhook puesto.
        /// Si Evolution falla, no se guarda el vendedor: así no quedan cuentas a medias.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] CrearVendedorRequest request, CancellationToken ct)
        {
            var telefono = Telefono.NormalizarMx(request.WhatsappNumero);
            if (telefono == null)
                return BadRequest(new { message = "El número de WhatsApp no es válido." });

            // El de avisos es opcional, pero si viene tiene que ser un número válido
            string? aviso = null;
            if (!string.IsNullOrWhiteSpace(request.NumeroAviso))
            {
                aviso = Telefono.NormalizarMx(request.NumeroAviso);
                if (aviso == null)
                    return BadRequest(new { message = "El número de avisos no es válido." });
            }

            var email = request.Email.Trim().ToLowerInvariant();
            if (await _context.Vendedores.AnyAsync(v => v.Email == email, ct))
                return BadRequest(new { message = "El correo ya está registrado." });

            var instancia = NormalizarInstancia(
                string.IsNullOrWhiteSpace(request.EvolutionInstance)
                    ? request.Nombre
                    : request.EvolutionInstance);

            if (instancia.Length < 3)
                return BadRequest(new { message = "El nombre de la instancia es demasiado corto." });

            if (await _context.Vendedores.AnyAsync(v => v.EvolutionInstance == instancia, ct))
                return BadRequest(new { message = $"Ya hay un vendedor con la instancia «{instancia}»." });

            string? qr;
            try
            {
                qr = await _evolution.CrearInstanciaAsync(instancia, ct);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Falló el alta en Evolution de la instancia {Instancia}", instancia);
                return StatusCode(StatusCodes.Status502BadGateway, new
                {
                    message = "No se pudo crear la instancia de WhatsApp. El vendedor no se dio de alta."
                });
            }

            var vendedor = new Vendedor
            {
                Nombre = request.Nombre.Trim(),
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                WhatsappNumero = telefono,
                NumeroAviso = aviso,
                EvolutionInstance = instancia,
                Rol = request.EsAdmin ? RolUsuario.Admin : RolUsuario.Vendedor,
                Activo = true
            };

            _context.Vendedores.Add(vendedor);

            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                // Deshacer la instancia para no dejarla huérfana en Evolution
                _log.LogError(ex, "No se guardó el vendedor; se borra la instancia {Instancia}", instancia);
                await _evolution.EliminarInstanciaAsync(instancia, ct);
                return BadRequest(new { message = "No se pudo guardar el vendedor." });
            }

            var respuesta = await MapearAsync(vendedor, consultarEstado: false, ct);
            respuesta.EstadoWhatsapp = "connecting";

            return CreatedAtAction(nameof(GetPorId), new { id = vendedor.Id }, new
            {
                vendedor = respuesta,
                qr,
                aviso = "Pídele al vendedor que escanee este QR desde su WhatsApp. " +
                        "Si expira, vuelve a pedirlo con el botón de QR."
            });
        }

        /// <summary>QR para vincular (o volver a vincular) el teléfono del vendedor.</summary>
        [HttpGet("{id}/qr")]
        public async Task<IActionResult> ObtenerQr(Guid id, CancellationToken ct)
        {
            var vendedor = await _context.Vendedores.FindAsync(new object[] { id }, ct);
            if (vendedor == null) return NotFound();
            if (string.IsNullOrWhiteSpace(vendedor.EvolutionInstance))
                return BadRequest(new { message = "Este vendedor no tiene instancia de WhatsApp." });

            var estado = await _evolution.ObtenerEstadoAsync(vendedor.EvolutionInstance, ct);
            if (estado == "open")
                return Ok(new QrResponse { Qr = null, Estado = estado });

            var qr = await _evolution.ObtenerQrAsync(vendedor.EvolutionInstance, ct);
            return Ok(new QrResponse { Qr = qr, Estado = estado });
        }

        /// <summary>
        /// Vuelve a registrar el webhook de este vendedor. Útil en desarrollo:
        /// con ngrok gratis la URL cambia en cada reinicio y hay que reregistrarla.
        /// </summary>
        [HttpPost("{id}/webhook")]
        public async Task<IActionResult> ReregistrarWebhook(Guid id, CancellationToken ct)
        {
            var vendedor = await _context.Vendedores.FindAsync(new object[] { id }, ct);
            if (vendedor == null) return NotFound();
            if (string.IsNullOrWhiteSpace(vendedor.EvolutionInstance))
                return BadRequest(new { message = "Este vendedor no tiene instancia de WhatsApp." });

            try
            {
                await _evolution.RegistrarWebhookAsync(vendedor.EvolutionInstance, ct);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "No se pudo reregistrar el webhook de {Instancia}", vendedor.EvolutionInstance);
                return StatusCode(StatusCodes.Status502BadGateway,
                    new { message = "Evolution no aceptó el webhook." });
            }

            return Ok(new { message = "Webhook registrado." });
        }

        /// <summary>Reregistra el webhook de todos los vendedores activos de una vez.</summary>
        [HttpPost("webhooks")]
        public async Task<IActionResult> ReregistrarTodos(CancellationToken ct)
        {
            var instancias = await _context.Vendedores
                .Where(v => v.Activo && v.EvolutionInstance != null)
                .Select(v => v.EvolutionInstance!)
                .ToListAsync(ct);

            var ok = new List<string>();
            var fallaron = new List<string>();

            foreach (var instancia in instancias)
            {
                try
                {
                    await _evolution.RegistrarWebhookAsync(instancia, ct);
                    ok.Add(instancia);
                }
                catch (Exception ex)
                {
                    _log.LogError(ex, "Falló el webhook de {Instancia}", instancia);
                    fallaron.Add(instancia);
                }
            }

            return Ok(new { registrados = ok, fallaron });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Actualizar(
            Guid id, [FromBody] ActualizarVendedorRequest request, CancellationToken ct)
        {
            var vendedor = await _context.Vendedores.FindAsync(new object[] { id }, ct);
            if (vendedor == null) return NotFound();

            var telefono = Telefono.NormalizarMx(request.WhatsappNumero);
            if (telefono == null)
                return BadRequest(new { message = "El número de WhatsApp no es válido." });

            // Vacío borra el número de avisos: el vendedor pasa a atender desde
            // el mismo WhatsApp del negocio.
            string? aviso = null;
            if (!string.IsNullOrWhiteSpace(request.NumeroAviso))
            {
                aviso = Telefono.NormalizarMx(request.NumeroAviso);
                if (aviso == null)
                    return BadRequest(new { message = "El número de avisos no es válido." });
            }

            vendedor.Nombre = request.Nombre.Trim();
            vendedor.WhatsappNumero = telefono;
            vendedor.NumeroAviso = aviso;
            await _context.SaveChangesAsync(ct);

            return Ok(await MapearAsync(vendedor, consultarEstado: false, ct));
        }

        /// <summary>
        /// Activa o desactiva. Desactivado: no sale en la tienda y el bot no atiende
        /// su instancia. Además se cierra la sesión de WhatsApp para que deje de recibir.
        /// Los pedidos y productos no se tocan.
        /// </summary>
        [HttpPatch("{id}/activo")]
        public async Task<IActionResult> CambiarActivo(
            Guid id, [FromBody] CambiarActivoRequest request, CancellationToken ct)
        {
            var vendedor = await _context.Vendedores.FindAsync(new object[] { id }, ct);
            if (vendedor == null) return NotFound();

            if (!request.Activo && EsElMismo(vendedor.Id))
                return BadRequest(new { message = "No puedes desactivar tu propia cuenta." });

            vendedor.Activo = request.Activo;
            await _context.SaveChangesAsync(ct);

            if (!request.Activo && !string.IsNullOrWhiteSpace(vendedor.EvolutionInstance))
                await _evolution.DesconectarAsync(vendedor.EvolutionInstance, ct);

            return Ok(await MapearAsync(vendedor, consultarEstado: false, ct));
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        private bool EsElMismo(Guid id) =>
            Guid.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
                out var actual) && actual == id;

        private async Task<VendedorAdminResponse> MapearAsync(
            Vendedor v, bool consultarEstado, CancellationToken ct)
        {
            var estado = "sin-instancia";
            if (!string.IsNullOrWhiteSpace(v.EvolutionInstance))
            {
                estado = consultarEstado
                    ? await _evolution.ObtenerEstadoAsync(v.EvolutionInstance, ct)
                    : "desconocido";
            }

            return new VendedorAdminResponse
            {
                Id = v.Id,
                Nombre = v.Nombre,
                Email = v.Email,
                WhatsappNumero = v.WhatsappNumero,
                NumeroAviso = v.NumeroAviso ?? string.Empty,
                EvolutionInstance = v.EvolutionInstance,
                Rol = v.Rol.ToString(),
                Activo = v.Activo,
                CreadoEn = v.CreadoEn,
                EstadoWhatsapp = estado
            };
        }

        /// <summary>Convierte un nombre en un identificador apto para Evolution:
        /// minúsculas, sin acentos, con guiones y sin caracteres raros.</summary>
        private static string NormalizarInstancia(string texto)
        {
            var sinAcentos = texto.Trim().ToLowerInvariant()
                .Replace('á', 'a').Replace('é', 'e').Replace('í', 'i')
                .Replace('ó', 'o').Replace('ú', 'u').Replace('ñ', 'n');

            var limpio = Regex.Replace(sinAcentos, @"[^a-z0-9]+", "-").Trim('-');
            return limpio.Length > 60 ? limpio[..60].Trim('-') : limpio;
        }
    }
}
