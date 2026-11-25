using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class GruposDeProducto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AtributosJson",
                table: "Productos",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "GrupoId",
                table: "Productos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrdenEnGrupo",
                table: "Productos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "GruposProducto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    VendedorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GruposProducto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GruposProducto_Vendedores_VendedorId",
                        column: x => x.VendedorId,
                        principalTable: "Vendedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Productos_GrupoId",
                table: "Productos",
                column: "GrupoId");

            migrationBuilder.CreateIndex(
                name: "IX_GruposProducto_VendedorId",
                table: "GruposProducto",
                column: "VendedorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Productos_GruposProducto_GrupoId",
                table: "Productos",
                column: "GrupoId",
                principalTable: "GruposProducto",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Productos_GruposProducto_GrupoId",
                table: "Productos");

            migrationBuilder.DropTable(
                name: "GruposProducto");

            migrationBuilder.DropIndex(
                name: "IX_Productos_GrupoId",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "AtributosJson",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "GrupoId",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "OrdenEnGrupo",
                table: "Productos");
        }
    }
}
