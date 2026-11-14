using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.Models;

namespace tienda_backend.Services
{
    /// <summary>
    /// Carga el catálogo de categorías desde Data/categorias-seed.json.
    ///
    /// Se ejecuta al arrancar y es idempotente: compara por Slug y solo agrega
    /// lo que falta. Así se puede ampliar el archivo y reiniciar sin duplicar
    /// nada, y sin tocar las categorías que ya tengan productos asignados.
    ///
    /// No borra ni desactiva lo que esté en la base y no esté en el archivo: si
    /// se quita una categoría del archivo, la decisión de apagarla es del
    /// administrador, desde el panel.
    /// </summary>
    public class CategoriaSeeder
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _entorno;
        private readonly ILogger<CategoriaSeeder> _log;

        private const string RutaArchivo = "Data/categorias-seed.json";

        public CategoriaSeeder(
            AppDbContext context,
            IWebHostEnvironment entorno,
            ILogger<CategoriaSeeder> log)
        {
            _context = context;
            _entorno = entorno;
            _log = log;
        }

        private sealed class SemillaRaiz
        {
            public List<SemillaCategoria> Categorias { get; set; } = new();
        }

        private sealed class SemillaCategoria
        {
            public string Nombre { get; set; } = string.Empty;
            public string Slug { get; set; } = string.Empty;
            public int Orden { get; set; }
            public List<SemillaCategoria> Subcategorias { get; set; } = new();
        }

        public async Task SembrarAsync(CancellationToken ct = default)
        {
            var ruta = Path.Combine(_entorno.ContentRootPath, RutaArchivo);

            if (!File.Exists(ruta))
            {
                _log.LogWarning(
                    "No se encontró {Ruta}: no se sembraron categorías. " +
                    "Revisa que el archivo esté marcado para copiarse a la salida.",
                    RutaArchivo);
                return;
            }

            SemillaRaiz? semilla;
            try
            {
                await using var archivo = File.OpenRead(ruta);
                semilla = await JsonSerializer.DeserializeAsync<SemillaRaiz>(
                    archivo,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                    ct);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "El archivo de categorías no se pudo leer.");
                return;
            }

            if (semilla is null || semilla.Categorias.Count == 0)
            {
                _log.LogWarning("El archivo de categorías está vacío.");
                return;
            }

            // Lo que ya existe, por slug: así la siembra no depende del orden ni
            // duplica nada si se corre dos veces.
            var existentes = await _context.Categorias
                .ToDictionaryAsync(c => c.Slug, ct);

            var nuevas = 0;

            foreach (var principal in semilla.Categorias)
            {
                if (string.IsNullOrWhiteSpace(principal.Slug)) continue;

                if (!existentes.TryGetValue(principal.Slug, out var padre))
                {
                    padre = new Categoria
                    {
                        Id = Guid.NewGuid(),
                        Nombre = principal.Nombre.Trim(),
                        Slug = principal.Slug,
                        Orden = principal.Orden,
                        CategoriaPadreId = null,
                        Activa = true
                    };
                    _context.Categorias.Add(padre);
                    existentes[padre.Slug] = padre;
                    nuevas++;
                }

                foreach (var sub in principal.Subcategorias)
                {
                    if (string.IsNullOrWhiteSpace(sub.Slug)) continue;
                    if (existentes.ContainsKey(sub.Slug)) continue;

                    var hija = new Categoria
                    {
                        Id = Guid.NewGuid(),
                        Nombre = sub.Nombre.Trim(),
                        Slug = sub.Slug,
                        Orden = sub.Orden,
                        CategoriaPadreId = padre.Id,
                        Activa = true
                    };
                    _context.Categorias.Add(hija);
                    existentes[hija.Slug] = hija;
                    nuevas++;
                }
            }

            if (nuevas == 0)
            {
                _log.LogInformation("Categorías al día: no había nada nuevo que sembrar.");
                return;
            }

            await _context.SaveChangesAsync(ct);
            _log.LogInformation("Se sembraron {Nuevas} categorías.", nuevas);
        }
    }
}
