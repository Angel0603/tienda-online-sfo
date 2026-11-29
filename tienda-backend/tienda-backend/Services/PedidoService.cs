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
        private readonly EnlacesMapaService _mapas;

        public PedidoService(AppDbContext context, BotService bot, EnlacesMapaService mapas)
        {
            _context = context;
            _bot = bot;
            _mapas = mapas;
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
            await MarcarBloqueadosAsync(pedidos, respuestas, vendedorId);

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
        /// Pedidos sin entregar que un mismo número puede tener abiertos con un
        /// mismo vendedor.
        ///
        /// Es un tope por pedidos abiertos y no por día: un cliente honesto casi
        /// nunca tiene más de uno pendiente, mientras que pedir dos veces en una
        /// tarde sí es normal y un límite diario lo castigaría. Lo que frena es
        /// justo lo que hace daño, que es acumular pedidos que nadie va a
        /// recibir mientras el stock se queda apartado.
        ///
        /// No es configurable por vendedor a propósito: es una defensa, no una
        /// preferencia, y nadie debería tener que pensar en este número para que
        /// su tienda esté protegida.
        /// </summary>
        private const int MaxPedidosAbiertos = 3;

        /// <summary>
        /// A partir de cuántos pedidos en un día se le avisa al vendedor de un
        /// cliente que no conoce.
        ///
        /// Tres es el número que ya no parece un día ajetreado. El aviso sale
        /// una sola vez, justo en el tercero: repetirlo en el cuarto y el
        /// quinto convertiría la advertencia en ruido, y el vendedor dejaría
        /// de leerla.
        /// </summary>
        private const int PedidosParaSospechar = 3;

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
            // Con los locales: de ahí sale el centro desde donde se mide el
            // radio de reparto.
            var vendedor = await _context.Vendedores
                .Include(v => v.Locales)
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

                if (producto.Agotado)
                    return (null, $"«{producto.Nombre}» se acaba de agotar.");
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

            // La opción de entrega también tiene que ser de este vendedor.
            // Se trae la entidad y no un Any() porque hace falta su tipo para
            // saber si este pedido se reparte, y solo entonces medir el radio.
            OpcionEntrega? opcion = null;

            if (request.OpcionEntregaId.HasValue)
            {
                opcion = await _context.OpcionesEntrega.FirstOrDefaultAsync(o =>
                    o.Id == request.OpcionEntregaId.Value &&
                    o.VendedorId == request.VendedorId &&
                    o.Activa);

                if (opcion == null)
                    return (null, "La opción de entrega no es válida para este vendedor.");
            }

            // Sin opción se asume domicilio: es lo que pasa cuando el vendedor
            // no configuró puntos de recogida y el bot va directo a pedir la
            // dirección.
            var aDomicilio = opcion == null || opcion.Tipo == TipoEntrega.Domicilio;

            // El límite de reparto, otra vez. El bot ya lo revisa cuando llega
            // el pin, para poder decirlo en el momento, pero el bot no es la
            // única puerta: también entra por aquí el carrito de la página.
            if (aDomicilio &&
                Geo.FueraDeRadio(vendedor, request.Latitud, request.Longitud, out var distancia))
            {
                return (null, $"Esa ubicación está a unos {distancia:0} km de la tienda, "
                            + $"y las entregas llegan hasta {vendedor.RadioEntregaKm} km.");
            }

            // ── Defensas contra el abuso ──────────────────────────────────
            //
            // Van aquí y no en el bot porque el bot es una de las puertas, no la
            // única, y porque es este el punto en que se aparta el stock.

            var bloqueado = await _context.ClientesBloqueados.AnyAsync(b =>
                b.VendedorId == request.VendedorId &&
                b.Telefono == request.ClienteTelefono);

            if (bloqueado)
            {
                // Sin decirle que está bloqueado: saberlo solo le sirve para
                // volver con otro número
                return (null, "Ahora mismo no podemos tomar tu pedido. "
                            + "Comunícate directamente con la tienda.");
            }

            // Buscar o crear cliente
            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.WhatsappNumero == request.ClienteTelefono);

            if (cliente != null)
            {
                var abiertos = await _context.Pedidos.CountAsync(p =>
                    p.ClienteId == cliente.Id &&
                    p.VendedorId == request.VendedorId &&
                    p.Estado != EstadoPedido.Entregado &&
                    p.Estado != EstadoPedido.Cancelado);

                if (abiertos >= MaxPedidosAbiertos)
                {
                    return (null, $"Ya tienes {abiertos} pedidos pendientes con nosotros. "
                                + "En cuanto te entreguemos alguno puedes hacer otro, o "
                                + "escríbele directo a la tienda. 🙂");
                }
            }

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

            pedido.CodigoConsulta = await GenerarCodigoConsultaAsync();

            _context.Pedidos.Add(pedido);

            // Se descuenta en el mismo SaveChanges que crea el pedido: así, o
            // quedan las dos cosas o no queda ninguna
            foreach (var (productoId, cantidad) in pedidasPorProducto)
                Descontar(productos[productoId], cantidad);

            await _context.SaveChangesAsync();

            // Después de guardar: el aviso habla de un pedido que ya existe, y
            // que no se pueda mandar no debe tumbar la venta
            await AvisarSiSospechosoAsync(pedido, vendedor, cliente);

            return (await GetByIdAsync(pedido.Id) ?? MapearPedido(pedido), null);
        }

        /// <summary>
        /// Le avisa al vendedor cuando alguien a quien no conoce acumula
        /// pedidos en un mismo día.
        ///
        /// Es la parte que no se puede automatizar: tres pedidos de un número
        /// nuevo pueden ser una fiesta familiar o alguien jugando, y desde el
        /// servidor no hay forma de distinguirlo. El vendedor sí puede —le
        /// escribe, o reconoce el nombre—, y tiene a mano el botón de bloquear.
        ///
        /// "Que no conoce" es no haberle entregado nunca nada. Quien ya recibió
        /// un pedido suyo es un cliente, por mucho que pida.
        /// </summary>
        private async Task AvisarSiSospechosoAsync(Pedido pedido, Vendedor vendedor, Cliente cliente)
        {
            try
            {
                var desde = DateTime.UtcNow.AddHours(-24);

                var hoy = await _context.Pedidos.CountAsync(p =>
                    p.ClienteId == cliente.Id &&
                    p.VendedorId == vendedor.Id &&
                    p.CreadoEn >= desde);

                // Solo en el tercero, no del tercero en adelante
                if (hoy != PedidosParaSospechar) return;

                var conocido = await _context.Pedidos.AnyAsync(p =>
                    p.ClienteId == cliente.Id &&
                    p.VendedorId == vendedor.Id &&
                    p.Estado == EstadoPedido.Entregado);

                if (conocido) return;

                var numero = ConLada(vendedor.NumeroAvisoEfectivo);
                if (string.IsNullOrWhiteSpace(numero))
                {
                    Console.WriteLine(
                        $"AVISO: {cliente.WhatsappNumero} lleva {hoy} pedidos sin haber "
                        + "recibido ninguno, pero el vendedor no tiene número de avisos.");
                    return;
                }

                var texto =
                    $"⚠️ *Revisa estos pedidos*\n\n"
                    + $"{cliente.Nombre ?? "Alguien"} ({cliente.WhatsappNumero}) lleva "
                    + $"*{hoy} pedidos* hoy y nunca le has entregado nada.\n\n"
                    + "Puede ser un cliente nuevo que está pidiendo mucho, o alguien "
                    + "jugando. Si no lo reconoces, escríbele antes de salir; en tu panel "
                    + "puedes dejar de atenderlo con el botón *Bloquear*.";

                await _bot.EnviarAvisoAsync(numero, texto, vendedor.EvolutionInstance);
            }
            catch (Exception ex)
            {
                // Un aviso que falla no cancela un pedido que ya está guardado
                Console.WriteLine($"AVISO: no se pudo revisar al cliente del pedido "
                                + $"#{pedido.NumeroPedido}: {ex.Message}");
            }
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

        // Ni Descontar ni Devolver tocan Disponible, a propósito.
        //
        // Antes, al llegar a cero se apagaba el producto. Parecía cómodo, pero
        // mezclaba dos cosas en un mismo campo: "el vendedor lo apagó" y "se
        // acabó". Al reponer existencias el producto seguía apagado, porque
        // nadie se acordaba de encenderlo, y desaparecía del catálogo con
        // ocho piezas en bodega.
        //
        // Ahora Disponible es solo el interruptor del vendedor, Existencias es
        // la cuenta, y "se puede vender" son las dos cosas juntas. Cada dato
        // dice una cosa y el catálogo decide.

        private static void Descontar(Producto producto, int cantidad)
        {
            if (producto.Existencias is null) return;

            // Nunca por debajo de cero, aunque dos pedidos se crucen
            producto.Existencias = Math.Max(0, producto.Existencias.Value - cantidad);
        }

        private static void Devolver(Producto producto, int cantidad)
        {
            if (producto.Existencias is null) return;

            producto.Existencias += cantidad;
        }

        // ── Clientes bloqueados ───────────────────────────────────────────────

        /// <summary>
        /// Deja de atender al cliente de ese pedido.
        ///
        /// Se bloquea desde un pedido y no escribiendo un número a mano porque
        /// así es como el vendedor se topa con el problema: tiene enfrente la
        /// tarjeta del pedido que no debió existir. Teclear un teléfono es otra
        /// oportunidad de equivocarse y bloquear a un cliente bueno.
        ///
        /// Devuelve null si el pedido no es suyo, y true tanto si lo bloqueó
        /// ahora como si ya estaba: en los dos casos el resultado es el que el
        /// vendedor quería.
        /// </summary>
        public async Task<bool?> BloquearClienteDePedidoAsync(
            Guid pedidoId, Guid vendedorId, string? motivo)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .FirstOrDefaultAsync(p => p.Id == pedidoId && p.VendedorId == vendedorId);

            if (pedido?.Cliente == null) return null;

            var telefono = pedido.Cliente.WhatsappNumero;

            var yaEsta = await _context.ClientesBloqueados.AnyAsync(b =>
                b.VendedorId == vendedorId && b.Telefono == telefono);

            if (yaEsta) return true;

            _context.ClientesBloqueados.Add(new ClienteBloqueado
            {
                VendedorId = vendedorId,
                Telefono = telefono,
                Nombre = Recortar(pedido.Cliente.Nombre),
                Motivo = Recortar(motivo)
            });

            await _context.SaveChangesAsync();
            return true;
        }

        /// <summary>
        /// Marca en las respuestas qué clientes están bloqueados.
        ///
        /// Se hace en una sola consulta con los teléfonos de la página, y no
        /// uno por pedido: una lista de cuarenta pedidos haría cuarenta
        /// consultas para responder algo que casi siempre es "ninguno".
        /// </summary>
        private async Task MarcarBloqueadosAsync(
            IReadOnlyList<Pedido> pedidos, IReadOnlyList<PedidoResponse> respuestas, Guid vendedorId)
        {
            var telefonos = pedidos
                .Select(p => p.Cliente?.WhatsappNumero)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .ToList();

            if (telefonos.Count == 0) return;

            var bloqueados = (await _context.ClientesBloqueados
                .Where(b => b.VendedorId == vendedorId && telefonos.Contains(b.Telefono))
                .Select(b => b.Telefono)
                .ToListAsync())
                .ToHashSet();

            if (bloqueados.Count == 0) return;

            for (var i = 0; i < pedidos.Count && i < respuestas.Count; i++)
            {
                var telefono = pedidos[i].Cliente?.WhatsappNumero;
                respuestas[i].ClienteBloqueado = telefono != null && bloqueados.Contains(telefono);
            }
        }

        /// <summary>Los números que este vendedor dejó de atender, del más reciente al más viejo.</summary>
        public async Task<List<ClienteBloqueadoResponse>> BloqueadosAsync(Guid vendedorId)
        {
            return await _context.ClientesBloqueados
                .Where(b => b.VendedorId == vendedorId)
                .OrderByDescending(b => b.CreadoEn)
                .Select(b => new ClienteBloqueadoResponse
                {
                    Telefono = b.Telefono,
                    Nombre = b.Nombre,
                    Motivo = b.Motivo,
                    CreadoEn = b.CreadoEn
                })
                .ToListAsync();
        }

        /// <summary>
        /// Vuelve a atender a ese número. True si había algo que desbloquear.
        /// </summary>
        public async Task<bool> DesbloquearAsync(Guid vendedorId, string telefono)
        {
            var borrados = await _context.ClientesBloqueados
                .Where(b => b.VendedorId == vendedorId && b.Telefono == telefono)
                .ExecuteDeleteAsync();

            return borrados > 0;
        }

        /// <summary>
        /// Los teléfonos bloqueados de un vendedor, pelados. Es lo que consulta
        /// el bot para no contestarles, y por eso devuelve la lista completa en
        /// vez de responder uno por uno: así el bot la pide cada tanto y no en
        /// cada mensaje que entra.
        /// </summary>
        public async Task<List<string>> TelefonosBloqueadosAsync(Guid vendedorId)
        {
            return await _context.ClientesBloqueados
                .Where(b => b.VendedorId == vendedorId)
                .Select(b => b.Telefono)
                .ToListAsync();
        }

        // ── Operaciones del vendedor: solo sobre SUS pedidos ──────────────────
        // Si el pedido no existe o es de otro vendedor, devuelven null (sin revelar cuál de los dos).

        private Task<bool> EsDelVendedorAsync(Guid pedidoId, Guid vendedorId) =>
            _context.Pedidos.AnyAsync(p => p.Id == pedidoId && p.VendedorId == vendedorId);

        public async Task<PedidoResponse?> GetByIdDeVendedorAsync(Guid id, Guid vendedorId)
        {
            if (!await EsDelVendedorAsync(id, vendedorId)) return null;

            var pedido = await GetByIdAsync(id);
            if (pedido == null) return null;

            pedido.ClienteBloqueado = await _context.ClientesBloqueados.AnyAsync(b =>
                b.VendedorId == vendedorId && b.Telefono == pedido.ClienteTelefono);

            return pedido;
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
                EntregaEditada = pedido.EntregaEditada,
                CodigoConsulta = pedido.CodigoConsulta,
                Latitud = pedido.Latitud,
                Longitud = pedido.Longitud,
                Estado = EstadoToString(pedido.Estado),
                Total = pedido.Total,
                CreadoEn = pedido.CreadoEn,
                OpcionEntregaId = pedido.OpcionEntregaId,
                NombreOpcionEntrega = pedido.OpcionEntrega?.Nombre,
                TipoEntrega = pedido.OpcionEntrega?.Tipo.ToString() ?? string.Empty,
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
        /// <summary>Cuántos intentos fallidos antes de cerrar un pedido un rato.</summary>
        private const int MaxIntentosConsulta = 10;

        private static readonly TimeSpan BloqueoConsulta = TimeSpan.FromHours(1);

        /// <summary>
        /// Consulta con número de pedido y los últimos cuatro dígitos.
        ///
        /// Es el camino para quien perdió el enlace, y es de solo lectura: con
        /// diez mil combinaciones posibles no da para autorizar un cambio de
        /// domicilio. Cada fallo se cuenta en el propio pedido, así que probar
        /// desde otra red no reinicia nada.
        /// </summary>
        public async Task<PedidoResponse?> ConsultarPublicoAsync(int numeroPedido, string? ultimosDigitos)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .FirstOrDefaultAsync(p => p.NumeroPedido == numeroPedido);

            if (pedido == null) return null;

            if (pedido.ConsultaBloqueadaHasta > DateTime.UtcNow) return null;

            if (!CoincidenUltimos4(pedido.Cliente?.WhatsappNumero, ultimosDigitos))
            {
                pedido.IntentosConsulta++;

                if (pedido.IntentosConsulta >= MaxIntentosConsulta)
                {
                    pedido.ConsultaBloqueadaHasta = DateTime.UtcNow.Add(BloqueoConsulta);
                    pedido.IntentosConsulta = 0;
                }

                await _context.SaveChangesAsync();
                return null;
            }

            if (pedido.IntentosConsulta != 0 || pedido.ConsultaBloqueadaHasta != null)
            {
                // Acertó: el contador vuelve a cero, o unos cuantos dedazos
                // acabarían bloqueando al dueño del pedido
                pedido.IntentosConsulta = 0;
                pedido.ConsultaBloqueadaHasta = null;
                await _context.SaveChangesAsync();
            }

            var respuesta = await GetByNumeroAsync(numeroPedido);
            if (respuesta == null) return null;

            respuesta.NumeroAlterno = null;    // solo lo ve el vendedor

            // Entrar adivinando cuatro dígitos no puede entregar el código del
            // enlace: valdría por tenerlo, y con él se cambia la entrega
            respuesta.CodigoConsulta = null;

            return respuesta;
        }

        /// <summary>
        /// Consulta con el código del enlace que el bot le mandó al cliente.
        ///
        /// Diez caracteres al azar: no se adivina, así que este sí sirve para
        /// autorizar el cambio de entrega.
        /// </summary>
        public async Task<PedidoResponse?> ConsultarPorCodigoAsync(string? codigo)
        {
            var limpio = (codigo ?? string.Empty).Trim().ToUpperInvariant();
            if (limpio.Length is < 8 or > 16) return null;

            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Items)
                    .ThenInclude(i => i.Producto)
                .Include(p => p.OpcionEntrega)
                .Include(p => p.Avisos)
                .FirstOrDefaultAsync(p => p.CodigoConsulta == limpio);

            if (pedido == null) return null;

            var respuesta = MapearPedido(pedido);
            await CompletarPuntosAsync(new[] { pedido }, new[] { respuesta });

            respuesta.NumeroAlterno = null;    // tampoco aquí: es dato del vendedor

            return respuesta;
        }

        /// <summary>
        /// Si los cuatro dígitos recibidos son los últimos del teléfono del
        /// cliente. Comparación en tiempo fijo: con un rate limit de por medio,
        /// medir cuánto tarda la respuesta sería la forma de ir adivinándolos.
        /// </summary>
        private static bool CoincidenUltimos4(string? telefono, string? recibidos)
        {
            var esperados = SoloDigitos(telefono);
            var dados = SoloDigitos(recibidos);

            if (dados.Length != 4 || esperados.Length < 4) return false;

            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(esperados[^4..]), Encoding.ASCII.GetBytes(dados));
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

        /// <summary>
        /// El cliente corrige sus propios datos de entrega desde la consulta
        /// pública: dirección, referencia y número alterno.
        ///
        /// Solo mientras el pedido no haya salido. Una vez en camino, el
        /// repartidor ya va con la dirección vieja y cambiarla por debajo es
        /// peor que no dejar cambiarla: ahí hay que hablar con el vendedor.
        ///
        /// En un pedido de recoger en tienda la dirección es la del local, así
        /// que ahí solo se acepta el número alterno.
        ///
        /// Devuelve el pedido ya actualizado, o el motivo en palabras.
        /// </summary>
        public async Task<(PedidoResponse? pedido, Guid vendedorId, string? error)>
            CambiarEntregaPublicoAsync(string? codigo, CambiarEntregaRequest cambios)
        {
            var limpio = (codigo ?? string.Empty).Trim().ToUpperInvariant();

            var pedido = limpio.Length is >= 8 and <= 16
                ? await _context.Pedidos
                    .Include(p => p.Cliente)
                    .Include(p => p.Vendedor)
                        .ThenInclude(v => v.Locales)
                    .Include(p => p.OpcionEntrega)
                    .Include(p => p.Items)
                        .ThenInclude(i => i.Producto)
                    .Include(p => p.Avisos)
                    .FirstOrDefaultAsync(p => p.CodigoConsulta == limpio)
                : null;

            if (pedido == null)
                return (null, Guid.Empty,
                        "Para cambiar tus datos, abre el enlace que te mandamos por WhatsApp.");

            if (pedido.Estado is not (EstadoPedido.Pendiente or EstadoPedido.Confirmado))
                return (null, Guid.Empty, "Este pedido ya no se puede cambiar desde aquí. "
                                        + "Escríbele al vendedor por WhatsApp.");

            if (pedido.EntregaEditada)
                return (null, Guid.Empty, "Ya hiciste un cambio en este pedido. "
                                        + "Si necesitas corregir algo más, escríbele al "
                                        + "vendedor por WhatsApp.");

            var aDomicilio = pedido.OpcionEntrega == null
                          || pedido.OpcionEntrega.Tipo == TipoEntrega.Domicilio;

            var hechos = new List<string>();

            var enlace = (cambios.EnlaceMapa ?? string.Empty).Trim();

            if (aDomicilio && (enlace.Length > 0 || cambios.Latitud != null))
            {
                var (lat, lng) = PuntoRecibido(cambios);

                // El enlace se resuelve en el servidor: los cortos de
                // maps.app.goo.gl —los que salen del botón Compartir del
                // celular— no traen coordenadas, y el navegador no puede
                // seguirlos por el bloqueo entre dominios.
                if (lat == null && enlace.Length > 0)
                {
                    if (enlace.Length > 500)
                        return (null, Guid.Empty, "Ese enlace es demasiado largo.");

                    var punto = await _mapas.ResolverAsync(enlace);

                    if (punto is null)
                        return (null, Guid.Empty,
                                "No pudimos leer la ubicación de ese enlace. Abre Google Maps, "
                                + "marca el punto exacto, toca Compartir y pega el enlace aquí.");

                    lat = punto.Value.Lat;
                    lng = punto.Value.Lng;
                }

                if (lat == null)
                    return (null, Guid.Empty, "No recibimos una ubicación válida.");

                // El radio de reparto se mide aquí también. Este formulario es
                // la otra puerta por la que entra una ubicación de entrega, y
                // sin esta revisión bastaría con confirmar el pedido cerca y
                // mover el pin después para saltarse el límite.
                if (Geo.FueraDeRadio(pedido.Vendedor, lat, lng, out var distancia))
                {
                    return (null, Guid.Empty,
                            $"Esa ubicación está a unos {distancia:0} km de la tienda, y las "
                            + $"entregas llegan hasta {pedido.Vendedor!.RadioEntregaKm} km. "
                            + "Marca un punto más cercano, o escríbele al vendedor por WhatsApp.");
                }

                if (lat != pedido.Latitud || lng != pedido.Longitud)
                {
                    pedido.Latitud = lat;
                    pedido.Longitud = lng;

                    // El texto deja de describir el lugar: el punto lo hace
                    // mejor, y conservar la calle anterior junto a un pin nuevo
                    // sería mostrar dos destinos distintos en la misma línea
                    pedido.DireccionEntrega = "Ubicación ya compartida";

                    hechos.Add("Dirección: cambió su ubicación en el mapa");
                }
            }

            if (aDomicilio && cambios.Referencia != null)
            {
                var referencia = Recortar(cambios.Referencia);

                if ((referencia ?? "").Length > 500)
                    return (null, Guid.Empty, "Esa referencia es demasiado larga.");

                if (referencia != pedido.Referencia)
                {
                    pedido.Referencia = referencia;
                    hechos.Add(referencia == null ? "Referencia: (la quitó)" : $"Referencia: {referencia}");
                }
            }

            if (cambios.NumeroAlterno != null)
            {
                var vacio = string.IsNullOrWhiteSpace(cambios.NumeroAlterno);
                var alterno = vacio ? null : NormalizarAlterno(cambios.NumeroAlterno);

                if (!vacio && alterno == null)
                    return (null, Guid.Empty, "Ese número no parece válido. Escríbelo con 10 dígitos.");

                if (alterno != pedido.NumeroAlterno)
                {
                    pedido.NumeroAlterno = alterno;
                    hechos.Add(alterno == null ? "Número alterno: (lo quitó)" : $"Número alterno: {alterno}");
                }
            }

            if (hechos.Count == 0)
                return (null, Guid.Empty, "No cambiaste nada.");

            pedido.EntregaEditada = true;
            pedido.ActualizadoEn = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await AvisarCambioAsync(pedido, hechos);

            var respuesta = MapearPedido(pedido);
            await CompletarPuntosAsync(new[] { pedido }, new[] { respuesta });

            respuesta.NumeroAlterno = null; // igual que en la consulta: no se devuelve

            return (respuesta, pedido.VendedorId, null);
        }

        /// <summary>
        /// Un código de consulta libre.
        ///
        /// Diez caracteres de un alfabeto sin las letras que se confunden al
        /// leerlas (I, O, 0, 1): son más de mil billones de combinaciones, así
        /// que adivinar uno deja de ser una posibilidad. Se comprueba contra la
        /// base de datos por si acaso, y el índice único es la última palabra.
        /// </summary>
        private async Task<string> GenerarCodigoConsultaAsync()
        {
            const string letras = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

            while (true)
            {
                var codigo = new string(Enumerable.Range(0, 10)
                    .Select(_ => letras[Random.Shared.Next(letras.Length)])
                    .ToArray());

                if (!await _context.Pedidos.AnyAsync(p => p.CodigoConsulta == codigo))
                    return codigo;
            }
        }

        /// <summary>
        /// El número listo para Evolution, con lada de país.
        ///
        /// Los teléfonos del vendedor se guardan a 10 dígitos, que es como se
        /// escriben aquí, pero WhatsApp identifica a cada quien por su número
        /// internacional. Sin el 52, Evolution no sabe a quién mandárselo y el
        /// aviso se pierde sin ruido. El del cliente no tenía este problema
        /// porque llega del propio WhatsApp ya con lada.
        /// </summary>
        private static string? ConLada(string? numero)
        {
            var digitos = new string((numero ?? string.Empty).Where(char.IsDigit).ToArray());

            if (digitos.Length == 0) return null;

            return digitos.Length == 10 ? "52" + digitos : digitos;
        }

        /// <summary>
        /// El punto que mandó el cliente, si es un punto de verdad.
        ///
        /// Se comprueba el rango: unas coordenadas fuera de la Tierra no son un
        /// error del cliente sino un campo mal llenado, y guardarlas pondría un
        /// alfiler en medio del océano en el panel del vendedor.
        /// </summary>
        private static (double? lat, double? lng) PuntoRecibido(CambiarEntregaRequest cambios)
        {
            if (cambios.Latitud is not double lat || cambios.Longitud is not double lng)
                return (null, null);

            if (double.IsNaN(lat) || double.IsNaN(lng)) return (null, null);
            if (Math.Abs(lat) > 90 || Math.Abs(lng) > 180) return (null, null);

            // 0,0 es el punto nulo de medio mundo: casi siempre un campo vacío
            if (lat == 0 && lng == 0) return (null, null);

            return (lat, lng);
        }

        /// <summary>
        /// Le avisa al vendedor por WhatsApp que el cliente cambió su entrega.
        ///
        /// Va a su número de avisos, no al del negocio: el del negocio es donde
        /// corre el bot y mandarle un mensaje sería escribirse a sí mismo. Si
        /// no tiene número aparte no se manda nada, y el aviso queda en el
        /// panel, que es el que siempre llega.
        /// </summary>
        private async Task AvisarCambioAsync(Pedido pedido, List<string> hechos)
        {
            var numero = ConLada(pedido.Vendedor?.NumeroAvisoEfectivo);

            if (string.IsNullOrWhiteSpace(numero))
            {
                // Sin número de avisos aparte no hay a dónde mandarlo: el del
                // negocio es donde corre el bot. Queda en el log para que no
                // parezca que el aviso se perdió.
                Console.WriteLine(
                    $"AVISO: el pedido #{pedido.NumeroPedido} cambió, pero el vendedor "
                    + "no tiene número de avisos; solo se notificó en el panel.");
                return;
            }

            var texto = $"📝 *Cambio en el pedido #{pedido.NumeroPedido}*\n\n"
                      + $"{pedido.Cliente?.Nombre ?? "El cliente"} actualizó sus datos de entrega:\n"
                      + string.Join("\n", hechos.Select(h => $"• {h}"))
                      + "\n\nRevísalo en tu panel antes de salir a entregar.";

            var enviado = await _bot.EnviarAvisoAsync(
                numero, texto, pedido.Vendedor?.EvolutionInstance);

            if (!enviado)
                Console.WriteLine(
                    $"AVISO: no se pudo mandar por WhatsApp el cambio del pedido "
                    + $"#{pedido.NumeroPedido} a {numero} "
                    + $"(instancia: {pedido.Vendedor?.EvolutionInstance ?? "sin instancia"}).");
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
