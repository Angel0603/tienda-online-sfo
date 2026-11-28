using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Infra;
using tienda_backend.Models;

namespace tienda_backend.Controllers
{
    /// <summary>
    /// Carrito temporal: lo guarda la tienda y lo recupera el bot con un código de
    /// 6 caracteres.
    ///
    /// El carrito puede tener productos de varios vendedores. No se guarda a quién
    /// pertenece cada producto: se agrupa al leerlo, tomando el VendedorId de la
    /// tabla de productos. Así el agrupado no depende de lo que mande el navegador
    /// y siempre refleja el catálogo real.
    ///
    /// Cada grupo se cierra por separado en el chat de su vendedor, y se marca en
    /// VendedoresUsadosJson para que el mismo código no genere dos pedidos con el
    /// mismo vendedor.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class CarritoTemporalController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;

        private static readonly JsonSerializerOptions _json = new()
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };

        public CarritoTemporalController(AppDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        // ── La tienda ─────────────────────────────────────────────────────────

        [HttpPost]
        public async Task<IActionResult> Guardar([FromBody] GuardarCarritoRequest request)
        {
            // Generar código corto único
            string codigo;
            do
            {
                codigo = GenerarCodigo();
            } while (await _context.CarritosTemporales.AnyAsync(c => c.Codigo == codigo));

            var carrito = new CarritoTemporal
            {
                Codigo = codigo,
                VendedorId = null,          // el carrito ya no es de un solo vendedor
                Total = request.Total,
                ItemsJson = JsonSerializer.Serialize(request.Items),
                VendedoresUsadosJson = "[]",
                ExpiraEn = DateTime.UtcNow.AddHours(48)
            };

            _context.CarritosTemporales.Add(carrito);
            await _context.SaveChangesAsync();

            return Ok(new GuardarCarritoResponse { Codigo = codigo });
        }

        /// <summary>
        /// Reemplaza los productos de un carrito ya guardado.
        ///
        /// Hace falta porque el cliente puede volver al catálogo y cambiar el
        /// carrito después de haber tocado "pedir por WhatsApp" pero antes de
        /// enviar el mensaje. El texto del mensaje lo arma la tienda con lo que
        /// hay en pantalla, pero el bot no lee ese texto —cualquiera podría
        /// editarlo—, sino que pide al backend qué trae el código. Sin esto, los
        /// dos dejan de coincidir y el pedido sale con lo de antes.
        ///
        /// Se niega si algún vendedor ya cerró su pedido con este código: lo que
        /// ya se vendió no se reescribe. La tienda entonces guarda lo nuevo con
        /// un código aparte.
        /// </summary>
        [HttpPut("{codigo}")]
        public async Task<IActionResult> Actualizar(
            string codigo, [FromBody] GuardarCarritoRequest request)
        {
            var carrito = await BuscarVigenteAsync(codigo);
            if (carrito == null)
                return NotFound(new { message = "Carrito no encontrado o expirado" });

            if (LeerUsados(carrito).Count > 0)
                return Conflict(new { message = "Ese carrito ya tiene un pedido hecho." });

            carrito.ItemsJson = JsonSerializer.Serialize(request.Items);
            carrito.Total = request.Total;

            // El plazo se cuenta desde el último cambio: el cliente sigue aquí
            carrito.ExpiraEn = DateTime.UtcNow.AddHours(48);

            await _context.SaveChangesAsync();

            return Ok(new GuardarCarritoResponse { Codigo = carrito.Codigo });
        }

        /// <summary>
        /// El carrito completo, agrupado por vendedor. Lo usa la tienda para mostrar
        /// el carrito separado, con su subtotal y su botón de WhatsApp por grupo.
        /// </summary>
        [HttpGet("{codigo}")]
        public async Task<IActionResult> Obtener(string codigo)
        {
            var carrito = await BuscarVigenteAsync(codigo);
            if (carrito == null)
                return NotFound(new { message = "Carrito no encontrado o expirado" });

            var (grupos, _) = await AgruparAsync(carrito);
            var usados = LeerUsados(carrito);

            return Ok(new CarritoAgrupadoResponse
            {
                Codigo = carrito.Codigo,
                Total = grupos.Sum(g => g.Subtotal),
                ExpiraEn = carrito.ExpiraEn,
                Grupos = grupos
                    .Select(g => { g.YaUsado = usados.Contains(g.VendedorId); return g; })
                    .ToList()
            });
        }

        // ── El bot ────────────────────────────────────────────────────────────

        /// <summary>
        /// Solo la parte de un vendedor, más un resumen de los demás para poder
        /// decirle al cliente a quién le falta escribirle.
        /// </summary>
        [HttpGet("{codigo}/vendedor/{vendedorId}")]
        public async Task<IActionResult> ObtenerDeVendedor(string codigo, Guid vendedorId)
        {
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();

            var carrito = await BuscarVigenteAsync(codigo);
            if (carrito == null)
                return NotFound(new { message = "Carrito no encontrado o expirado" });

            var (grupos, _) = await AgruparAsync(carrito);
            var usados = LeerUsados(carrito);

            var mio = grupos.FirstOrDefault(g => g.VendedorId == vendedorId);
            if (mio == null)
                return NotFound(new { message = "Ese carrito no tiene productos de este vendedor" });

            return Ok(new CarritoVendedorResponse
            {
                Codigo = carrito.Codigo,
                VendedorId = vendedorId,
                VendedorNombre = mio.VendedorNombre,
                Total = mio.Subtotal,
                YaUsado = usados.Contains(vendedorId),
                Items = mio.Items,
                OtrosVendedores = grupos
                    .Where(g => g.VendedorId != vendedorId)
                    .Select(g => new OtroVendedorResponse
                    {
                        VendedorId = g.VendedorId,
                        Nombre = g.VendedorNombre,
                        WhatsappNumero = g.WhatsappNumero,
                        CantidadProductos = g.Items.Count,
                        YaUsado = usados.Contains(g.VendedorId)
                    })
                    .ToList()
            });
        }

        /// <summary>
        /// Marca como usado solo el grupo de un vendedor. Lo de los demás sigue
        /// disponible: el cliente aún tiene que pedirles con el mismo código.
        /// </summary>
        [HttpPatch("{codigo}/usar/{vendedorId}")]
        public async Task<IActionResult> UsarDeVendedor(string codigo, Guid vendedorId)
        {
            if (!BotAuth.EsBot(Request, _config)) return Unauthorized();

            var carrito = await _context.CarritosTemporales
                .FirstOrDefaultAsync(c => c.Codigo == codigo);
            if (carrito == null) return NotFound();

            var usados = LeerUsados(carrito);
            usados.Add(vendedorId);
            carrito.VendedoresUsadosJson = JsonSerializer.Serialize(usados);

            // Usado del todo cuando ya no queda ningún vendedor pendiente
            var (grupos, _) = await AgruparAsync(carrito);
            carrito.Usado = grupos.Count > 0 && grupos.All(g => usados.Contains(g.VendedorId));

            await _context.SaveChangesAsync();
            return Ok(new { usado = carrito.Usado });
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        private Task<CarritoTemporal?> BuscarVigenteAsync(string codigo) =>
            _context.CarritosTemporales
                .FirstOrDefaultAsync(c => c.Codigo == codigo && c.ExpiraEn > DateTime.UtcNow);

        private static HashSet<Guid> LeerUsados(CarritoTemporal carrito)
        {
            // Los carritos de antes de los vendedores múltiples solo tienen el flag Usado
            if (carrito.Usado && carrito.VendedorId.HasValue)
                return new HashSet<Guid> { carrito.VendedorId.Value };

            try
            {
                return JsonSerializer.Deserialize<HashSet<Guid>>(carrito.VendedoresUsadosJson)
                       ?? new HashSet<Guid>();
            }
            catch (JsonException)
            {
                return new HashSet<Guid>();
            }
        }

        /// <summary>
        /// Lee el ItemsJson y arma los grupos. Del JSON solo se toman el id del
        /// producto y la cantidad; el nombre, el precio y el vendedor salen de la
        /// base de datos, que es la fuente real. Los productos que ya no existen
        /// se descartan.
        /// </summary>
        private async Task<(List<GrupoVendedorResponse> grupos, int descartados)> AgruparAsync(
            CarritoTemporal carrito)
        {
            var crudos = LeerItems(carrito.ItemsJson);

            // Juntar cantidades si el mismo producto viene repetido
            var cantidades = new Dictionary<Guid, int>();
            foreach (var (productoId, cantidad) in crudos)
            {
                if (productoId == Guid.Empty || cantidad < 1) continue;
                cantidades[productoId] = cantidades.GetValueOrDefault(productoId) + cantidad;
            }

            if (cantidades.Count == 0)
                return (new List<GrupoVendedorResponse>(), crudos.Count);

            var ids = cantidades.Keys.ToList();
            var productos = await _context.Productos
                .Include(p => p.Vendedor)
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();

            // El mayoreo se alcanza sumando las presentaciones del mismo producto:
            // tres audífonos del mismo modelo son tres piezas aunque uno sea
            // morado y dos verdes. Es el mismo criterio que usa PedidoService al
            // crear el pedido; contarlo por color aquí hacía que el bot
            // confirmara un precio y el pedido se cobrara otro.
            var piezasPorGrupo = productos
                .Where(p => p.GrupoId != null)
                .GroupBy(p => p.GrupoId!.Value)
                .ToDictionary(g => g.Key, g => g.Sum(p => cantidades[p.Id]));

            var grupos = new List<GrupoVendedorResponse>();

            foreach (var porVendedor in productos
                         .Where(p => p.Vendedor != null && p.Vendedor.Activo)
                         .GroupBy(p => p.VendedorId))
            {
                var vendedor = porVendedor.First().Vendedor!;
                var grupo = new GrupoVendedorResponse
                {
                    VendedorId = porVendedor.Key,
                    VendedorNombre = vendedor.Nombre,
                    WhatsappNumero = vendedor.WhatsappNumero
                };

                foreach (var producto in porVendedor)
                {
                    var cantidad = cantidades[producto.Id];

                    var piezas = producto.GrupoId != null
                        ? piezasPorGrupo[producto.GrupoId.Value]
                        : cantidad;

                    var esMayoreo = producto.CantidadMayoreo > 0 && piezas >= producto.CantidadMayoreo;
                    var precio = esMayoreo ? producto.PrecioMayoreo : producto.PrecioMenudeo;

                    grupo.Items.Add(new ItemCarritoResponse
                    {
                        ProductoId = producto.Id,
                        Nombre = producto.Nombre,
                        Cantidad = cantidad,
                        Precio = precio,
                        // Agotado cuenta como no disponible: el carrito guardado
                        // puede tener horas y el inventario se mueve
                        Disponible = producto.Disponible && !producto.Agotado
                    });

                    grupo.Subtotal += precio * cantidad;
                }

                grupo.Items = grupo.Items.OrderBy(i => i.Nombre).ToList();
                grupos.Add(grupo);
            }

            return (grupos.OrderBy(g => g.VendedorNombre).ToList(),
                    cantidades.Count - productos.Count);
        }

        /// <summary>
        /// Lector tolerante del ItemsJson: acepta mayúsculas o minúsculas en los
        /// nombres y números como texto, porque ese JSON lo escribió la tienda.
        /// </summary>
        private static List<(Guid ProductoId, int Cantidad)> LeerItems(string itemsJson)
        {
            var resultado = new List<(Guid, int)>();
            if (string.IsNullOrWhiteSpace(itemsJson)) return resultado;

            try
            {
                var crudos = JsonSerializer.Deserialize<List<ItemCrudo>>(itemsJson, _json);
                foreach (var item in crudos ?? new List<ItemCrudo>())
                    resultado.Add((item.ProductoId, item.Cantidad));
            }
            catch (JsonException)
            {
                // Carrito con un formato que no reconocemos: se trata como vacío
            }

            return resultado;
        }

        /// <summary>Lo único que se cree del JSON guardado por la tienda.</summary>
        private sealed class ItemCrudo
        {
            public Guid ProductoId { get; set; }
            public int Cantidad { get; set; }
        }

        private static string GenerarCodigo()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            return new string(Enumerable.Range(0, 6)
                .Select(_ => chars[Random.Shared.Next(chars.Length)])
                .ToArray());
        }
    }
}
