using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using tienda_backend.DTOs;
using tienda_backend.Hubs;
using tienda_backend.Infra;
using tienda_backend.Services;

namespace tienda_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PedidosController : ControllerBase
    {
        private readonly PedidoService _pedidoService;
        private readonly IHubContext<PedidosHub> _hubContext;
        private readonly IConfiguration _config;

        public PedidosController(PedidoService pedidoService, IHubContext<PedidosHub> hubContext,
            IConfiguration config)
        {
            _pedidoService = pedidoService;
            _hubContext = hubContext;
            _config = config;
        }

        [HttpGet("vendedor/{vendedorId}")]
        [Authorize]
        public async Task<IActionResult> GetByVendedor(Guid vendedorId)
        {
            // Cada vendedor solo puede ver su propia lista
            if (VendedorActual() != vendedorId) return Forbid();

            var pedidos = await _pedidoService.GetByVendedorAsync(vendedorId);
            return Ok(pedidos);
        }

        [HttpGet("{id}")]
        [Authorize]
        public async Task<IActionResult> GetById(Guid id)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var pedido = await _pedidoService.GetByIdDeVendedorAsync(id, vendedorId.Value);
            if (pedido == null) return NotFound();
            return Ok(pedido);
        }

        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] CrearPedidoRequest request)
        {
            // Solo el bot puede crear pedidos (lleva la clave compartida en X-Bot-Key)
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();

            var error = ValidarPedido(request);
            if (error != null) return BadRequest(new { message = error });

            // El servicio comprueba además que los productos y la opción de entrega
            // sean de ese vendedor: con varios vendedores eso ya no se da por hecho.
            var (pedido, errorNegocio) = await _pedidoService.CrearAsync(request);
            if (pedido == null) return BadRequest(new { message = errorNegocio });

            // Notificar al vendedor en tiempo real via SignalR
            await _hubContext.Clients
                .Group(request.VendedorId.ToString())
                .SendAsync("NuevoPedido", pedido);

            return CreatedAtAction(nameof(GetById), new { id = pedido.Id }, pedido);
        }

        [HttpPatch("{id}/estado")]
        [Authorize]
        public async Task<IActionResult> ActualizarEstado(Guid id, [FromBody] ActualizarEstadoRequest request)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var pedido = await _pedidoService.ActualizarEstadoDeVendedorAsync(id, request.Estado, vendedorId.Value);
            if (pedido == null) return NotFound();
            return Ok(pedido);
        }

        // Público, pero exige los últimos 4 dígitos del WhatsApp del cliente y tiene límite de intentos
        [HttpGet("consultar/{numeroPedido}")]
        [EnableRateLimiting("consulta-pedido")]
        public async Task<IActionResult> ConsultarPorNumero(int numeroPedido, [FromQuery] string? telefono)
        {
            var pedido = await _pedidoService.ConsultarPublicoAsync(numeroPedido, telefono);
            if (pedido == null)
                return NotFound(new { message = "No encontramos un pedido con esos datos" });
            return Ok(pedido);
        }

        /// <summary>
        /// El cliente corrige sus datos de entrega desde la consulta pública.
        ///
        /// Exige el código del enlace que el bot le mandó por WhatsApp, no el
        /// número de pedido con los cuatro dígitos: eso son diez mil
        /// combinaciones, y aquí lo que está en juego es desviar una entrega.
        ///
        /// El vendedor se entera siempre: por WhatsApp si tiene número de
        /// avisos, y en su panel en todo caso.
        /// </summary>
        [HttpPut("consulta/{codigo}/entrega")]
        [EnableRateLimiting("consulta-pedido")]
        public async Task<IActionResult> CambiarEntrega(
            string codigo,
            [FromBody] CambiarEntregaRequest request)
        {
            var (pedido, vendedorId, error) = await _pedidoService.CambiarEntregaPublicoAsync(
                codigo, request);

            if (pedido == null) return BadRequest(new { message = error });

            // El panel se entera sin recargar. Va después de guardar: si el
            // guardado fallara, el vendedor habría visto un cambio que no existe.
            await _hubContext.Clients
                .Group(vendedorId.ToString())
                .SendAsync("PedidoActualizado", pedido);

            return Ok(pedido);
        }

        /// <summary>
        /// El pedido por el código de su enlace. Es el camino normal: el
        /// cliente toca el enlace de WhatsApp y no teclea nada.
        /// </summary>
        [HttpGet("consulta/{codigo}")]
        [EnableRateLimiting("consulta-pedido")]
        public async Task<IActionResult> ConsultarPorCodigo(string codigo)
        {
            var pedido = await _pedidoService.ConsultarPorCodigoAsync(codigo);

            if (pedido == null)
                return NotFound(new { message = "Ese enlace no corresponde a ningún pedido." });

            return Ok(pedido);
        }

        [HttpPost("{id}/avisos")]
        [Authorize]
        public async Task<IActionResult> CrearAviso(Guid id, [FromBody] CrearAvisoRequest request)
        {
            var mensaje = request.Mensaje?.Trim() ?? "";
            if (mensaje.Length < 3 || mensaje.Length > 500)
                return BadRequest(new { message = "El mensaje debe tener entre 3 y 500 caracteres." });

            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var (aviso, enviado) = await _pedidoService.CrearAvisoDeVendedorAsync(id, mensaje, vendedorId.Value);
            if (aviso == null) return NotFound();

            return Ok(new { aviso, enviado });
        }

        /// <summary>
        /// Devuelve al bot la conversación con el cliente de este pedido, sin
        /// esperar las 12 horas de pausa.
        ///
        /// Lo usa el vendedor cuando termina de atender a alguien por WhatsApp.
        /// </summary>
        [HttpPost("{id}/reactivar-bot")]
        [Authorize]
        public async Task<IActionResult> ReactivarBot(Guid id)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var resultado = await _pedidoService.ReactivarBotDeVendedorAsync(id, vendedorId.Value);

            if (resultado == null) return NotFound();

            if (resultado == false)
                return StatusCode(StatusCodes.Status502BadGateway, new
                {
                    message = "No se pudo avisar al bot. Revisa que esté corriendo."
                });

            return Ok(new { message = "El bot volvió a atender a este cliente." });
        }

        /// <summary>
        /// Los datos de entrega que un cliente ya le dio a este vendedor, para
        /// que el bot se los ofrezca en vez de pedírselos otra vez.
        ///
        /// Solo el bot: devuelve el domicilio de una persona a quien lo pida, y
        /// el teléfono es lo único que hace falta para preguntar.
        /// </summary>
        [HttpGet("ultima-entrega")]
        public async Task<IActionResult> UltimaEntrega(
            [FromQuery] string? telefono, [FromQuery] Guid vendedorId)
        {
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();

            if (string.IsNullOrWhiteSpace(telefono) || vendedorId == Guid.Empty)
                return BadRequest(new { message = "Faltan el teléfono o el vendedor." });

            var ultima = await _pedidoService.UltimaEntregaAsync(telefono, vendedorId);

            // Sin pedidos previos devuelve los campos vacíos, no un 404: para el
            // bot "nunca ha pedido" es una respuesta normal, no un error.
            return Ok(ultima ?? new UltimaEntregaResponse());
        }

        // ── Clientes bloqueados ───────────────────────────────────────────────

        /// <summary>
        /// Deja de atender al cliente de este pedido.
        ///
        /// Es la salida manual de los límites automáticos: ninguna regla le
        /// atina a todo, y el vendedor sí sabe quién lo está molestando.
        /// </summary>
        [HttpPost("{id}/bloquear-cliente")]
        [Authorize]
        public async Task<IActionResult> BloquearCliente(
            Guid id, [FromBody] BloquearClienteRequest? request)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var hecho = await _pedidoService.BloquearClienteDePedidoAsync(
                id, vendedorId.Value, request?.Motivo);

            if (hecho == null) return NotFound();

            return Ok(new { message = "No volveremos a tomarle pedidos a ese número." });
        }

        /// <summary>Los números que este vendedor dejó de atender.</summary>
        [HttpGet("bloqueados")]
        [Authorize]
        public async Task<IActionResult> Bloqueados()
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            return Ok(await _pedidoService.BloqueadosAsync(vendedorId.Value));
        }

        /// <summary>Vuelve a atender a ese número.</summary>
        [HttpDelete("bloqueados/{telefono}")]
        [Authorize]
        public async Task<IActionResult> Desbloquear(string telefono)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var habia = await _pedidoService.DesbloquearAsync(vendedorId.Value, telefono);
            if (!habia) return NotFound();

            return Ok(new { message = "Ese número vuelve a poder hacer pedidos." });
        }

        /// <summary>
        /// La lista de bloqueados de un vendedor, para el bot.
        ///
        /// Devuelve la lista entera y no un sí/no por número para que el bot la
        /// pida cada tanto y la tenga en memoria, en vez de hacer una llamada
        /// por cada mensaje que entra.
        /// </summary>
        [HttpGet("bloqueados/{vendedorId:guid}")]
        public async Task<IActionResult> BloqueadosDelBot(Guid vendedorId)
        {
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();

            return Ok(await _pedidoService.TelefonosBloqueadosAsync(vendedorId));
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        /// <summary>Id del vendedor que inició sesión (claim del token), o null.</summary>
        private Guid? VendedorActual() =>
            Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : (Guid?)null;

        /// <summary>Revisa que el pedido sea razonable (evita totales negativos, textos enormes, etc.).</summary>
        private static string? ValidarPedido(CrearPedidoRequest r)
        {
            if (r.VendedorId == Guid.Empty)
                return "Falta el vendedor del pedido.";
            if (r.Items == null || r.Items.Count == 0 || r.Items.Count > 50)
                return "El pedido debe tener entre 1 y 50 productos.";
            if (r.Items.Any(i => i.Cantidad < 1 || i.Cantidad > 999))
                return "La cantidad de cada producto debe estar entre 1 y 999.";
            if ((r.ClienteNombre ?? "").Length > 100 || (r.DireccionEntrega ?? "").Length > 1000
                || (r.Referencia ?? "").Length > 500)
                return "Hay datos demasiado largos.";

            var digitos = (r.ClienteTelefono ?? "").Count(char.IsDigit);
            if (digitos < 8 || digitos > 15)
                return "El teléfono del cliente no es válido.";

            return null;
        }
    }
}
