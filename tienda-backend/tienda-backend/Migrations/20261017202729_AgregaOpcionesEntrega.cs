using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class AgregaOpcionesEntrega : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FechaRecogida",
                table: "Pedidos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OpcionEntregaId",
                table: "Pedidos",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OpcionesEntrega",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    VendedorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Descripcion = table.Column<string>(type: "text", nullable: false),
                    Tipo = table.Column<string>(type: "text", nullable: false),
                    Activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpcionesEntrega", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpcionesEntrega_Vendedores_VendedorId",
                        column: x => x.VendedorId,
                        principalTable: "Vendedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Pedidos_OpcionEntregaId",
                table: "Pedidos",
                column: "OpcionEntregaId");

            migrationBuilder.CreateIndex(
                name: "IX_OpcionesEntrega_VendedorId",
                table: "OpcionesEntrega",
                column: "VendedorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Pedidos_OpcionesEntrega_OpcionEntregaId",
                table: "Pedidos",
                column: "OpcionEntregaId",
                principalTable: "OpcionesEntrega",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Pedidos_OpcionesEntrega_OpcionEntregaId",
                table: "Pedidos");

            migrationBuilder.DropTable(
                name: "OpcionesEntrega");

            migrationBuilder.DropIndex(
                name: "IX_Pedidos_OpcionEntregaId",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "FechaRecogida",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "OpcionEntregaId",
                table: "Pedidos");
        }
    }
}
