using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.Infra;

namespace tienda_backend.Services
{
    /// <summary>
    /// Llena la columna de búsqueda de los productos que se crearon antes de
    /// que existiera.
    ///
    /// Corre al arrancar y solo toca los que la tienen vacía, así que a partir
    /// de la segunda vez no hace nada. Se hace aquí y no en la migración para
    /// no tener que editar a mano el archivo que genera Entity Framework.
    /// </summary>
    public class BuscadorSeeder
    {
        private readonly AppDbContext _db;
        private readonly ILogger<BuscadorSeeder> _log;

        public BuscadorSeeder(AppDbContext db, ILogger<BuscadorSeeder> log)
        {
            _db = db;
            _log = log;
        }

        public async Task RellenarAsync()
        {
            var pendientes = await _db.Productos
                .Where(p => p.NombreBusqueda == null || p.NombreBusqueda == "")
                .ToListAsync();

            if (pendientes.Count == 0) return;

            foreach (var producto in pendientes)
            {
                producto.NombreBusqueda = Buscador.Normalizar(
                    $"{producto.Nombre} {producto.Descripcion}");
            }

            await _db.SaveChangesAsync();

            _log.LogInformation(
                "Buscador: se normalizaron {Cuantos} productos que no tenían índice de búsqueda.",
                pendientes.Count);
        }
    }
}
