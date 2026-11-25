using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.Models;

namespace tienda_backend.Services
{
    /// <summary>
    /// Tareas que corren solas cada medianoche: cancelar los pedidos de recoger
    /// en tienda que nadie pasó a recoger, y borrar los carritos temporales que
    /// ya caducaron.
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

        public CancelacionPedidosService(
            IServiceScopeFactory scopeFactory,
            ILogger<CancelacionPedidosService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var ahoraUtc = DateTime.UtcNow;
                var ahoraCDMX = TimeZoneInfo.ConvertTimeFromUtc(ahoraUtc, ZonaCDMX);

                // Calcular siguiente medianoche en CDMX
                var proximaMedianoche = ahoraCDMX.Date.AddDays(1);
                var proximaMedianocheUtc = TimeZoneInfo.ConvertTimeToUtc(proximaMedianoche, ZonaCDMX);
                var espera = proximaMedianocheUtc - ahoraUtc;

                _logger.LogInformation("Próximo mantenimiento automático en: {espera}", espera);

                try
                {
                    await Task.Delay(espera, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;   // se está apagando la aplicación
                }

                await EjecutarMantenimiento(stoppingToken);
            }
        }

        /// <summary>
        /// Las dos tareas comparten un mismo scope, para no abrir dos conexiones.
        /// Si una falla, la otra se intenta igual: son independientes.
        /// </summary>
        private async Task EjecutarMantenimiento(CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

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
                pedido.Estado = EstadoPedido.Cancelado;
                pedido.ActualizadoEn = DateTime.UtcNow;

                DevolverExistencias(pedido);

                _logger.LogInformation("Pedido {id} cancelado por no recoger en fecha.", pedido.Id);
            }

            await context.SaveChangesAsync(ct);
            _logger.LogInformation("{count} pedidos cancelados automáticamente.", pedidosVencidos.Count);
        }

        /// <summary>
        /// Regresa al inventario lo que llevaba un pedido que se cancela solo.
        ///
        /// Los productos sin inventario (Existencias en null) se saltan. Se
        /// agrupa por producto porque el mismo puede venir en varios renglones.
        ///
        /// No guarda: lo hace quien llama, junto con el cambio de estado, para
        /// que o queden las dos cosas o no quede ninguna.
        /// </summary>
        private static void DevolverExistencias(Pedido pedido)
        {
            foreach (var grupo in pedido.Items.GroupBy(i => i.ProductoId))
            {
                // El producto pudo borrarse desde que se hizo el pedido
                var producto = grupo.First().Producto;
                if (producto?.Existencias is null) continue;

                var antes = producto.Existencias.Value;
                producto.Existencias = antes + grupo.Sum(i => i.Cantidad);

                // Si se había agotado y vuelve a haber, se ofrece de nuevo
                if (antes == 0 && producto.Existencias > 0) producto.Disponible = true;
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
