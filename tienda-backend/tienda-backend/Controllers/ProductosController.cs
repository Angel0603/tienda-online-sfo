using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Infra;
using tienda_backend.Models;
using tienda_backend.Services;
using System.Security.Claims;

namespace tienda_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductosController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ImagenesCloudinaryService _imagenes;

        public ProductosController(AppDbContext context, ImagenesCloudinaryService imagenes)
        {
            _context = context;
            _imagenes = imagenes;
        }

        /// <summary>
        /// Catálogo público. Con vendedorId devuelve solo los productos de ese
        /// vendedor: es lo que pide el bot, porque en el chat de un vendedor no
        /// debe cotizar productos de otro. Siempre se excluyen los vendedores
        /// inactivos.
        ///
        /// categoriaId acepta una principal: en ese caso trae también los
        /// productos de sus subcategorías, porque el cliente que entra a
        /// "Herramientas" espera ver todo lo que hay dentro.
        /// </summary>
        /// <summary>
        /// Catálogo público. Los tres filtros son opcionales y se combinan.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] Guid? categoriaId = null,
            [FromQuery] Guid? vendedorId = null,
            [FromQuery] string? busqueda = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int porPagina = 20)
        {
            pagina = Math.Max(1, pagina);
            porPagina = Math.Clamp(porPagina, 1, 100);

            // "Se puede vender" son dos cosas: el interruptor del vendedor y
            // que quede algo. Antes el inventario apagaba el interruptor al
            // llegar a cero, y al reponer existencias el producto no volvía
            // solo porque nadie se acordaba de encenderlo.
            var query = _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .Where(p => p.Disponible && p.Vendedor.Activo
                         && (p.Existencias == null || p.Existencias > 0))
                .AsQueryable();

            if (vendedorId.HasValue)
                query = query.Where(p => p.VendedorId == vendedorId.Value);

            // Con búsqueda, el orden lo decide el parecido, así que la lista de
            // ids se arma antes y la página se saca de ahí
            List<Guid>? idsOrdenados = null;

            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                idsOrdenados = await BuscarIdsAsync(query, busqueda);
                query = query.Where(p => idsOrdenados.Contains(p.Id));
            }

            if (categoriaId.HasValue)
                query = query.Where(p => p.ProductoCategorias.Any(pc =>
                    pc.CategoriaId == categoriaId.Value ||
                    pc.Categoria.CategoriaPadreId == categoriaId.Value));

            // El catálogo muestra CADA presentación, no una por grupo: de cinco
            // audífonos de colores distintos se ven cinco tarjetas, cada una con
            // su foto. Esconderlas tras una sola tarjeta ocultaría justo lo que
            // el cliente quiere ver. El selector del detalle sirve para cambiar
            // de color sin tener que regresar al catálogo.
            List<Producto> productos;
            int total;

            if (idsOrdenados != null)
            {
                total = idsOrdenados.Count;

                var deEstaPagina = idsOrdenados
                    .Skip((pagina - 1) * porPagina)
                    .Take(porPagina)
                    .ToList();

                var sinOrdenar = await query
                    .Where(p => deEstaPagina.Contains(p.Id))
                    .ToListAsync();

                // La base de datos no conserva el orden del parecido: se
                // reordena por la posición que ya tenía cada id
                productos = deEstaPagina
                    .Select(id => sinOrdenar.FirstOrDefault(p => p.Id == id))
                    .Where(p => p != null)
                    .Select(p => p!)
                    .ToList();
            }
            else
            {
                total = await query.CountAsync();
                productos = await query
                    .OrderBy(p => p.Nombre)
                    .Skip((pagina - 1) * porPagina)
                    .Take(porPagina)
                    .ToListAsync();
            }

            return Ok(new
            {
                total,
                pagina,
                porPagina,
                totalPaginas = (int)Math.Ceiling((double)total / porPagina),
                datos = productos.Select(MapearProducto)
            });
        }

        /// <summary>
        /// Lo que se muestra debajo del buscador mientras el cliente escribe.
        ///
        /// Devuelve pocos productos y, si no encontró nada, la palabra del
        /// catálogo más parecida a lo que escribió. Así una errata no termina
        /// en "no hay resultados", que es donde el cliente se va.
        /// </summary>
        [HttpGet("sugerencias")]
        public async Task<IActionResult> Sugerencias(
            [FromQuery] string? q = null,
            [FromQuery] Guid? vendedorId = null,
            [FromQuery] int limite = 6)
        {
            var texto = Buscador.Normalizar(q);

            // Con una sola letra, todo coincide y nada ayuda
            if (texto.Length < 2)
                return Ok(new { productos = Array.Empty<object>(), sugerencia = (string?)null });

            limite = Math.Clamp(limite, 1, 12);

            var baseQuery = _context.Productos
                .Where(p => p.Disponible && p.Vendedor.Activo
                         && (p.Existencias == null || p.Existencias > 0));

            if (vendedorId.HasValue)
                baseQuery = baseQuery.Where(p => p.VendedorId == vendedorId.Value);

            var ids = (await BuscarIdsAsync(baseQuery, q)).Take(limite).ToList();

            var sinOrdenar = await baseQuery
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();

            var encontrados = ids
                .Select(id => sinOrdenar.FirstOrDefault(p => p.Id == id))
                .Where(p => p != null)
                .Select(p => new
                {
                    id = p!.Id,
                    nombre = p.Nombre,
                    imagenUrl = p.ImagenUrl,
                    precioMenudeo = p.PrecioMenudeo,
                    resumenAtributos = p.ResumenAtributos
                })
                .ToList();

            if (encontrados.Count > 0)
                return Ok(new { productos = encontrados, sugerencia = (string?)null });

            return Ok(new
            {
                productos = encontrados,
                sugerencia = await QuizasQuisisteDecirAsync(texto, vendedorId)
            });
        }

        /// <summary>
        /// Los ids que coinciden con la búsqueda, del más parecido al menos.
        ///
        /// Se puntúa en memoria y no en SQL porque Postgres no sabe de erratas
        /// ni de "cuántas palabras coinciden" sin extensiones. Se traen solo el
        /// id y el nombre normalizado de los productos a la venta —unos cientos
        /// de filas diminutas—, no los productos completos.
        ///
        /// Si el catálogo creciera a decenas de miles, esto pediría un índice
        /// de texto completo de Postgres.
        /// </summary>
        private static async Task<List<Guid>> BuscarIdsAsync(
            IQueryable<Producto> baseQuery, string? busqueda)
        {
            var palabras = Buscador.Palabras(busqueda);
            if (palabras.Count == 0) return new List<Guid>();

            var candidatos = await baseQuery
                .Select(p => new { p.Id, p.NombreBusqueda })
                .ToListAsync();

            return candidatos
                .Select(c => new { c.Id, Puntos = Buscador.Puntuar(c.NombreBusqueda, palabras) })
                .Where(c => c.Puntos > 0)
                .OrderByDescending(c => c.Puntos)
                .Select(c => c.Id)
                .ToList();
        }

        /// <summary>
        /// La palabra del catálogo más parecida a la que escribió el cliente.
        ///
        /// Se traen solo los nombres normalizados, no los productos enteros, y
        /// se comparan en memoria: Postgres no sabe de distancias de edición
        /// sin extensiones, y a esta escala son unos cientos de textos.
        /// </summary>
        private async Task<string?> QuizasQuisisteDecirAsync(string texto, Guid? vendedorId)
        {
            var nombres = _context.Productos
                .Where(p => p.Disponible && p.Vendedor.Activo
                         && (p.Existencias == null || p.Existencias > 0));

            if (vendedorId.HasValue)
                nombres = nombres.Where(p => p.VendedorId == vendedorId.Value);

            var crudos = await nombres
                .Select(p => p.NombreBusqueda)
                .Distinct()
                .Take(500)
                .ToListAsync();

            var vocabulario = crudos
                .SelectMany(n => n.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Where(p => p.Length >= 3)
                .Distinct()
                .ToList();

            // Se corrige palabra por palabra: en "bosina bluetooth" solo la
            // primera está mal, y cambiar la frase entera daría un disparate
            var corregidas = new List<string>();
            var huboCambio = false;

            foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var parecida = Buscador.MasParecida(palabra, vocabulario);

                corregidas.Add(parecida ?? palabra);
                if (parecida != null) huboCambio = true;
            }

            return huboCambio ? string.Join(' ', corregidas) : null;
        }

        /// <summary>
        /// El producto con sus hermanos de grupo y las opciones para cambiar
        /// entre ellos. Es lo que alimenta la página de detalle.
        ///
        /// Solo trae presentaciones que se pueden vender: ofrecerle al cliente
        /// un color agotado para que descubra al final que no hay, no ayuda.
        /// </summary>
        [HttpGet("{id}/detalle")]
        public async Task<IActionResult> GetDetalle(Guid id)
        {
            var producto = await _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .Include(p => p.Grupo)
                .FirstOrDefaultAsync(p => p.Id == id && p.Vendedor.Activo);

            if (producto == null) return NotFound();

            var detalle = new DetalleProductoResponse
            {
                Producto = MapearProducto(producto),
                GrupoId = producto.GrupoId,
                GrupoNombre = producto.Grupo?.Nombre ?? string.Empty,
                GrupoDescripcion = producto.Grupo?.Descripcion ?? string.Empty
            };

            if (producto.GrupoId == null)
            {
                detalle.Presentaciones = new List<ProductoResponse> { detalle.Producto };
                return Ok(detalle);
            }

            var hermanos = await _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                // Los agotados sí entran, tachados: ocultarlos haría creer que
                // ese color no existe, y el cliente puede querer preguntarlo
                .Where(p => p.GrupoId == producto.GrupoId
                         && (p.Disponible || p.Id == producto.Id))
                .OrderBy(p => p.OrdenEnGrupo)
                .ToListAsync();

            detalle.Presentaciones = hermanos.Select(MapearProducto).ToList();
            detalle.Opciones = ArmarOpciones(hermanos);

            return Ok(detalle);
        }

        /// <summary>
        /// Los selectores de la página de detalle, sacados de los atributos de
        /// las presentaciones: Color → Rojo, Azul; Talla → M, G.
        ///
        /// El orden de los nombres es el de la primera presentación, y el de los
        /// valores, el orden en que aparecen: así el vendedor controla cómo se
        /// ven sin un campo más que llenar.
        /// </summary>
        private static List<OpcionGrupo> ArmarOpciones(List<Producto> presentaciones)
        {
            var opciones = new List<OpcionGrupo>();

            foreach (var producto in presentaciones)
            {
                foreach (var atributo in Atributos.Leer(producto.AtributosJson))
                {
                    var opcion = opciones.FirstOrDefault(o =>
                        string.Equals(o.Nombre, atributo.Nombre, StringComparison.OrdinalIgnoreCase));

                    if (opcion == null)
                    {
                        opcion = new OpcionGrupo { Nombre = atributo.Nombre };
                        opciones.Add(opcion);
                    }

                    if (!opcion.Valores.Any(v =>
                            string.Equals(v, atributo.Valor, StringComparison.OrdinalIgnoreCase)))
                        opcion.Valores.Add(atributo.Valor);
                }
            }

            // Un atributo con un solo valor no es una opción: no hay nada que
            // elegir, y un selector de una sola entrada solo estorba
            return opciones.Where(o => o.Valores.Count > 1).ToList();
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var producto = await _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (producto == null) return NotFound();
            return Ok(MapearProducto(producto));
        }

        [HttpGet("vendedor/{vendedorId}")]
        [Authorize]
        public async Task<IActionResult> GetByVendedor(
            Guid vendedorId,
            [FromQuery] Guid? categoriaId = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int porPagina = 20)
        {
            // Cada vendedor solo puede ver su propio catálogo (incluye los no disponibles)
            if (VendedorActual() != vendedorId) return Forbid();

            pagina = Math.Max(1, pagina);
            porPagina = Math.Clamp(porPagina, 1, 100);

            var query = _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .Where(p => p.VendedorId == vendedorId)
                .AsQueryable();

            if (categoriaId.HasValue)
                query = query.Where(p => p.ProductoCategorias.Any(pc =>
                    pc.CategoriaId == categoriaId.Value ||
                    pc.Categoria.CategoriaPadreId == categoriaId.Value));

            // El panel del vendedor no tiene buscador: su lista va por nombre
            var total = await query.CountAsync();

            var productos = await query
                .OrderBy(p => p.Nombre)
                .Skip((pagina - 1) * porPagina)
                .Take(porPagina)
                .ToListAsync();

            return Ok(new
            {
                total,
                pagina,
                porPagina,
                totalPaginas = (int)Math.Ceiling((double)total / porPagina),
                datos = productos.Select(MapearProducto)
            });
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Crear([FromBody] ProductoRequest request)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var producto = new Producto
            {
                VendedorId = vendedorId.Value,
                Nombre = request.Nombre,
                Descripcion = request.Descripcion,
                ImagenUrl = request.ImagenUrl,
                PrecioMenudeo = request.PrecioMenudeo,
                PrecioMayoreo = request.PrecioMayoreo,
                CantidadMayoreo = request.CantidadMayoreo,
                Disponible = request.Disponible,
                Existencias = request.Existencias,
                SinFondo = request.SinFondo,
                ImagenesJson = Imagenes.Escribir(request.Imagenes, request.ImagenUrl),
                NombreBusqueda = Buscador.Normalizar($"{request.Nombre} {request.Descripcion}"),
                AtributosJson = Atributos.Escribir(
                    request.Atributos?.Select(a => new AtributoProducto
                    {
                        Nombre = a.Nombre,
                        Valor = a.Valor
                    }))
            };

            var (grupoId, errorGrupo) = await ResolverGrupoAsync(request, vendedorId.Value);
            if (errorGrupo != null) return BadRequest(new { message = errorGrupo });

            producto.GrupoId = grupoId;
            producto.OrdenEnGrupo = await SiguienteOrdenAsync(grupoId);
            await PonerNombreDePresentacionAsync(producto, request.Nombre);

            _context.Productos.Add(producto);
            await _context.SaveChangesAsync();

            await AsignarCategoriasAsync(producto.Id, request.CategoriaIds);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = producto.Id }, MapearProducto(producto));
        }

        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> Actualizar(Guid id, [FromBody] ProductoRequest request)
        {
            var vendedorId = VendedorActual();
            var producto = await _context.Productos
                .Include(p => p.ProductoCategorias)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (producto == null) return NotFound();
            if (vendedorId == null || producto.VendedorId != vendedorId.Value) return Forbid();

            // La imagen anterior se borra después de guardar: si el guardado
            // falla, la que sigue en la base de datos es la vieja y no hay que
            // haberla destruido.
            var galeriaAnterior = producto.Galeria.ToList();

            producto.Nombre = request.Nombre;
            producto.Descripcion = request.Descripcion;
            producto.ImagenUrl = request.ImagenUrl;
            producto.PrecioMenudeo = request.PrecioMenudeo;
            producto.PrecioMayoreo = request.PrecioMayoreo;
            producto.CantidadMayoreo = request.CantidadMayoreo;
            producto.Disponible = request.Disponible;

            // Pasar de null a un número, o al revés, activa o apaga el
            // inventario de este producto sin tocar los demás
            producto.Existencias = request.Existencias;
            producto.SinFondo = request.SinFondo;
            producto.ImagenesJson = Imagenes.Escribir(request.Imagenes, request.ImagenUrl);
            producto.NombreBusqueda = Buscador.Normalizar($"{request.Nombre} {request.Descripcion}");

            producto.AtributosJson = Atributos.Escribir(
                request.Atributos?.Select(a => new AtributoProducto
                {
                    Nombre = a.Nombre,
                    Valor = a.Valor
                }));

            var (grupoId, errorGrupo) = await ResolverGrupoAsync(request, producto.VendedorId);
            if (errorGrupo != null) return BadRequest(new { message = errorGrupo });

            // Cambiar de grupo lo manda al final del nuevo; quedarse en el
            // mismo no le altera la posición
            if (grupoId != producto.GrupoId)
            {
                producto.GrupoId = grupoId;
                producto.OrdenEnGrupo = await SiguienteOrdenAsync(grupoId);
            }

            await PonerNombreDePresentacionAsync(producto, request.Nombre);

            _context.ProductoCategorias.RemoveRange(producto.ProductoCategorias);
            await AsignarCategoriasAsync(producto.Id, request.CategoriaIds);

            await _context.SaveChangesAsync();
            var galeriaNueva = producto.Galeria;
            foreach (var vieja in galeriaAnterior.Where(u =>
                !galeriaNueva.Contains(u, StringComparer.OrdinalIgnoreCase)))
            {
                await _imagenes.BorrarPorUrlAsync(vieja);
            }

            return Ok(MapearProducto(producto));
        }

        [HttpDelete("{id}")]
        [Authorize]
        public async Task<IActionResult> Eliminar(Guid id)
        {
            var vendedorId = VendedorActual();
            var producto = await _context.Productos.FindAsync(id);

            if (producto == null) return NotFound();
            if (vendedorId == null || producto.VendedorId != vendedorId.Value) return Forbid();

            var galeria = producto.Galeria.ToList();

            _context.Productos.Remove(producto);
            await _context.SaveChangesAsync();

            // El producto ya no existe, así que su imagen no la usa nadie
            foreach (var foto in galeria)
                await _imagenes.BorrarPorUrlAsync(foto);

            return NoContent();
        }

        // ── Ayudas ────────────────────────────────────────────────────────────

        /// <summary>
        /// Asigna las categorías del catálogo global.
        ///
        /// Antes se filtraban por vendedor, porque cada uno tenía las suyas; con
        /// el catálogo compartido ya no aplica. Lo que sí se comprueba es que
        /// existan y estén activas: así un id inventado o una categoría apagada
        /// no entran por la puerta de atrás.
        /// </summary>
        private async Task AsignarCategoriasAsync(Guid productoId, List<Guid>? categoriaIds)
        {
            if (categoriaIds == null || categoriaIds.Count == 0) return;

            var validas = await _context.Categorias
                .Where(c => categoriaIds.Contains(c.Id) && c.Activa)
                .Select(c => c.Id)
                .ToListAsync();

            foreach (var categoriaId in validas)
            {
                _context.ProductoCategorias.Add(new ProductoCategoria
                {
                    ProductoId = productoId,
                    CategoriaId = categoriaId
                });
            }
        }

        /// <summary>Id del vendedor que inició sesión (claim del token), o null.</summary>
        private Guid? VendedorActual() =>
            Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : (Guid?)null;

        // ── Producto con varias presentaciones ────────────────────────────────

        /// <summary>
        /// Crea o actualiza un producto con todas sus presentaciones de una vez.
        ///
        /// Es lo que respalda la pantalla donde el vendedor escribe el nombre una
        /// sola vez y abajo agrega "Rojo, Azul, Negro" con su foto y su precio.
        /// Va todo en una petición para que no queden tres colores guardados y
        /// dos perdidos si algo falla a la mitad.
        ///
        /// Con grupoId actualiza: las variantes con Id se modifican, las nuevas
        /// se crean, y las que ya no vienen se marcan como no disponibles. No se
        /// borran, porque pueden estar en pedidos anteriores.
        /// </summary>
        [HttpPost("con-variantes")]
        [Authorize]
        public async Task<IActionResult> GuardarConVariantes(
            [FromBody] ProductoConVariantesRequest request,
            [FromQuery] Guid? grupoId = null)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var nombre = (request.Nombre ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(nombre))
                return BadRequest(new { message = "El producto necesita un nombre." });

            var variantes = request.Variantes ?? new List<VarianteRequest>();
            if (variantes.Count == 0)
                return BadRequest(new { message = "Agrega al menos una presentación." });

            // Dos presentaciones iguales se verían como dos tarjetas idénticas
            // en el catálogo, y el cliente no sabría cuál elegir
            var resumenes = variantes
                .Select(v => Atributos.Resumen(Atributos.Escribir(
                    v.Atributos?.Select(a => new AtributoProducto { Nombre = a.Nombre, Valor = a.Valor }))))
                .ToList();

            if (resumenes.Count > 1 && resumenes.Any(string.IsNullOrEmpty))
                return BadRequest(new { message = "Con varias presentaciones, cada una necesita su color, talla o medida." });

            if (resumenes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != resumenes.Count)
                return BadRequest(new { message = "Hay dos presentaciones iguales." });

            GrupoProducto? grupo = null;

            if (grupoId.HasValue)
            {
                grupo = await _context.GruposProducto
                    .FirstOrDefaultAsync(g => g.Id == grupoId.Value && g.VendedorId == vendedorId.Value);

                if (grupo == null) return NotFound();
            }
            else
            {
                grupo = new GrupoProducto { VendedorId = vendedorId.Value };
                _context.GruposProducto.Add(grupo);
            }

            grupo.Nombre = nombre;
            grupo.Descripcion = (request.Descripcion ?? string.Empty).Trim();

            var existentes = grupoId.HasValue
                ? await _context.Productos
                    .Include(p => p.ProductoCategorias)
                    .Where(p => p.GrupoId == grupoId.Value)
                    .ToListAsync()
                : new List<Producto>();

            var conservados = new List<Guid>();
            var orden = 0;

            foreach (var variante in variantes)
            {
                var producto = variante.Id.HasValue
                    ? existentes.FirstOrDefault(p => p.Id == variante.Id.Value)
                    : null;

                var esNuevo = producto == null;
                var galeriaAnterior = producto?.Galeria ?? new List<string>();

                producto ??= new Producto { VendedorId = vendedorId.Value };

                producto.AtributosJson = Atributos.Escribir(
                    variante.Atributos?.Select(a => new AtributoProducto
                    {
                        Nombre = a.Nombre,
                        Valor = a.Valor
                    }));

                // El nombre se arma solo: el vendedor escribió "Audífonos TWS"
                // y esta queda como "Audífonos TWS — Rojo"
                producto.Nombre = Atributos.NombreDePresentacion(nombre, producto.AtributosJson);
                producto.NombreBusqueda = Buscador.Normalizar(
                    $"{producto.Nombre} {grupo.Descripcion}");

                // Todas las presentaciones llevan la descripción del grupo.
                //
                // Se ignora la que mande la variante a propósito: esta pantalla
                // captura UNA descripción, arriba, y no ofrece ponerle una
                // distinta a un color. Intentar deducir cuál era "propia"
                // comparándola con la anterior dejaba el texto congelado en
                // cuanto las dos dejaban de coincidir, que es justo lo que pasó.
                //
                // Si algún día hace falta una descripción por presentación,
                // tendrá su campo en la pantalla y entonces sí se respetará.
                producto.Descripcion = grupo.Descripcion;

                // La galería manda: su primera foto es la principal, que es la
                // que ve el catálogo. Si solo llega ImagenUrl (una presentación
                // sin galería), se usa esa.
                var galeria = Imagenes.Normalizar(variante.Imagenes);
                if (galeria.Count == 0 && !string.IsNullOrWhiteSpace(variante.ImagenUrl))
                    galeria.Add(variante.ImagenUrl.Trim());

                producto.ImagenUrl = galeria.FirstOrDefault() ?? string.Empty;
                producto.ImagenesJson = Imagenes.Escribir(galeria);
                producto.PrecioMenudeo = variante.PrecioMenudeo;
                producto.PrecioMayoreo = variante.PrecioMayoreo;
                producto.CantidadMayoreo = variante.CantidadMayoreo;
                producto.Disponible = variante.Disponible;
                producto.Existencias = variante.Existencias;
                producto.SinFondo = variante.SinFondo;
                producto.OrdenEnGrupo = orden++;
                producto.Grupo = grupo;

                if (esNuevo) _context.Productos.Add(producto);

                await _context.SaveChangesAsync();

                if (!esNuevo)
                    _context.ProductoCategorias.RemoveRange(producto.ProductoCategorias);

                await AsignarCategoriasAsync(producto.Id, request.CategoriaIds);

                // Se borran de Cloudinary las fotos que salieron de la galería
                if (!esNuevo)
                {
                    foreach (var vieja in galeriaAnterior.Where(u =>
                        !galeria.Contains(u, StringComparer.OrdinalIgnoreCase)))
                    {
                        await _imagenes.BorrarPorUrlAsync(vieja);
                    }
                }

                conservados.Add(producto.Id);
            }

            // Las que el vendedor quitó de la pantalla dejan de ofrecerse, pero
            // siguen existiendo: un pedido viejo debe poder decir qué se vendió
            foreach (var sobrante in existentes.Where(p => !conservados.Contains(p.Id)))
                sobrante.Disponible = false;

            await _context.SaveChangesAsync();

            var guardados = await _context.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .Include(p => p.Grupo)
                .Where(p => p.GrupoId == grupo.Id)
                .OrderBy(p => p.OrdenEnGrupo)
                .ToListAsync();

            return Ok(new
            {
                grupoId = grupo.Id,
                nombre = grupo.Nombre,
                descripcion = grupo.Descripcion,
                variantes = guardados.Select(MapearProducto)
            });
        }

        /// <summary>
        /// Devuelve el grupo al que debe quedar el producto: el que mandaron,
        /// uno nuevo con el nombre dado, o null si se vende solo.
        ///
        /// Comprueba que el grupo sea del mismo vendedor. Sin eso, cualquiera
        /// podría meter su producto en el grupo de otro negocio.
        /// </summary>
        private async Task<(Guid? grupoId, string? error)> ResolverGrupoAsync(
            ProductoRequest request, Guid vendedorId)
        {
            if (request.GrupoId.HasValue)
            {
                var esSuyo = await _context.GruposProducto.AnyAsync(g =>
                    g.Id == request.GrupoId.Value && g.VendedorId == vendedorId);

                if (!esSuyo) return (null, "Ese grupo de productos no existe o no es tuyo.");

                return (request.GrupoId.Value, null);
            }

            var nombre = request.GrupoNuevo?.Trim();
            if (string.IsNullOrWhiteSpace(nombre)) return (null, null);

            // Mismo nombre, mismo grupo: así el vendedor que escribe de nuevo
            // "Bocina TWS" para el segundo color no acaba con dos grupos
            var existente = await _context.GruposProducto.FirstOrDefaultAsync(g =>
                g.VendedorId == vendedorId && g.Nombre.ToLower() == nombre.ToLower());

            if (existente != null) return (existente.Id, null);

            var grupo = new GrupoProducto
            {
                VendedorId = vendedorId,
                Nombre = nombre,
                Descripcion = request.Descripcion ?? string.Empty
            };

            _context.GruposProducto.Add(grupo);
            await _context.SaveChangesAsync();

            return (grupo.Id, null);
        }

        /// <summary>
        /// Deja el nombre que corresponde: con grupo, el del grupo más la
        /// variante ("Audífonos TWS — Rojo"); sin grupo, el que escribió el
        /// vendedor.
        ///
        /// Se guarda compuesto en lugar de armarse al mostrar, para que el
        /// carrito, el pedido y el mensaje de WhatsApp digan el color sin que
        /// ninguno de ellos tenga que saber que existen los grupos.
        /// </summary>
        private async Task PonerNombreDePresentacionAsync(Producto producto, string nombrePedido)
        {
            if (producto.GrupoId == null)
            {
                producto.Nombre = (nombrePedido ?? string.Empty).Trim();
                producto.NombreBusqueda = Buscador.Normalizar(
                    $"{producto.Nombre} {producto.Descripcion}");
                return;
            }

            var nombreGrupo = await _context.GruposProducto
                .Where(g => g.Id == producto.GrupoId.Value)
                .Select(g => g.Nombre)
                .FirstOrDefaultAsync();

            producto.Nombre = Atributos.NombreDePresentacion(
                nombreGrupo ?? nombrePedido, producto.AtributosJson);

            // El nombre cambió, así que la columna de búsqueda ya no corresponde
            producto.NombreBusqueda = Buscador.Normalizar(
                $"{producto.Nombre} {producto.Descripcion}");
        }

        /// <summary>
        /// La siguiente posición libre dentro del grupo.
        ///
        /// Importa que no se repitan: el catálogo elige como representante al de
        /// menor posición, y con un empate mostraría dos tarjetas del mismo
        /// producto.
        /// </summary>
        private async Task<int> SiguienteOrdenAsync(Guid? grupoId)
        {
            if (grupoId == null) return 0;

            var ultimo = await _context.Productos
                .Where(p => p.GrupoId == grupoId.Value)
                .MaxAsync(p => (int?)p.OrdenEnGrupo);

            return (ultimo ?? -1) + 1;
        }

        private static ProductoResponse MapearProducto(Producto producto)
        {
            return new ProductoResponse
            {
                Id = producto.Id,
                Nombre = producto.Nombre,
                Descripcion = producto.Descripcion,
                ImagenUrl = producto.ImagenUrl,
                PrecioMenudeo = producto.PrecioMenudeo,
                PrecioMayoreo = producto.PrecioMayoreo,
                CantidadMayoreo = producto.CantidadMayoreo,
                Disponible = producto.Disponible,
                Existencias = producto.Existencias,
                Imagenes = producto.Galeria,
                SinFondo = producto.SinFondo,
                GrupoId = producto.GrupoId,
                GrupoNombre = producto.Grupo?.Nombre ?? string.Empty,
                Atributos = Atributos.Leer(producto.AtributosJson)
                    .Select(a => new AtributoDto { Nombre = a.Nombre, Valor = a.Valor })
                    .ToList(),
                ResumenAtributos = producto.ResumenAtributos,
                OrdenEnGrupo = producto.OrdenEnGrupo,
                VendedorId = producto.VendedorId,
                Categorias = producto.ProductoCategorias
                    .Select(pc => new CategoriaResponse
                    {
                        Id = pc.Categoria?.Id ?? Guid.Empty,
                        Nombre = pc.Categoria?.Nombre ?? string.Empty,
                        Slug = pc.Categoria?.Slug ?? string.Empty,
                        Descripcion = pc.Categoria?.Descripcion ?? string.Empty,
                        CategoriaPadreId = pc.Categoria?.CategoriaPadreId,
                        Orden = pc.Categoria?.Orden ?? 0,
                        Activa = pc.Categoria?.Activa ?? false
                    }).ToList()
            };
        }
    }
}
