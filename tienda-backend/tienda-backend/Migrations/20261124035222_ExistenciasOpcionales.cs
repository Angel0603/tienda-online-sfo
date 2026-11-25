using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace tienda_backend.Migrations
{
    /// <inheritdoc />
    public partial class ExistenciasOpcionales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Existencias",
                table: "Productos",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Existencias",
                table: "Productos");
        }
    }
}
