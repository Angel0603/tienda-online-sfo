using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class PerfilVendedor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AceptaEfectivo",
                table: "Vendedores",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AceptaTarjeta",
                table: "Vendedores",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AceptaTransferencia",
                table: "Vendedores",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AnioInicio",
                table: "Vendedores",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CostoEntrega",
                table: "Vendedores",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Descripcion",
                table: "Vendedores",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "HaceEntregas",
                table: "Vendedores",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "HorarioEntrega",
                table: "Vendedores",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "HorariosJson",
                table: "Vendedores",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LogoUrl",
                table: "Vendedores",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "PedidoMinimo",
                table: "Vendedores",
                type: "numeric(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Vendedores",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ZonaEntrega",
                table: "Vendedores",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "LocalesVendedor",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    VendedorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Direccion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Referencia = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Latitud = table.Column<double>(type: "double precision", nullable: true),
                    Longitud = table.Column<double>(type: "double precision", nullable: true),
                    Encargado = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FotoUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalesVendedor", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LocalesVendedor_Vendedores_VendedorId",
                        column: x => x.VendedorId,
                        principalTable: "Vendedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vendedores_Slug",
                table: "Vendedores",
                column: "Slug",
                unique: true,
                filter: "\"Slug\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LocalesVendedor_VendedorId",
                table: "LocalesVendedor",
                column: "VendedorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LocalesVendedor");

            migrationBuilder.DropIndex(
                name: "IX_Vendedores_Slug",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "AceptaEfectivo",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "AceptaTarjeta",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "AceptaTransferencia",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "AnioInicio",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "CostoEntrega",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "Descripcion",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "HaceEntregas",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "HorarioEntrega",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "HorariosJson",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "LogoUrl",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "PedidoMinimo",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "ZonaEntrega",
                table: "Vendedores");
        }
    }
}
