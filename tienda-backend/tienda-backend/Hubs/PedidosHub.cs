using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace tienda_backend.Hubs
{
    [Authorize]
    public class PedidosHub : Hub
    {
        /// <summary>
        /// El vendedor se une al grupo donde llegan SUS pedidos nuevos.
        /// El id se toma del token, no del parámetro, para que nadie pueda escuchar los de otro.
        /// (El parámetro se conserva para no romper al frontend que ya lo envía.)
        /// </summary>
        public async Task UnirseAGrupoVendedor(string vendedorId)
        {
            var propio = VendedorActual();
            if (propio == null) return;

            await Groups.AddToGroupAsync(Context.ConnectionId, propio);
        }

        public async Task SalirDeGrupoVendedor(string vendedorId)
        {
            var propio = VendedorActual();
            if (propio == null) return;

            await Groups.RemoveFromGroupAsync(Context.ConnectionId, propio);
        }

        /// <summary>Al conectarse se une automáticamente a su grupo.</summary>
        public override async Task OnConnectedAsync()
        {
            var propio = VendedorActual();
            if (propio != null)
                await Groups.AddToGroupAsync(Context.ConnectionId, propio);

            await base.OnConnectedAsync();
        }

        private string? VendedorActual() =>
            Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }
}