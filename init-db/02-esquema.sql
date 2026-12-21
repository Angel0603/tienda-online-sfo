CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE TABLE "Clientes" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "WhatsappNumero" character varying(20) NOT NULL,
        "Nombre" character varying(100) NOT NULL,
        "Direccion" text NOT NULL,
        "PrimerContacto" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Clientes" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE TABLE "Vendedores" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Nombre" character varying(100) NOT NULL,
        "Email" character varying(150) NOT NULL,
        "PasswordHash" text NOT NULL,
        "WhatsappNumero" character varying(20) NOT NULL,
        "Activo" boolean NOT NULL,
        "CreadoEn" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Vendedores" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE TABLE "Pedidos" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "VendedorId" uuid NOT NULL,
        "ClienteId" uuid NOT NULL,
        "Estado" text NOT NULL,
        "DireccionEntrega" text NOT NULL,
        "Total" numeric(10,2) NOT NULL,
        "CreadoEn" timestamp with time zone NOT NULL,
        "ActualizadoEn" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Pedidos" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Pedidos_Clientes_ClienteId" FOREIGN KEY ("ClienteId") REFERENCES "Clientes" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Pedidos_Vendedores_VendedorId" FOREIGN KEY ("VendedorId") REFERENCES "Vendedores" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE TABLE "Productos" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "VendedorId" uuid NOT NULL,
        "Nombre" character varying(150) NOT NULL,
        "Descripcion" text NOT NULL,
        "ImagenUrl" text NOT NULL,
        "PrecioMenudeo" numeric(10,2) NOT NULL,
        "PrecioMayoreo" numeric(10,2) NOT NULL,
        "CantidadMayoreo" integer NOT NULL,
        "Disponible" boolean NOT NULL,
        CONSTRAINT "PK_Productos" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Productos_Vendedores_VendedorId" FOREIGN KEY ("VendedorId") REFERENCES "Vendedores" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE TABLE "ItemsPedido" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "PedidoId" uuid NOT NULL,
        "ProductoId" uuid NOT NULL,
        "Cantidad" integer NOT NULL,
        "PrecioUnitario" numeric(10,2) NOT NULL,
        "TipoPrecio" text NOT NULL,
        CONSTRAINT "PK_ItemsPedido" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ItemsPedido_Pedidos_PedidoId" FOREIGN KEY ("PedidoId") REFERENCES "Pedidos" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ItemsPedido_Productos_ProductoId" FOREIGN KEY ("ProductoId") REFERENCES "Productos" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Clientes_WhatsappNumero" ON "Clientes" ("WhatsappNumero");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE INDEX "IX_ItemsPedido_PedidoId" ON "ItemsPedido" ("PedidoId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE INDEX "IX_ItemsPedido_ProductoId" ON "ItemsPedido" ("ProductoId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE INDEX "IX_Pedidos_ClienteId" ON "Pedidos" ("ClienteId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE INDEX "IX_Pedidos_VendedorId" ON "Pedidos" ("VendedorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE INDEX "IX_Productos_VendedorId" ON "Productos" ("VendedorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Vendedores_Email" ON "Vendedores" ("Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20260826073801_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20260826073801_InitialCreate', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017202729_AgregaOpcionesEntrega') THEN
    ALTER TABLE "Pedidos" ADD "FechaRecogida" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017202729_AgregaOpcionesEntrega') THEN
    ALTER TABLE "Pedidos" ADD "OpcionEntregaId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017202729_AgregaOpcionesEntrega') THEN
    CREATE TABLE "OpcionesEntrega" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "VendedorId" uuid NOT NULL,
        "Nombre" character varying(100) NOT NULL,
        "Descripcion" text NOT NULL,
        "Tipo" text NOT NULL,
        "Activa" boolean NOT NULL,
        CONSTRAINT "PK_OpcionesEntrega" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_OpcionesEntrega_Vendedores_VendedorId" FOREIGN KEY ("VendedorId") REFERENCES "Vendedores" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017202729_AgregaOpcionesEntrega') THEN
    CREATE INDEX "IX_Pedidos_OpcionEntregaId" ON "Pedidos" ("OpcionEntregaId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017202729_AgregaOpcionesEntrega') THEN
    CREATE INDEX "IX_OpcionesEntrega_VendedorId" ON "OpcionesEntrega" ("VendedorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017202729_AgregaOpcionesEntrega') THEN
    ALTER TABLE "Pedidos" ADD CONSTRAINT "FK_Pedidos_OpcionesEntrega_OpcionEntregaId" FOREIGN KEY ("OpcionEntregaId") REFERENCES "OpcionesEntrega" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017202729_AgregaOpcionesEntrega') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261017202729_AgregaOpcionesEntrega', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261020234533_AgregaCategorias') THEN
    CREATE TABLE "Categorias" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "VendedorId" uuid NOT NULL,
        "Nombre" character varying(100) NOT NULL,
        "Descripcion" text NOT NULL,
        "Activa" boolean NOT NULL,
        CONSTRAINT "PK_Categorias" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Categorias_Vendedores_VendedorId" FOREIGN KEY ("VendedorId") REFERENCES "Vendedores" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261020234533_AgregaCategorias') THEN
    CREATE TABLE "ProductoCategorias" (
        "ProductoId" uuid NOT NULL,
        "CategoriaId" uuid NOT NULL,
        CONSTRAINT "PK_ProductoCategorias" PRIMARY KEY ("ProductoId", "CategoriaId"),
        CONSTRAINT "FK_ProductoCategorias_Categorias_CategoriaId" FOREIGN KEY ("CategoriaId") REFERENCES "Categorias" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ProductoCategorias_Productos_ProductoId" FOREIGN KEY ("ProductoId") REFERENCES "Productos" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261020234533_AgregaCategorias') THEN
    CREATE INDEX "IX_Categorias_VendedorId" ON "Categorias" ("VendedorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261020234533_AgregaCategorias') THEN
    CREATE INDEX "IX_ProductoCategorias_CategoriaId" ON "ProductoCategorias" ("CategoriaId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261020234533_AgregaCategorias') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261020234533_AgregaCategorias', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261030231935_AgregaCarritoTemporal') THEN
    CREATE TABLE "CarritosTemporales" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Codigo" character varying(10) NOT NULL,
        "VendedorId" uuid NOT NULL,
        "ItemsJson" text NOT NULL,
        "Total" numeric NOT NULL,
        "CreadoEn" timestamp with time zone NOT NULL,
        "ExpiraEn" timestamp with time zone NOT NULL,
        "Usado" boolean NOT NULL,
        CONSTRAINT "PK_CarritosTemporales" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261030231935_AgregaCarritoTemporal') THEN
    CREATE UNIQUE INDEX "IX_CarritosTemporales_Codigo" ON "CarritosTemporales" ("Codigo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261030231935_AgregaCarritoTemporal') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261030231935_AgregaCarritoTemporal', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261031002409_AgregaNumeroPedido') THEN
    CREATE SEQUENCE pedido_numero_seq AS integer START WITH 1000 INCREMENT BY 1 NO CYCLE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261031002409_AgregaNumeroPedido') THEN
    ALTER TABLE "Pedidos" ADD "NumeroPedido" integer NOT NULL DEFAULT (nextval('pedido_numero_seq'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261031002409_AgregaNumeroPedido') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261031002409_AgregaNumeroPedido', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261110022740_AvisosPedido') THEN
    CREATE TABLE "Avisos" (
        "Id" uuid NOT NULL,
        "PedidoId" uuid NOT NULL,
        "Mensaje" text NOT NULL,
        "EnviadoWhatsapp" boolean NOT NULL,
        "CreadoEn" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Avisos" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Avisos_Pedidos_PedidoId" FOREIGN KEY ("PedidoId") REFERENCES "Pedidos" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261110022740_AvisosPedido') THEN
    CREATE INDEX "IX_Avisos_PedidoId" ON "Avisos" ("PedidoId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261110022740_AvisosPedido') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261110022740_AvisosPedido', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111013637_NumeroAlternoPedido') THEN
    ALTER TABLE "Pedidos" ADD "NumeroAlterno" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261111013637_NumeroAlternoPedido') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261111013637_NumeroAlternoPedido', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112073421_VendedorRolEInstancia') THEN
    ALTER TABLE "Vendedores" ADD "EvolutionInstance" character varying(60);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112073421_VendedorRolEInstancia') THEN
    ALTER TABLE "Vendedores" ADD "Rol" character varying(20) NOT NULL DEFAULT 'Vendedor';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112073421_VendedorRolEInstancia') THEN
    ALTER TABLE "CarritosTemporales" ALTER COLUMN "VendedorId" DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112073421_VendedorRolEInstancia') THEN
    ALTER TABLE "CarritosTemporales" ADD "VendedoresUsadosJson" text NOT NULL DEFAULT '[]';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112073421_VendedorRolEInstancia') THEN
    CREATE UNIQUE INDEX "IX_Vendedores_EvolutionInstance" ON "Vendedores" ("EvolutionInstance") WHERE "EvolutionInstance" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112073421_VendedorRolEInstancia') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261112073421_VendedorRolEInstancia', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112081711_NumeroAvisoVendedor') THEN
    ALTER TABLE "Vendedores" ADD "NumeroAviso" character varying(20);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261112081711_NumeroAvisoVendedor') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261112081711_NumeroAvisoVendedor', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114011838_CategoriasGlobales') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261114011838_CategoriasGlobales', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    ALTER TABLE "Categorias" DROP CONSTRAINT "FK_Categorias_Vendedores_VendedorId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    DROP INDEX "IX_Categorias_VendedorId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    ALTER TABLE "Categorias" DROP COLUMN "VendedorId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    ALTER TABLE "Categorias" ALTER COLUMN "Descripcion" TYPE character varying(300);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    ALTER TABLE "Categorias" ADD "CategoriaPadreId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    ALTER TABLE "Categorias" ADD "Orden" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    ALTER TABLE "Categorias" ADD "Slug" character varying(180) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    CREATE INDEX "IX_Categorias_CategoriaPadreId" ON "Categorias" ("CategoriaPadreId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    CREATE UNIQUE INDEX "IX_Categorias_Slug" ON "Categorias" ("Slug");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    ALTER TABLE "Categorias" ADD CONSTRAINT "FK_Categorias_Categorias_CategoriaPadreId" FOREIGN KEY ("CategoriaPadreId") REFERENCES "Categorias" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261114013138_CategoriasArbol') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261114013138_CategoriasArbol', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "AceptaEfectivo" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "AceptaTarjeta" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "AceptaTransferencia" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "AnioInicio" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "CostoEntrega" character varying(200) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "Descripcion" character varying(1000) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "HaceEntregas" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "HorarioEntrega" character varying(200) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "HorariosJson" text NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "LogoUrl" character varying(500) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "PedidoMinimo" numeric(10,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "Slug" character varying(80);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    ALTER TABLE "Vendedores" ADD "ZonaEntrega" character varying(300) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    CREATE TABLE "LocalesVendedor" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "VendedorId" uuid NOT NULL,
        "Nombre" character varying(120) NOT NULL,
        "Direccion" character varying(300) NOT NULL,
        "Referencia" character varying(300) NOT NULL,
        "Latitud" double precision,
        "Longitud" double precision,
        "Encargado" character varying(100) NOT NULL,
        "FotoUrl" character varying(500) NOT NULL,
        "Orden" integer NOT NULL,
        "Activo" boolean NOT NULL,
        CONSTRAINT "PK_LocalesVendedor" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_LocalesVendedor_Vendedores_VendedorId" FOREIGN KEY ("VendedorId") REFERENCES "Vendedores" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    CREATE UNIQUE INDEX "IX_Vendedores_Slug" ON "Vendedores" ("Slug") WHERE "Slug" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    CREATE INDEX "IX_LocalesVendedor_VendedorId" ON "LocalesVendedor" ("VendedorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115031314_PerfilVendedor') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261115031314_PerfilVendedor', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115032039_PerfilDelVendedor') THEN
    ALTER TABLE "Vendedores" DROP COLUMN "HorarioEntrega";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115032039_PerfilDelVendedor') THEN
    ALTER TABLE "Vendedores" RENAME COLUMN "HorariosJson" TO "HorariosEntregaJson";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115032039_PerfilDelVendedor') THEN
    ALTER TABLE "LocalesVendedor" ADD "HorariosJson" text NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115032039_PerfilDelVendedor') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261115032039_PerfilDelVendedor', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123233914_OpcionesEntregaDesdePerfil') THEN
    ALTER TABLE "OpcionesEntrega" ADD "LocalId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123233914_OpcionesEntregaDesdePerfil') THEN
    ALTER TABLE "OpcionesEntrega" ADD "Orden" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123233914_OpcionesEntregaDesdePerfil') THEN
    CREATE INDEX "IX_OpcionesEntrega_LocalId" ON "OpcionesEntrega" ("LocalId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123233914_OpcionesEntregaDesdePerfil') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261123233914_OpcionesEntregaDesdePerfil', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124035222_ExistenciasOpcionales') THEN
    ALTER TABLE "Productos" ADD "Existencias" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124035222_ExistenciasOpcionales') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261124035222_ExistenciasOpcionales', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    ALTER TABLE "Productos" ADD "AtributosJson" text NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    ALTER TABLE "Productos" ADD "GrupoId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    ALTER TABLE "Productos" ADD "OrdenEnGrupo" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    CREATE TABLE "GruposProducto" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "VendedorId" uuid NOT NULL,
        "Nombre" character varying(150) NOT NULL,
        "Descripcion" character varying(2000) NOT NULL,
        "CreadoEn" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_GruposProducto" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_GruposProducto_Vendedores_VendedorId" FOREIGN KEY ("VendedorId") REFERENCES "Vendedores" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    CREATE INDEX "IX_Productos_GrupoId" ON "Productos" ("GrupoId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    CREATE INDEX "IX_GruposProducto_VendedorId" ON "GruposProducto" ("VendedorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    ALTER TABLE "Productos" ADD CONSTRAINT "FK_Productos_GruposProducto_GrupoId" FOREIGN KEY ("GrupoId") REFERENCES "GruposProducto" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124064038_GruposDeProducto') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261124064038_GruposDeProducto', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261125000549_GaleriaDeProducto') THEN
    ALTER TABLE "Productos" ADD "ImagenesJson" text NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261125000549_GaleriaDeProducto') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261125000549_GaleriaDeProducto', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261126231357_IndiceDeBusqueda') THEN
    ALTER TABLE "Productos" ADD "NombreBusqueda" character varying(600) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261126231357_IndiceDeBusqueda') THEN
    CREATE INDEX "IX_Productos_NombreBusqueda" ON "Productos" ("NombreBusqueda");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261126231357_IndiceDeBusqueda') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261126231357_IndiceDeBusqueda', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127012640_SinFondoProducto') THEN
    ALTER TABLE "Productos" ADD "SinFondo" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127012640_SinFondoProducto') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261127012640_SinFondoProducto', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127014758_ReferenciaPedido') THEN
    ALTER TABLE "Pedidos" ADD "Referencia" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127014758_ReferenciaPedido') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261127014758_ReferenciaPedido', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127050715_UbicacionPedido') THEN
    ALTER TABLE "Pedidos" ADD "Latitud" double precision;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127050715_UbicacionPedido') THEN
    ALTER TABLE "Pedidos" ADD "Longitud" double precision;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127050715_UbicacionPedido') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261127050715_UbicacionPedido', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127223416_EntregaEditadaPedido') THEN
    ALTER TABLE "Pedidos" ADD "EntregaEditada" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127223416_EntregaEditadaPedido') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261127223416_EntregaEditadaPedido', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127235641_CambiosEntregaCliente') THEN
    ALTER TABLE "Pedidos" ADD "CodigoConsulta" character varying(16);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127235641_CambiosEntregaCliente') THEN
    ALTER TABLE "Pedidos" ADD "ConsultaBloqueadaHasta" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127235641_CambiosEntregaCliente') THEN
    ALTER TABLE "Pedidos" ADD "IntentosConsulta" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127235641_CambiosEntregaCliente') THEN
    CREATE UNIQUE INDEX "IX_Pedidos_CodigoConsulta" ON "Pedidos" ("CodigoConsulta") WHERE "CodigoConsulta" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127235641_CambiosEntregaCliente') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261127235641_CambiosEntregaCliente', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128055833_RadioEntregaKm') THEN
    ALTER TABLE "Vendedores" ADD "RadioEntregaKm" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128055833_RadioEntregaKm') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261128055833_RadioEntregaKm', '9.0.1');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129024547_ClientesBloqueados') THEN
    CREATE TABLE "ClientesBloqueados" (
        "Id" uuid NOT NULL,
        "VendedorId" uuid NOT NULL,
        "Telefono" character varying(25) NOT NULL,
        "Motivo" character varying(300),
        "Nombre" character varying(100),
        "CreadoEn" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_ClientesBloqueados" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ClientesBloqueados_Vendedores_VendedorId" FOREIGN KEY ("VendedorId") REFERENCES "Vendedores" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129024547_ClientesBloqueados') THEN
    CREATE UNIQUE INDEX "IX_ClientesBloqueados_VendedorId_Telefono" ON "ClientesBloqueados" ("VendedorId", "Telefono");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129024547_ClientesBloqueados') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261129024547_ClientesBloqueados', '9.0.1');
    END IF;
END $EF$;
COMMIT;

