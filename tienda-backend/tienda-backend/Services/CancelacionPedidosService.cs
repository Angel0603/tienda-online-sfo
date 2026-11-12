using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.Models;

namespace tienda_backend.Services
{
    public class CancelacionPedidosService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<CancelacionPedidosService> _logger;

        // Zona horaria de Ciudad de México
        private static readonly TimeZoneInfo ZonaCDMX = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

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

                _logger.LogInformation("Próxima cancelación automática en: {espera}", espera);

                await Task.Delay(espera, stoppingToken);

                await CancelarPedidosVencidos();
            }
        }

        private async Task CancelarPedidosVencidos()
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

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
                .ToListAsync();

            if (!pedidosVencidos.Any())
            {
                _logger.LogInformation("No hay pedidos vencidos para cancelar.");
                return;
            }

            foreach (var pedido in pedidosVencidos)
            {
                // Cancelar pedido
                pedido.Estado = EstadoPedido.Cancelado;
                pedido.ActualizadoEn = DateTime.UtcNow;

                // Regresar productos al stock (en el futuro cuando agreguemos stock)
                _logger.LogInformation("Pedido {id} cancelado por no recoger en fecha.", pedido.Id);
            }

            await context.SaveChangesAsync();
            _logger.LogInformation("{count} pedidos cancelados automáticamente.", pedidosVencidos.Count);
        }
    }
}