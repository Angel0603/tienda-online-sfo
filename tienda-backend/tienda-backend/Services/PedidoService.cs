using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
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

            var respuestas = pedidos.Select(MapearPedido).ToList();
            await CompletarPuntosAsync(pedidos, respuestas);

            return respuestas;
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

            if (pedido == null) return null;

            var respuesta = MapearPedido(pedido);
            await CompletarPuntosAsync(new[] { pedido }, new[] { respuesta });

            return respuesta;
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

            // Las existencias se revisan por producto y no por renglón: el mismo
            // producto puede venir dos veces en el carrito, y por separado cada
            // renglón alcanzaría aunque juntos no.
            var pedidasPorProducto = request.Items
                .GroupBy(i => i.ProductoId)
                .ToDictionary(g => g.Key, g => g.Sum(i => i.Cantidad));

            foreach (var (productoId, cantidad) in pedidasPorProducto)
            {
                var producto = productos[productoId];
                if (producto.Alcanza(cantidad)) continue;

                var quedan = producto.Existencias ?? 0;
                return (null, quedan <= 0
                    ? $"«{producto.Nombre}» se acaba de agotar."
                    : $"De «{producto.Nombre}» solo quedan {quedan}.");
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

            // El mayoreo se alcanza con el total del producto, sumando sus
            // presentaciones: tres audífonos del mismo modelo son tres piezas,
            // aunque uno sea morado y dos verdes. Contarlo por color obligaría
            // al cliente a llevarse tres iguales para que le hiciera precio, que
            // no es como se vende en el mostrador.
            var piezasPorGrupo = request.Items
                .Where(i => productos[i.ProductoId].GrupoId != null)
                .GroupBy(i => productos[i.ProductoId].GrupoId!.Value)
                .ToDictionary(g => g.Key, g => g.Sum(i => i.Cantidad));

            foreach (var itemRequest in request.Items)
            {
                var producto = productos[itemRequest.ProductoId];

                // Sin grupo, cuentan las piezas de ese producto
                var piezas = producto.GrupoId != null
                    ? piezasPorGrupo[producto.GrupoId.Value]
                    : itemRequest.Cantidad;

                var esMayoreo = producto.CantidadMayoreo > 0 &&
                                piezas >= producto.CantidadMayoreo;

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
                Referencia = Recortar(request.Referencia),
                Latitud = request.Latitud,
                Longitud = request.Longitud,
                OpcionEntregaId = request.OpcionEntregaId,
                FechaRecogida = request.FechaRecogida,
                NumeroAlterno = NormalizarAlterno(request.NumeroAlterno),
                Items = items,
                Total = total
            };

            _context.Pedidos.Add(pedido);

            // Se descuenta en el mismo SaveChanges que crea el pedido: así, o
            // quedan las dos cosas o no queda ninguna
            foreach (var (productoId, cantidad) in pedidasPorProducto)
                Descontar(productos[productoId], cantidad);

            await _context.SaveChangesAsync();

            return (await GetByIdAsync(pedido.Id) ?? MapearPedido(pedido), null);
        }

        public async Task<PedidoResponse?> ActualizarEstadoAsync(Guid id, string estado)
        {
            // Con los items, para poder mover las existencias si se cancela
            var pedido = await _context.Pedidos
                .Include(p => p.Items)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pedido == null) return null;

            if (!TryParseEstado(estado, out var nuevoEstado))
                return null;

            var anterior = pedido.Estado;

            pedido.Estado = nuevoEstado;
            pedido.ActualizadoEn = DateTime.UtcNow;

            if (anterior != nuevoEstado)
            {
                if (nuevoEstado == EstadoPedido.Cancelado)
                    await MoverExistenciasAsync(pedido, +1);   // vuelven al inventario
                else if (anterior == EstadoPedido.Cancelado)
                    await MoverExistenciasAsync(pedido, -1);   // se revivió: salen otra vez
            }

            await _context.SaveChangesAsync();

            return await GetByIdAsync(id);
        }

        /// <summary>
        /// Suma o resta al inventario lo que lleva este pedido.
        ///
        /// Signo +1 al cancelar, -1 si un pedido cancelado se reactiva. Los
        /// productos sin inventario (Existencias en null) se saltan solos.
        /// No guarda: lo hace quien llama, junto con el cambio de estado.
        /// </summary>
        private async Task MoverExistenciasAsync(Pedido pedido, int signo)
        {
            var ids = pedido.Items.Select(i => i.ProductoId).Distinct().ToList();
            if (ids.Count == 0) return;

            var productos = await _context.Productos
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var grupo in pedido.Items.GroupBy(i => i.ProductoId))
            {
                // El producto pudo haberse borrado desde que se hizo el pedido
                if (!productos.TryGetValue(grupo.Key, out var producto)) continue;

                var cantidad = grupo.Sum(i => i.Cantidad);

                if (signo > 0) Devolver(producto, cantidad);
                else Descontar(producto, cantidad);
            }
        }

        private static void Descontar(Producto producto, int cantidad)
        {
            if (producto.Existencias is null) return;

            // Nunca por debajo de cero, aunque dos pedidos se crucen
            producto.Existencias = Math.Max(0, producto.Existencias.Value - cantidad);

            // Al agotarse deja de ofrecerse solo, sin que el vendedor tenga que
            // acordarse de apagarlo
            if (producto.Existencias == 0) producto.Disponible = false;
        }

        private static void Devolver(Producto producto, int cantidad)
        {
            if (producto.Existencias is null) return;

            var antes = producto.Existencias.Value;
            producto.Existencias = antes + cantidad;

            // Si se había agotado y vuelve a haber, se ofrece de nuevo. Si el
            // vendedor lo apagó por otra razón, esto lo reactivaría; se acepta
            // porque lo contrario deja producto en bodega sin vender.
            if (antes == 0 && producto.Existencias > 0) producto.Disponible = true;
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
                Referencia = pedido.Referencia,
                Latitud = pedido.Latitud,
                Longitud = pedido.Longitud,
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

            if (pedido == null) return null;

            var respuesta = MapearPedido(pedido);
            await CompletarPuntosAsync(new[] { pedido }, new[] { respuesta });

            return respuesta;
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

        /// <summary>
        /// Lo que este cliente ya le dio a ESTE vendedor: su última dirección
        /// a domicilio con su referencia, y su número alterno más reciente.
        /// Null si no hay nada de eso.
        ///
        /// Sirve para ofrecérsela y ahorrarle escribirla de nuevo. Es por
        /// vendedor a propósito: un cliente que pide en dos tiendas le dio su
        /// domicilio a cada una por separado, y pasarlo de una a otra sería
        /// entregar un dato que no le dieron.
        ///
        /// Se descartan los pedidos cancelados y los de recoger en tienda: en
        /// esos, DireccionEntrega guarda el nombre de la sucursal, no una
        /// dirección, y ofrecerla sería un disparate.
        /// </summary>
        public async Task<UltimaEntregaResponse?> UltimaEntregaAsync(string? telefono, Guid vendedorId)
        {
            if (string.IsNullOrWhiteSpace(telefono) || vendedorId == Guid.Empty)
                return null;

            var suyos = _context.Pedidos
                .Where(p => p.VendedorId == vendedorId
                         && p.Cliente.WhatsappNumero == telefono
                         && p.Estado != EstadoPedido.Cancelado);

            var ultima = await suyos
                .Where(p => p.OpcionEntrega != null
                         && p.OpcionEntrega.Tipo == TipoEntrega.Domicilio
                         && p.DireccionEntrega != "")
                .OrderByDescending(p => p.CreadoEn)
                .Select(p => new UltimaEntregaResponse
                {
                    Direccion = p.DireccionEntrega,
                    Referencia = p.Referencia,
                    Latitud = p.Latitud,
                    Longitud = p.Longitud
                })
                .FirstOrDefaultAsync();

            // El alterno se busca aparte y sin filtrar por tipo de entrega: es
            // un dato del cliente, no del domicilio, así que el que dio en un
            // pedido de recoger en tienda vale igual. Buscarlo junto con la
            // dirección lo perdería para quien nunca ha pedido a domicilio.
            var alterno = await suyos
                .Where(p => p.NumeroAlterno != null)
                .OrderByDescending(p => p.CreadoEn)
                .Select(p => p.NumeroAlterno)
                .FirstOrDefaultAsync();

            if (ultima == null && alterno == null) return null;

            ultima ??= new UltimaEntregaResponse();
            ultima.NumeroAlterno = alterno;

            RecuperarPunto(ultima);

            return ultima;
        }

        // El formato que armaba el bot antes de guardar las coordenadas aparte:
        // "Casa azul — Mapa: https://www.google.com/maps?q=21.17,-98.60"
        private static readonly Regex _enlaceViejo =
            new(@"\s*—\s*Mapa:\s*\S*[?&]q=(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)\S*",
                RegexOptions.Compiled);

        /// <summary>
        /// Saca el punto de los pedidos viejos, donde el enlace vivía dentro del
        /// texto de la dirección, y deja el texto limpio.
        ///
        /// Las coordenadas siempre estuvieron ahí, en el propio enlace; solo
        /// había que leerlas. Si el enlace no se puede interpretar no se toca
        /// nada: perder la URL sin haber rescatado el punto dejaría el pedido
        /// sin ninguna forma de llegar.
        /// </summary>
        private static (string direccion, double? lat, double? lng) SinEnlaceViejo(
            string? direccion, double? lat, double? lng)
        {
            if (string.IsNullOrWhiteSpace(direccion)) return (direccion ?? string.Empty, lat, lng);

            var coincidencia = _enlaceViejo.Match(direccion);
            if (!coincidencia.Success) return (direccion, lat, lng);

            if (lat == null && LeerDecimal(coincidencia.Groups[1].Value, out var y)
                            && LeerDecimal(coincidencia.Groups[2].Value, out var x))
            {
                lat = y;
                lng = x;
            }

            var limpio = _enlaceViejo.Replace(direccion, "").Trim();

            return (string.IsNullOrEmpty(limpio) || limpio == "Ubicación compartida"
                        ? "Ubicación ya compartida"
                        : limpio,
                    lat, lng);
        }

        private static bool LeerDecimal(string texto, out double valor) =>
            double.TryParse(texto, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out valor);

        private static void RecuperarPunto(UltimaEntregaResponse ultima)
        {
            var (direccion, lat, lng) = SinEnlaceViejo(ultima.Direccion, ultima.Latitud, ultima.Longitud);

            ultima.Direccion = direccion;
            ultima.Latitud = lat;
            ultima.Longitud = lng;
        }

        /// <summary>
        /// Completa el punto de los pedidos que no lo tienen guardado.
        ///
        /// Dos orígenes, según cómo se hizo el pedido. Los de domicilio de antes
        /// traen el enlace dentro del texto. Los de recogida nunca tuvieron
        /// coordenadas: su punto es el del local, y se llega a él por la opción
        /// de entrega, que guarda el LocalId.
        ///
        /// Se hace al leer y no con una migración porque el dato no es del
        /// pedido sino del local, y el local puede haberse movido desde
        /// entonces: así el panel siempre muestra dónde está hoy la sucursal.
        /// </summary>
        private async Task CompletarPuntosAsync(
            IReadOnlyList<Pedido> pedidos, IReadOnlyList<PedidoResponse> respuestas)
        {
            var porId = respuestas.ToDictionary(r => r.Id);

            foreach (var respuesta in respuestas)
            {
                var (direccion, lat, lng) =
                    SinEnlaceViejo(respuesta.DireccionEntrega, respuesta.Latitud, respuesta.Longitud);

                respuesta.DireccionEntrega = direccion;
                respuesta.Latitud = lat;
                respuesta.Longitud = lng;
            }

            // Los de recogida sin punto: se busca el del local
            var locales = pedidos
                .Where(p => p.OpcionEntrega?.LocalId != null
                         && porId.TryGetValue(p.Id, out var r) && r.Latitud == null)
                .Select(p => p.OpcionEntrega!.LocalId!.Value)
                .Distinct()
                .ToList();

            if (locales.Count == 0) return;

            var puntos = await _context.LocalesVendedor
                .Where(l => locales.Contains(l.Id) && l.Latitud != null)
                .Select(l => new { l.Id, l.Latitud, l.Longitud })
                .ToDictionaryAsync(l => l.Id);

            foreach (var pedido in pedidos)
            {
                var localId = pedido.OpcionEntrega?.LocalId;

                if (localId == null
                    || !porId.TryGetValue(pedido.Id, out var respuesta)
                    || respuesta.Latitud != null
                    || !puntos.TryGetValue(localId.Value, out var punto)) continue;

                respuesta.Latitud = punto.Latitud;
                respuesta.Longitud = punto.Longitud;
            }
        }

        private static string SoloDigitos(string? texto) =>
            new string((texto ?? string.Empty).Where(char.IsDigit).ToArray());

        /// <summary>Texto opcional sin espacios sobrantes; null si quedó vacío.</summary>
        private static string? Recortar(string? texto)
        {
            var limpio = texto?.Trim();
            return string.IsNullOrEmpty(limpio) ? null : limpio;
        }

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
