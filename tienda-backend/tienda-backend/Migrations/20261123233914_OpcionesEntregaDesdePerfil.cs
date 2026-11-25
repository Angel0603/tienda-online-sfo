using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class OpcionesEntregaDesdePerfil : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LocalId",
                table: "OpcionesEntrega",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Orden",
                table: "OpcionesEntrega",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_OpcionesEntrega_LocalId",
                table: "OpcionesEntrega",
                column: "LocalId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OpcionesEntrega_LocalId",
                table: "OpcionesEntrega");

            migrationBuilder.DropColumn(
                name: "LocalId",
                table: "OpcionesEntrega");

            migrationBuilder.DropColumn(
                name: "Orden",
                table: "OpcionesEntrega");
        }
    }
}
