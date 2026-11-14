using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Models;

namespace tienda_backend.Services
{
    public class PedidoService
    {
        private readonly AppDbContext _context;
        private readonly BotService _bot;

        public PedidoService(AppDbContext context, BotService bot)
        {
            _context = context;
            _bot = bot;
        }

        public async Task<List<PedidoResponse>> GetByVendedorAsync(Guid vendedorId)
        {
            var pedidos = await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Items)
                    .ThenInclude(i => i.Producto)
                .Include(p => p.OpcionEntrega)
                .Include(p => p.Avisos)
                .AsSplitQuery()
                .Where(p => p.VendedorId == vendedorId)
                .OrderByDescending(p => p.CreadoEn)
                .ToListAsync();

            return pedidos.Select(MapearPedido).ToList();
        }

        public async Task<PedidoResponse?> GetByIdAsync(Guid id)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Items)
                    .ThenInclude(i => i.Producto)
                .Include(p => p.OpcionEntrega)
                .Include(p => p.Avisos)
                .FirstOrDefaultAsync(p => p.Id == id);

            return pedido == null ? null : MapearPedido(pedido);
        }

        /// <summary>
        /// Crea el pedido a nombre de un vendedor. Devuelve un mensaje de error en
        /// vez del pedido cuando los datos no cuadran.
        ///
        /// Con varios vendedores hay que comprobar que cada producto sea realmente
        /// de ese vendedor: el bot manda el vendedor que resolvió por su instancia,
        /// y un pedido con productos ajenos le aparecería al vendedor equivocado.
        /// Lo mismo con la opción de entrega.
        /// </summary>
        public async Task<(PedidoResponse? pedido, string? error)> CrearAsync(CrearPedidoRequest request)
        {
            var vendedor = await _context.Vendedores
                .FirstOrDefaultAsync(v => v.Id == request.VendedorId);

            if (vendedor == null || !vendedor.Activo)
                return (null, "El vendedor no existe o no está activo.");

            var idsPedidos = request.Items.Select(i => i.ProductoId).Distinct().ToList();

            var productos = await _context.Productos
                .Where(p => idsPedidos.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            // Todos los productos deben existir, estar disponibles y ser de este vendedor
            foreach (var id in idsPedidos)
            {
                if (!productos.TryGetValue(id, out var producto))
                    return (null, "Alguno de los productos ya no existe.");
                if (producto.VendedorId != request.VendedorId)
                    return (null, "El pedido tiene productos que no son de este vendedor.");
                if (!producto.Disponible)
                    return (null, $"«{producto.Nombre}» ya no está disponible.");
            }

            // La opción de entrega también tiene que ser de este vendedor
            if (request.OpcionEntregaId.HasValue)
            {
                var opcionValida = await _context.OpcionesEntrega.AnyAsync(o =>
                    o.Id == request.OpcionEntregaId.Value &&
                    o.VendedorId == request.VendedorId &&
                    o.Activa);

                if (!opcionValida)
                    return (null, "La opción de entrega no es válida para este vendedor.");
            }

            // Buscar o crear cliente
            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.WhatsappNumero == request.ClienteTelefono);

            if (cliente == null)
            {
                cliente = new Cliente
                {
                    WhatsappNumero = request.ClienteTelefono,
                    Nombre = request.ClienteNombre
                };
                _context.Clientes.Add(cliente);
                await _context.SaveChangesAsync();
            }
            else
            {
                cliente.Nombre = request.ClienteNombre;
            }

            // Calcular items y total
            var items = new List<ItemPedido>();
            decimal total = 0;

            foreach (var itemRequest in request.Items)
            {
                var producto = productos[itemRequest.ProductoId];

                var esMayoreo = producto.CantidadMayoreo > 0 &&
                                itemRequest.Cantidad >= producto.CantidadMayoreo;

                var precio = esMayoreo ? producto.PrecioMayoreo : producto.PrecioMenudeo;

                items.Add(new ItemPedido
                {
                    ProductoId = producto.Id,
                    Cantidad = itemRequest.Cantidad,
                    PrecioUnitario = precio,
                    TipoPrecio = esMayoreo ? TipoPrecio.Mayoreo : TipoPrecio.Menudeo
                });

                total += precio * itemRequest.Cantidad;
            }

            if (items.Count == 0)
                return (null, "El pedido no tiene productos.");

            var pedido = new Pedido
            {
                VendedorId = request.VendedorId,
                ClienteId = cliente.Id,
                DireccionEntrega = request.DireccionEntrega ?? string.Empty,
                OpcionEntregaId = request.OpcionEntregaId,
                FechaRecogida = request.FechaRecogida,
                NumeroAlterno = NormalizarAlterno(request.NumeroAlterno),
                Items = items,
                Total = total
            };

            _context.Pedidos.Add(pedido);
            await _context.SaveChangesAsync();

            return (await GetByIdAsync(pedido.Id) ?? MapearPedido(pedido), null);
        }

        public async Task<PedidoResponse?> ActualizarEstadoAsync(Guid id, string estado)
        {
            var pedido = await _context.Pedidos.FindAsync(id);
            if (pedido == null) return null;

            if (!TryParseEstado(estado, out var nuevoEstado))
                return null;

            pedido.Estado = nuevoEstado;
            pedido.ActualizadoEn = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return await GetByIdAsync(id);
        }

        // ── Operaciones del vendedor: solo sobre SUS pedidos ──────────────────
        // Si el pedido no existe o es de otro vendedor, devuelven null (sin revelar cuál de los dos).

        private Task<bool> EsDelVendedorAsync(Guid pedidoId, Guid vendedorId) =>
            _context.Pedidos.AnyAsync(p => p.Id == pedidoId && p.VendedorId == vendedorId);

        public async Task<PedidoResponse?> GetByIdDeVendedorAsync(Guid id, Guid vendedorId)
        {
            if (!await EsDelVendedorAsync(id, vendedorId)) return null;
            return await GetByIdAsync(id);
        }

        public async Task<PedidoResponse?> ActualizarEstadoDeVendedorAsync(Guid id, string estado, Guid vendedorId)
        {
            if (!await EsDelVendedorAsync(id, vendedorId)) return null;
            return await ActualizarEstadoAsync(id, estado);
        }

        public async Task<(AvisoResponse? aviso, bool enviado)> CrearAvisoDeVendedorAsync(
            Guid pedidoId, string mensaje, Guid vendedorId)
        {
            if (!await EsDelVendedorAsync(pedidoId, vendedorId)) return (null, false);
            return await CrearAvisoAsync(pedidoId, mensaje);
        }

        /// <summary>
        /// Devuelve al bot la conversación con el cliente de un pedido.
        ///
        /// Cuando un chat pasa al vendedor, el bot se calla 12 horas con ese
        /// cliente. Esto lo despierta antes, para cuando el vendedor ya terminó de
        /// atenderlo: si no, el cliente que vuelve a escribir esa misma tarde no
        /// recibe respuesta, y la única salida es que recuerde escribir "menú".
        ///
        /// Devuelve null si el pedido no existe o es de otro vendedor.
        /// </summary>
        public async Task<bool?> ReactivarBotDeVendedorAsync(Guid pedidoId, Guid vendedorId)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Vendedor)
                .FirstOrDefaultAsync(p => p.Id == pedidoId && p.VendedorId == vendedorId);

            if (pedido == null) return null;

            return await _bot.ReactivarChatAsync(
                pedido.Cliente.WhatsappNumero,
                pedido.Vendedor?.EvolutionInstance);
        }

        private static PedidoResponse MapearPedido(Pedido pedido)
        {
            return new PedidoResponse
            {
                Id = pedido.Id,
                ClienteNombre = pedido.Cliente?.Nombre ?? string.Empty,
                ClienteTelefono = pedido.Cliente?.WhatsappNumero ?? string.Empty,
                DireccionEntrega = pedido.DireccionEntrega,
                Estado = EstadoToString(pedido.Estado),
                Total = pedido.Total,
                CreadoEn = pedido.CreadoEn,
                OpcionEntregaId = pedido.OpcionEntregaId,
                NombreOpcionEntrega = pedido.OpcionEntrega?.Nombre,
                FechaRecogida = pedido.FechaRecogida,
                NumeroPedido = pedido.NumeroPedido,
                NumeroAlterno = pedido.NumeroAlterno,
                Items = pedido.Items.Select(i => new ItemPedidoResponse
                {
                    Id = i.Id,
                    ProductoId = i.ProductoId,
                    NombreProducto = i.Producto?.Nombre ?? string.Empty,
                    Cantidad = i.Cantidad,
                    PrecioUnitario = i.PrecioUnitario,
                    TipoPrecio = i.TipoPrecio.ToString()
                }).ToList(),
                Avisos = pedido.Avisos
                    .OrderByDescending(a => a.CreadoEn)
                    .Select(a => new AvisoResponse
                    {
                        Id = a.Id,
                        Mensaje = a.Mensaje,
                        EnviadoWhatsapp = a.EnviadoWhatsapp,
                        CreadoEn = a.CreadoEn
                    }).ToList(),
            };
        }

        public async Task<PedidoResponse?> GetByNumeroAsync(int numeroPedido)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Items)
                    .ThenInclude(i => i.Producto)
                .Include(p => p.OpcionEntrega)
                .Include(p => p.Avisos)
                .FirstOrDefaultAsync(p => p.NumeroPedido == numeroPedido);

            return pedido == null ? null : MapearPedido(pedido);
        }

        /// <summary>
        /// Consulta pública: además del número exige los últimos 4 dígitos del WhatsApp del cliente.
        /// Si el pedido no existe o los dígitos no coinciden devuelve null (misma respuesta en ambos casos,
        /// para que nadie pueda averiguar qué números de pedido existen).
        /// </summary>
        public async Task<PedidoResponse?> ConsultarPublicoAsync(int numeroPedido, string? ultimosDigitos)
        {
            var pedido = await GetByNumeroAsync(numeroPedido);
            if (pedido == null) return null;

            var esperados = SoloDigitos(pedido.ClienteTelefono);
            var recibidos = SoloDigitos(ultimosDigitos);
            if (recibidos.Length != 4 || esperados.Length < 4) return null;

            var reales = esperados[^4..];
            var coincide = CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(reales), Encoding.ASCII.GetBytes(recibidos));

            if (!coincide) return null;

            pedido.NumeroAlterno = null; // el número alterno solo lo ve el vendedor
            return pedido;
        }

        private static string SoloDigitos(string? texto) =>
            new string((texto ?? string.Empty).Where(char.IsDigit).ToArray());

        /// <summary>Deja solo dígitos; si no parece un teléfono (8 a 15 dígitos) no se guarda.</summary>
        private static string? NormalizarAlterno(string? texto)
        {
            var digitos = SoloDigitos(texto);
            return digitos.Length is >= 8 and <= 15 ? digitos : null;
        }

        private static string EstadoToString(EstadoPedido estado) => estado switch
        {
            EstadoPedido.Pendiente => "pendiente",
            EstadoPedido.Confirmado => "confirmado",
            EstadoPedido.EnCamino => "en_camino",
            EstadoPedido.Entregado => "entregado",
            EstadoPedido.Cancelado => "cancelado",
            _ => "pendiente"
        };

        private static bool TryParseEstado(string valor, out EstadoPedido estado)
        {
            // Acepta "en_camino", "EnCamino", "encamino", etc.
            var limpio = valor.Replace("_", "").Trim();
            return Enum.TryParse(limpio, true, out estado);
        }

        public async Task<(AvisoResponse? aviso, bool enviado)> CrearAvisoAsync(Guid pedidoId, string mensaje)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Vendedor)
                .FirstOrDefaultAsync(p => p.Id == pedidoId);
            if (pedido == null) return (null, false);

            var texto = $"📢 *Aviso sobre tu pedido #{pedido.NumeroPedido}*\n\n{mensaje.Trim()}";

            // El aviso sale desde la instancia del vendedor dueño del pedido, para que
            // al cliente le llegue por el mismo chat donde hizo el pedido.
            var enviado = await _bot.EnviarAvisoAsync(
                pedido.Cliente.WhatsappNumero, texto, pedido.Vendedor?.EvolutionInstance);

            var aviso = new AvisoPedido
            {
                Id = Guid.NewGuid(),
                PedidoId = pedido.Id,
                Mensaje = mensaje.Trim(),
                EnviadoWhatsapp = enviado
            };
            _context.Avisos.Add(aviso);
            await _context.SaveChangesAsync();

            return (new AvisoResponse
            {
                Id = aviso.Id,
                Mensaje = aviso.Mensaje,
                EnviadoWhatsapp = aviso.EnviadoWhatsapp,
                CreadoEn = aviso.CreadoEn
            }, enviado);
        }
    }
}
