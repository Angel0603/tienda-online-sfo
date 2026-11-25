using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class PerfilDelVendedor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HorarioEntrega",
                table: "Vendedores");

            migrationBuilder.RenameColumn(
                name: "HorariosJson",
                table: "Vendedores",
                newName: "HorariosEntregaJson");

            migrationBuilder.AddColumn<string>(
                name: "HorariosJson",
                table: "LocalesVendedor",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HorariosJson",
                table: "LocalesVendedor");

            migrationBuilder.RenameColumn(
                name: "HorariosEntregaJson",
                table: "Vendedores",
                newName: "HorariosJson");

            migrationBuilder.AddColumn<string>(
                name: "HorarioEntrega",
                table: "Vendedores",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }
    }
}
