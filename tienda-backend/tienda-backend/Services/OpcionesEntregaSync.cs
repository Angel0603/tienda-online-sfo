using Microsoft.EntityFrameworkCore;
using tienda_backend.Data;
using tienda_backend.Models;

namespace tienda_backend.Services
{
    /// <summary>
    /// Mantiene las opciones de entrega al día con el perfil del vendedor.
    ///
    /// El vendedor captura una sola vez: sus locales y si reparte a domicilio.
    /// De ahí sale la lista que el bot le ofrece al cliente al cerrar el pedido.
    ///
    /// Se ejecuta después de guardar el perfil o un local, y es idempotente:
    /// correrlo dos veces seguidas no cambia nada.
    /// </summary>
    public class OpcionesEntregaSync
    {
        private readonly AppDbContext _db;
        private readonly ILogger<OpcionesEntregaSync> _log;

        public OpcionesEntregaSync(AppDbContext db, ILogger<OpcionesEntregaSync> log)
        {
            _db = db;
            _log = log;
        }

        public async Task SincronizarAsync(Guid vendedorId)
        {
            var vendedor = await _db.Vendedores
                .Include(v => v.Locales)
                .FirstOrDefaultAsync(v => v.Id == vendedorId);

            if (vendedor is null) return;

            // Las que ya estaban en la base de datos. Solo estas se pueden
            // desactivar al final; las que se creen ahora nacen vivas.
            var existentes = await _db.OpcionesEntrega
                .Where(o => o.VendedorId == vendedorId)
                .ToListAsync();

            // Por referencia y no por Id: una opción recién creada todavía no
            // tiene Id, porque lo genera la base de datos al guardar
            var vivas = new HashSet<OpcionEntrega>();

            SincronizarDomicilio(vendedor, existentes, vivas);
            SincronizarLocales(vendedor, existentes, vivas);

            // Nada se borra: un pedido viejo debe seguir diciendo cómo se
            // entregó, aunque ese local ya no exista
            foreach (var o in existentes.Where(o => o.Activa && !vivas.Contains(o)))
                o.Activa = false;

            await _db.SaveChangesAsync();

            _log.LogInformation(
                "Opciones de entrega sincronizadas para {Vendedor}: {Vivas} activas.",
                vendedorId, vivas.Count);
        }

        // ── Domicilio ─────────────────────────────────────────────────────────

        private void SincronizarDomicilio(
            Vendedor vendedor, List<OpcionEntrega> existentes, HashSet<OpcionEntrega> vivas)
        {
            // Si no reparte, el barrido final la desactiva. Se deja existir para
            // que, al volver a activar el reparto, recupere la misma opción y los
            // pedidos que la usaron sigan apuntando a algo con sentido.
            if (!vendedor.HaceEntregas) return;

            var domicilio = existentes.FirstOrDefault(
                o => o.Tipo == TipoEntrega.Domicilio && o.LocalId is null);

            if (domicilio is null)
            {
                domicilio = new OpcionEntrega
                {
                    VendedorId = vendedor.Id,
                    Tipo = TipoEntrega.Domicilio
                };
                _db.OpcionesEntrega.Add(domicilio);
            }

            domicilio.Nombre = "Entrega a domicilio";
            domicilio.Descripcion = DescripcionDomicilio(vendedor);
            domicilio.Activa = true;
            domicilio.Orden = 0;

            vivas.Add(domicilio);
        }

        /// <summary>Zona y costo en un renglón, para que el cliente lo lea al elegir.</summary>
        private static string DescripcionDomicilio(Vendedor v)
        {
            var partes = new List<string>();

            if (!string.IsNullOrWhiteSpace(v.ZonaEntrega)) partes.Add(v.ZonaEntrega.Trim());
            if (!string.IsNullOrWhiteSpace(v.CostoEntrega)) partes.Add(v.CostoEntrega.Trim());

            if (v.PedidoMinimo is > 0)
                partes.Add($"Pedido mínimo ${v.PedidoMinimo:0.##}");

            return partes.Count > 0
                ? string.Join(" · ", partes)
                : "Te lo llevamos a tu domicilio";
        }

        // ── Locales ───────────────────────────────────────────────────────────

        private void SincronizarLocales(
            Vendedor vendedor, List<OpcionEntrega> existentes, HashSet<OpcionEntrega> vivas)
        {
            var orden = 1;

            foreach (var local in vendedor.Locales.Where(l => l.Activo).OrderBy(l => l.Orden))
            {
                var opcion = existentes.FirstOrDefault(o => o.LocalId == local.Id)
                             ?? AdoptarAntigua(local, existentes, vivas);

                if (opcion is null)
                {
                    opcion = new OpcionEntrega
                    {
                        VendedorId = vendedor.Id,
                        Tipo = TipoEntrega.RecogerEnTienda
                    };
                    _db.OpcionesEntrega.Add(opcion);
                }

                opcion.LocalId = local.Id;
                opcion.Nombre = NombreDeLocal(local);
                opcion.Descripcion = DescripcionDeLocal(local);
                opcion.Activa = true;
                opcion.Orden = orden++;

                vivas.Add(opcion);
            }
        }

        /// <summary>
        /// Reaprovecha una opción vieja, capturada a mano, que se llama igual que
        /// el local.
        ///
        /// Sin esto, al estrenar esto el vendedor vería cada sucursal duplicada:
        /// la que escribió él y la generada. Y un pedido en curso que apuntaba a
        /// la vieja se quedaría apuntando a una opción desactivada.
        /// </summary>
        private static OpcionEntrega? AdoptarAntigua(
            LocalVendedor local, List<OpcionEntrega> existentes, HashSet<OpcionEntrega> vivas)
        {
            var nombres = new[] { local.Nombre.Trim(), NombreDeLocal(local) };

            return existentes.FirstOrDefault(o =>
                o.LocalId is null
                && o.Tipo == TipoEntrega.RecogerEnTienda
                && !vivas.Contains(o)
                && nombres.Any(n => string.Equals(o.Nombre.Trim(), n,
                    StringComparison.OrdinalIgnoreCase)));
        }

        private static string NombreDeLocal(LocalVendedor local)
        {
            var nombre = local.Nombre.Trim();
            if (string.IsNullOrEmpty(nombre)) return "Recoger en el local";

            // "Sucursal Centro" se queda igual; "Centro" se vuelve "Local Centro",
            // para que el cliente entienda que es un punto de recogida
            var yaSeExplica = nombre.StartsWith("local", StringComparison.OrdinalIgnoreCase)
                              || nombre.StartsWith("sucursal", StringComparison.OrdinalIgnoreCase)
                              || nombre.StartsWith("tienda", StringComparison.OrdinalIgnoreCase);

            return yaSeExplica ? nombre : $"Local {nombre}";
        }

        private static string DescripcionDeLocal(LocalVendedor local)
        {
            var partes = new List<string>();

            if (!string.IsNullOrWhiteSpace(local.Direccion)) partes.Add(local.Direccion.Trim());
            if (!string.IsNullOrWhiteSpace(local.Referencia)) partes.Add(local.Referencia.Trim());

            return partes.Count > 0
                ? string.Join(" · ", partes)
                : "Pasa por tu pedido";
        }
    }
}
