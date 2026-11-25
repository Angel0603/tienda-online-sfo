using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.DTOs;
using tienda_backend.Models;

namespace tienda_backend.Controllers
{
    /// <summary>
    /// Los grupos de productos del vendedor con sesión abierta.
    ///
    /// Sirven para que, al dar de alta el segundo color de algo, pueda elegir el
    /// grupo que ya creó en vez de volver a escribir el nombre y arriesgarse a
    /// crear uno repetido.
    ///
    /// No hay alta por aquí: un grupo nace cuando el vendedor crea un producto y
    /// escribe el nombre del grupo. Un grupo vacío no le sirve a nadie.
    /// </summary>
    [ApiController]
    [Route("api/grupos-producto")]
    [Authorize]
    public class GruposProductoController : ControllerBase
    {
        private readonly AppDbContext _db;

        public GruposProductoController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<ActionResult<List<GrupoResponse>>> Mios()
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var grupos = await _db.GruposProducto
                .Where(g => g.VendedorId == vendedorId.Value)
                .OrderBy(g => g.Nombre)
                .Select(g => new GrupoResponse
                {
                    Id = g.Id,
                    Nombre = g.Nombre,
                    Descripcion = g.Descripcion,
                    TotalPresentaciones = g.Productos.Count
                })
                .ToListAsync();

            return Ok(grupos);
        }

        /// <summary>
        /// Un grupo con TODAS sus presentaciones, incluidas las no disponibles.
        ///
        /// Es lo que carga la pantalla al editar. A diferencia del detalle
        /// público, aquí sí se ven las que están apagadas: el vendedor tiene que
        /// poder volver a encenderlas.
        /// </summary>
        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Obtener(Guid id)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var grupo = await _db.GruposProducto
                .FirstOrDefaultAsync(g => g.Id == id && g.VendedorId == vendedorId.Value);

            if (grupo == null) return NotFound();

            var presentaciones = await _db.Productos
                .Include(p => p.ProductoCategorias)
                    .ThenInclude(pc => pc.Categoria)
                .Where(p => p.GrupoId == id)
                .OrderBy(p => p.OrdenEnGrupo)
                .ToListAsync();

            return Ok(new
            {
                grupoId = grupo.Id,
                nombre = grupo.Nombre,
                descripcion = grupo.Descripcion,
                // Las categorías son del producto, pero en la pantalla se
                // capturan una sola vez: se toman las de la primera presentación
                categoriaIds = presentaciones.FirstOrDefault()?.ProductoCategorias
                    .Select(pc => pc.CategoriaId).ToList() ?? new List<Guid>(),
                variantes = presentaciones.Select(p => new
                {
                    id = p.Id,
                    atributos = Atributos.Leer(p.AtributosJson)
                        .Select(a => new { nombre = a.Nombre, valor = a.Valor }),
                    imagenUrl = p.ImagenUrl,
                    imagenes = p.Galeria,
                    precioMenudeo = p.PrecioMenudeo,
                    precioMayoreo = p.PrecioMayoreo,
                    cantidadMayoreo = p.CantidadMayoreo,
                    disponible = p.Disponible,
                    existencias = p.Existencias,
                    descripcion = p.Descripcion
                })
            });
        }

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<GrupoResponse>> Actualizar(Guid id, GrupoResponse request)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var grupo = await _db.GruposProducto
                .FirstOrDefaultAsync(g => g.Id == id && g.VendedorId == vendedorId.Value);

            if (grupo == null) return NotFound();

            var nombre = (request.Nombre ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(nombre))
                return BadRequest(new { message = "El grupo necesita un nombre." });

            grupo.Nombre = nombre;
            grupo.Descripcion = (request.Descripcion ?? string.Empty).Trim();

            // Los nombres de las presentaciones llevan el del grupo dentro
            // ("Audífonos TWS — Rojo"), así que renombrar el grupo tiene que
            // rehacerlos: si no, el catálogo seguiría mostrando el nombre viejo.
            var presentaciones = await _db.Productos
                .Where(p => p.GrupoId == grupo.Id)
                .ToListAsync();

            foreach (var p in presentaciones)
                p.Nombre = Atributos.NombreDePresentacion(grupo.Nombre, p.AtributosJson);

            await _db.SaveChangesAsync();

            return Ok(new GrupoResponse
            {
                Id = grupo.Id,
                Nombre = grupo.Nombre,
                Descripcion = grupo.Descripcion,
                TotalPresentaciones = await _db.Productos.CountAsync(p => p.GrupoId == grupo.Id)
            });
        }

        /// <summary>
        /// Deshace el grupo. Sus productos no se borran: quedan sueltos y se
        /// venden por separado, cada uno con su tarjeta en el catálogo.
        /// </summary>
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Eliminar(Guid id)
        {
            var vendedorId = VendedorActual();
            if (vendedorId == null) return Unauthorized();

            var grupo = await _db.GruposProducto
                .FirstOrDefaultAsync(g => g.Id == id && g.VendedorId == vendedorId.Value);

            if (grupo == null) return NotFound();

            // La relación está configurada con SetNull, así que los productos
            // sobreviven con GrupoId en null
            _db.GruposProducto.Remove(grupo);
            await _db.SaveChangesAsync();

            return NoContent();
        }

        private Guid? VendedorActual() =>
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id : null;
    }
}
