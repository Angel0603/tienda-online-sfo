using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class CambiosEntregaCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CodigoConsulta",
                table: "Pedidos",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConsultaBloqueadaHasta",
                table: "Pedidos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IntentosConsulta",
                table: "Pedidos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Pedidos_CodigoConsulta",
                table: "Pedidos",
                column: "CodigoConsulta",
                unique: true,
                filter: "\"CodigoConsulta\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Pedidos_CodigoConsulta",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "CodigoConsulta",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "ConsultaBloqueadaHasta",
                table: "Pedidos");

            migrationBuilder.DropColumn(
                name: "IntentosConsulta",
                table: "Pedidos");
        }
    }
}
