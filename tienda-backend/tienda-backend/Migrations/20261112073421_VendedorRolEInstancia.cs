using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class VendedorRolEInstancia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EvolutionInstance",
                table: "Vendedores",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rol",
                table: "Vendedores",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Vendedor");

            migrationBuilder.AlterColumn<Guid>(
                name: "VendedorId",
                table: "CarritosTemporales",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "VendedoresUsadosJson",
                table: "CarritosTemporales",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateIndex(
                name: "IX_Vendedores_EvolutionInstance",
                table: "Vendedores",
                column: "EvolutionInstance",
                unique: true,
                filter: "\"EvolutionInstance\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vendedores_EvolutionInstance",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "EvolutionInstance",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "Rol",
                table: "Vendedores");

            migrationBuilder.DropColumn(
                name: "VendedoresUsadosJson",
                table: "CarritosTemporales");

            migrationBuilder.AlterColumn<Guid>(
                name: "VendedorId",
                table: "CarritosTemporales",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
