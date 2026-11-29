using Microsoft.EntityFrameworkCore;
using tienda_backend.Models;

namespace tienda_backend.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Vendedor> Vendedores { get; set; }
        public DbSet<Producto> Productos { get; set; }
        public DbSet<GrupoProducto> GruposProducto { get; set; }
        public DbSet<Cliente> Clientes { get; set; }
        public DbSet<OpcionEntrega> OpcionesEntrega { get; set; }
        public DbSet<Pedido> Pedidos { get; set; }
        public DbSet<ItemPedido> ItemsPedido { get; set; }
        public DbSet<Categoria> Categorias { get; set; }
        public DbSet<ProductoCategoria> ProductoCategorias { get; set; }
        public DbSet<LocalVendedor> LocalesVendedor { get; set; }
        public DbSet<CarritoTemporal> CarritosTemporales { get; set; }
        public DbSet<AvisoPedido> Avisos => Set<AvisoPedido>();
        public DbSet<ClienteBloqueado> ClientesBloqueados => Set<ClienteBloqueado>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Clientes bloqueados
            modelBuilder.Entity<ClienteBloqueado>(e =>
            {
                e.HasKey(c => c.Id);
                e.Property(c => c.Telefono).IsRequired().HasMaxLength(25);
                e.Property(c => c.Motivo).HasMaxLength(300);
                e.Property(c => c.Nombre).HasMaxLength(100);

                // Un número bloqueado una sola vez por vendedor: bloquear dos
                // veces al mismo es la misma intención, no dos
                e.HasIndex(c => new { c.VendedorId, c.Telefono }).IsUnique();

                e.HasOne(c => c.Vendedor)
                 .WithMany()
                 .HasForeignKey(c => c.VendedorId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // Vendedor
            modelBuilder.Entity<Vendedor>(e =>
            {
                e.HasKey(v => v.Id);
                e.Property(v => v.Id).HasDefaultValueSql("gen_random_uuid()");
                e.HasIndex(v => v.Email).IsUnique();
                e.Property(v => v.Nombre).IsRequired().HasMaxLength(100);
                e.Property(v => v.Email).IsRequired().HasMaxLength(150);
                e.Property(v => v.PasswordHash).IsRequired();
                e.Property(v => v.WhatsappNumero).HasMaxLength(20);

                // Opcional: null = el vendedor atiende desde el WhatsApp del negocio
                e.Property(v => v.NumeroAviso).HasMaxLength(20);

                // Reglas derivadas de otros campos, no son columnas
                e.Ignore(v => v.NumeroAvisoEfectivo);
                e.Ignore(v => v.PerfilCompleto);

                // ── Perfil público ────────────────────────────────────────
                // El slug va en la URL de su página, así que es único entre los
                // vendedores que lo tienen. El índice filtrado deja que varios
                // estén en null mientras no se les genere.
                e.Property(v => v.Slug).HasMaxLength(80);
                e.HasIndex(v => v.Slug)
                 .IsUnique()
                 .HasFilter("\"Slug\" IS NOT NULL");

                e.Property(v => v.Descripcion).HasMaxLength(1000);
                e.Property(v => v.LogoUrl).HasMaxLength(500);

                // El horario de atención ya no está aquí: vive en cada local.
                // Aquí queda solo el de reparto, que es del vendedor.
                e.Property(v => v.ZonaEntrega).HasMaxLength(300);
                e.Property(v => v.CostoEntrega).HasMaxLength(200);
                e.Property(v => v.HorariosEntregaJson).HasColumnType("text");
                e.Property(v => v.PedidoMinimo).HasColumnType("decimal(10,2)");

                // Instancia de Evolution: única entre los vendedores que la tienen.
                // El índice filtrado deja que varios vendedores la tengan en null.
                e.Property(v => v.EvolutionInstance).HasMaxLength(60);
                e.HasIndex(v => v.EvolutionInstance)
                 .IsUnique()
                 .HasFilter("\"EvolutionInstance\" IS NOT NULL");

                e.Property(v => v.Rol)
                 .HasConversion<string>()
                 .HasMaxLength(20)
                 .HasDefaultValue(RolUsuario.Vendedor);
            });

            // LocalVendedor: las sucursales del vendedor
            modelBuilder.Entity<LocalVendedor>(e =>
            {
                e.HasKey(l => l.Id);
                e.Property(l => l.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(l => l.Nombre).IsRequired().HasMaxLength(120);
                e.Property(l => l.Direccion).HasMaxLength(300);
                e.Property(l => l.Referencia).HasMaxLength(300);
                e.Property(l => l.Encargado).HasMaxLength(100);
                e.Property(l => l.FotoUrl).HasMaxLength(500);
                e.Property(l => l.HorariosJson).HasColumnType("text");

                // Calculadas a partir de otros campos, no son columnas
                e.Ignore(l => l.TieneUbicacion);
                e.Ignore(l => l.TieneHorario);

                e.HasOne(l => l.Vendedor)
                 .WithMany(v => v.Locales)
                 .HasForeignKey(l => l.VendedorId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // Producto
            modelBuilder.Entity<Producto>(e =>
            {
                e.HasKey(p => p.Id);
                e.Property(p => p.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(p => p.Nombre).IsRequired().HasMaxLength(150);
                e.Property(p => p.PrecioMenudeo).HasColumnType("decimal(10,2)");
                e.Property(p => p.PrecioMayoreo).HasColumnType("decimal(10,2)");
                e.Property(p => p.AtributosJson).HasColumnType("text");
                e.Property(p => p.ImagenesJson).HasColumnType("text");
                e.Property(p => p.NombreBusqueda).HasMaxLength(600);

                // El buscador filtra por esta columna en cada tecleo
                e.HasIndex(p => p.NombreBusqueda);

                e.HasOne(p => p.Vendedor)
                 .WithMany(v => v.Productos)
                 .HasForeignKey(p => p.VendedorId)
                 .OnDelete(DeleteBehavior.Cascade);

                // SetNull y no Cascade: deshacer un grupo debe dejar sus
                // productos sueltos, nunca borrarlos. Un color que se vendía
                // sigue existiendo aunque el grupo desaparezca.
                e.HasOne(p => p.Grupo)
                 .WithMany(g => g.Productos)
                 .HasForeignKey(p => p.GrupoId)
                 .OnDelete(DeleteBehavior.SetNull);

                // El catálogo arma cada tarjeta a partir de un grupo
                e.HasIndex(p => p.GrupoId);

                // Calculada a partir del JSON, no es columna
                e.Ignore(p => p.Agotado);
                e.Ignore(p => p.ResumenAtributos);
                e.Ignore(p => p.Galeria);
            });

            // GrupoProducto: el mismo artículo en varias presentaciones
            modelBuilder.Entity<GrupoProducto>(e =>
            {
                e.HasKey(g => g.Id);
                e.Property(g => g.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(g => g.Nombre).IsRequired().HasMaxLength(150);
                e.Property(g => g.Descripcion).HasMaxLength(2000);

                e.HasOne(g => g.Vendedor)
                 .WithMany()
                 .HasForeignKey(g => g.VendedorId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(g => g.VendedorId);
            });

            // Categoria: global a toda la tienda, con dos niveles
            modelBuilder.Entity<Categoria>(e =>
            {
                e.HasKey(c => c.Id);
                e.Property(c => c.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(c => c.Nombre).IsRequired().HasMaxLength(100);
                e.Property(c => c.Descripcion).HasMaxLength(300);

                // El slug identifica la categoría de forma estable: es lo que
                // permite volver a sembrar el catálogo sin duplicar filas.
                e.Property(c => c.Slug).IsRequired().HasMaxLength(180);
                e.HasIndex(c => c.Slug).IsUnique();

                // Para listar las hijas de una principal sin recorrer la tabla
                e.HasIndex(c => c.CategoriaPadreId);

                // Restrict y no Cascade: borrar una principal con subcategorías
                // vivas se niega en el controlador, no se silencia aquí.
                e.HasOne(c => c.CategoriaPadre)
                 .WithMany(c => c.Subcategorias)
                 .HasForeignKey(c => c.CategoriaPadreId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ProductoCategoria (tabla intermedia)
            modelBuilder.Entity<ProductoCategoria>(e =>
            {
                e.HasKey(pc => new { pc.ProductoId, pc.CategoriaId });
                e.HasOne(pc => pc.Producto)
                 .WithMany(p => p.ProductoCategorias)
                 .HasForeignKey(pc => pc.ProductoId)
                 .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(pc => pc.Categoria)
                 .WithMany(c => c.ProductoCategorias)
                 .HasForeignKey(pc => pc.CategoriaId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // Cliente
            modelBuilder.Entity<Cliente>(e =>
            {
                e.HasKey(c => c.Id);
                e.Property(c => c.Id).HasDefaultValueSql("gen_random_uuid()");
                e.HasIndex(c => c.WhatsappNumero).IsUnique();
                e.Property(c => c.WhatsappNumero).IsRequired().HasMaxLength(20);
                e.Property(c => c.Nombre).HasMaxLength(100);
            });

            // OpcionEntrega
            modelBuilder.Entity<OpcionEntrega>(e =>
            {
                e.HasKey(o => o.Id);
                e.Property(o => o.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(o => o.Nombre).IsRequired().HasMaxLength(100);
                e.Property(o => o.Tipo).HasConversion<string>();

                // LocalId es un Guid suelto, SIN clave foránea a LocalesVendedor,
                // a propósito: si el vendedor borra el local, la opción se
                // desactiva pero sobrevive, y los pedidos que la usaron conservan
                // su dato. Con cascada se irían con el local.
                e.HasIndex(o => o.LocalId);
                e.HasOne(o => o.Vendedor)
                 .WithMany()
                 .HasForeignKey(o => o.VendedorId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // Pedido
            modelBuilder.Entity<Pedido>(e =>
            {
                e.HasKey(p => p.Id);
                e.Property(p => p.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(p => p.Total).HasColumnType("decimal(10,2)");
                e.Property(p => p.Estado).HasConversion<string>();
                e.HasOne(p => p.OpcionEntrega)
                 .WithMany()
                 .HasForeignKey(p => p.OpcionEntregaId)
                 .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(p => p.Vendedor)
                 .WithMany(v => v.Pedidos)
                 .HasForeignKey(p => p.VendedorId)
                 .OnDelete(DeleteBehavior.Restrict);
                e.HasOne(p => p.Cliente)
                 .WithMany(c => c.Pedidos)
                 .HasForeignKey(p => p.ClienteId)
                 .OnDelete(DeleteBehavior.Restrict);
                e.Property(p => p.NumeroPedido).ValueGeneratedOnAdd();

                // Único entre los que lo tienen. El índice filtrado deja que
                // los pedidos viejos sigan en null.
                e.Property(p => p.CodigoConsulta).HasMaxLength(16);
                e.HasIndex(p => p.CodigoConsulta)
                 .IsUnique()
                 .HasFilter("\"CodigoConsulta\" IS NOT NULL");
            });

            modelBuilder.HasSequence<int>("pedido_numero_seq")
                .StartsAt(1000)
                .IncrementsBy(1);

            modelBuilder.Entity<Pedido>()
                .Property(p => p.NumeroPedido)
                .HasDefaultValueSql("nextval('pedido_numero_seq')");

            // ItemPedido
            modelBuilder.Entity<ItemPedido>(e =>
            {
                e.HasKey(i => i.Id);
                e.Property(i => i.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(i => i.PrecioUnitario).HasColumnType("decimal(10,2)");
                e.Property(i => i.TipoPrecio).HasConversion<string>();
                e.HasOne(i => i.Pedido)
                 .WithMany(p => p.Items)
                 .HasForeignKey(i => i.PedidoId)
                 .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(i => i.Producto)
                 .WithMany(p => p.ItemsPedido)
                 .HasForeignKey(i => i.ProductoId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // CarritoTemporal
            modelBuilder.Entity<CarritoTemporal>(e =>
            {
                e.HasKey(c => c.Id);
                e.Property(c => c.Id).HasDefaultValueSql("gen_random_uuid()");
                e.Property(c => c.Codigo).IsRequired().HasMaxLength(10);
                e.HasIndex(c => c.Codigo).IsUnique();
                e.Property(c => c.VendedoresUsadosJson)
                 .IsRequired()
                 .HasDefaultValue("[]");
            });
        }
    }
}
