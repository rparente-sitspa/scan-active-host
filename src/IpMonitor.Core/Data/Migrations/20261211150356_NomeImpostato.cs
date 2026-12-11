using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IpMonitor.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class NomeImpostato : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "nome",
                table: "ip_status",
                type: "TEXT",
                maxLength: 255,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "nome",
                table: "ip_status");
        }
    }
}
