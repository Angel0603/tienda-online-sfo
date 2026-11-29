using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.Models;

namespace tienda_backend.Services
{
    /// <summary>
    /// Tareas que corren solas cada hora: caducar los pedidos que el vendedor
    /// nunca atendió, cancelar los de recoger en tienda que nadie pasó a
    /// recoger, y borrar los carritos temporales vencidos.
    ///
    /// Cada hora y no cada medianoche por la primera tarea: mientras un pedido
    /// pendiente sigue vivo, su stock está apartado, y revisar una vez al día
    /// le daría a quien quiera molestar un día entero de inventario bloqueado.
    /// Las otras dos son idempotentes, así que correrlas más seguido no cuesta.
    /// </summary>
    public class CancelacionPedidosService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<CancelacionPedidosService> _logger;

        // Zona horaria de Ciudad de México
        private static readonly TimeZoneInfo ZonaCDMX = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

        /// <summary>
        /// Cuánto se conserva un carrito después de caducar. El margen es por si
        /// hay que revisar un pedido reciente y ver qué traía el carrito original.
        /// </summary>
        private static readonly TimeSpan MargenCarritos = TimeSpan.FromDays(1);

        /// <summary>
        /// Cuánto vive un pedido que el vendedor nunca tocó.
        ///
        /// Pasado ese plazo se cancela solo y el stock vuelve al catálogo. Son
        /// dos cosas a la vez: el pedido que el cliente hizo y luego dejó, y el
        /// montón de pedidos falsos con que alguien podría vaciar el inventario
        /// de una tienda. Contra lo segundo es la defensa de fondo, porque el
        /// daño se repara solo y habría que estar rellenándolo para siempre.
        ///
        /// Treinta y seis horas, no veinticuatro: un pedido de la noche del
        /// sábado tiene que seguir ahí el domingo por la tarde.
        /// </summary>
        private static readonly TimeSpan VidaDePendiente = TimeSpan.FromHours(36);

        /// <summary>Cada cuánto se repasa todo.</summary>
        private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

        public CancelacionPedidosService(
            IServiceScopeFactory scopeFactory,
            ILogger<CancelacionPedidosService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Un repaso al arrancar: si el servidor estuvo caído, hay pedidos
            // que ya debían haber caducado y stock apartado de más
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                await EjecutarMantenimiento(stoppingToken);

                try
                {
                    await Task.Delay(Intervalo, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;   // se está apagando la aplicación
                }
            }
        }

        /// <summary>
        /// Las tareas comparten un mismo scope, para no abrir dos conexiones.
        /// Si una falla, la otra se intenta igual: son independientes.
        /// </summary>
        private async Task EjecutarMantenimiento(CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            try
            {
                await CaducarPendientes(context, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falló la caducidad de pedidos pendientes.");
            }

            try
            {
                await CancelarPedidosVencidos(context, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falló la cancelación de pedidos vencidos.");
            }

            try
            {
                await LimpiarCarritosCaducados(context, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falló la limpieza de carritos temporales.");
            }
        }

        private async Task CancelarPedidosVencidos(AppDbContext context, CancellationToken ct)
        {
            var ahoraCDMX = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ZonaCDMX);
            var hoy = ahoraCDMX.ToString("yyyy-MM-dd");

            // Buscar pedidos de recoger en tienda cuya fecha de recogida ya pasó
            var pedidosVencidos = await context.Pedidos
                .Include(p => p.Items)
                    .ThenInclude(i => i.Producto)
                .Where(p =>
                    p.OpcionEntrega != null &&
                    p.OpcionEntrega.Tipo == TipoEntrega.RecogerEnTienda &&
                    p.FechaRecogida != null &&
                    string.Compare(p.FechaRecogida, hoy) < 0 &&
                    p.Estado != EstadoPedido.Entregado &&
                    p.Estado != EstadoPedido.Cancelado)
                .ToListAsync(ct);

            if (!pedidosVencidos.Any())
            {
                _logger.LogInformation("No hay pedidos vencidos para cancelar.");
                return;
            }

            foreach (var pedido in pedidosVencidos)
            {
                Cancelar(pedido);
                _logger.LogInformation("Pedido {id} cancelado por no recoger en fecha.", pedido.Id);
            }

            await context.SaveChangesAsync(ct);
            _logger.LogInformation("{count} pedidos cancelados automáticamente.", pedidosVencidos.Count);
        }

        /// <summary>
        /// Cancela los pedidos que siguen en Pendiente pasado su plazo.
        ///
        /// Solo los pendientes: en cuanto el vendedor confirma uno, es asunto
        /// suyo y el reloj deja de correr, por lento que vaya la entrega.
        /// </summary>
        private async Task CaducarPendientes(AppDbContext context, CancellationToken ct)
        {
            var limite = DateTime.UtcNow - VidaDePendiente;

            var olvidados = await context.Pedidos
                .Include(p => p.Items)
                    .ThenInclude(i => i.Producto)
                .Where(p => p.Estado == EstadoPedido.Pendiente && p.CreadoEn < limite)
                .ToListAsync(ct);

            if (olvidados.Count == 0) return;

            foreach (var pedido in olvidados)
            {
                Cancelar(pedido);
                _logger.LogInformation(
                    "Pedido {id} caducado: nadie lo atendió en {horas} horas.",
                    pedido.Id, VidaDePendiente.TotalHours);
            }

            await context.SaveChangesAsync(ct);
            _logger.LogInformation("{count} pedidos caducados.", olvidados.Count);
        }

        /// <summary>
        /// Cancela el pedido y le devuelve sus productos al catálogo.
        ///
        /// El stock se aparta al crear el pedido, así que cancelarlo sin
        /// devolverlo deja mercancía existiendo en la bodega y no en la tienda.
        /// Necesita Items e Items.Producto cargados.
        /// </summary>
        private static void Cancelar(Pedido pedido)
        {
            pedido.Estado = EstadoPedido.Cancelado;
            pedido.ActualizadoEn = DateTime.UtcNow;

            foreach (var item in pedido.Items)
            {
                // Null en Existencias significa "no lo llevo por piezas"
                if (item.Producto?.Existencias is not null)
                    item.Producto.Existencias += item.Cantidad;
            }
        }

        /// <summary>
        /// Borra los carritos temporales caducados.
        ///
        /// Un carrito caducado ya no sirve para nada: todas las consultas filtran
        /// por ExpiraEn, así que ni la tienda ni el bot lo pueden usar. Sin esta
        /// limpieza, la tabla crece sin tope porque la mayoría de los carritos
        /// nunca se convierten en pedido.
        /// </summary>
        private async Task LimpiarCarritosCaducados(AppDbContext context, CancellationToken ct)
        {
            var limite = DateTime.UtcNow - MargenCarritos;

            // Se borra en una sola sentencia SQL, sin traer las filas a memoria
            var borrados = await context.CarritosTemporales
                .Where(c => c.ExpiraEn < limite)
                .ExecuteDeleteAsync(ct);

            if (borrados > 0)
                _logger.LogInformation("{borrados} carritos temporales caducados borrados.", borrados);
            else
                _logger.LogInformation("No hay carritos temporales que borrar.");
        }
    }
}
