using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IpMonitor.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class ParametriPerRete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "conservazione_giorni",
                table: "networks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "finestra_metriche_giorni",
                table: "networks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "intervallo_minuti",
                table: "networks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "parallelismo",
                table: "networks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "server_dns",
                table: "networks",
                type: "TEXT",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tentativi",
                table: "networks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "timeout_ms",
                table: "networks",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "conservazione_giorni",
                table: "networks");

            migrationBuilder.DropColumn(
                name: "finestra_metriche_giorni",
                table: "networks");

            migrationBuilder.DropColumn(
                name: "intervallo_minuti",
                table: "networks");

            migrationBuilder.DropColumn(
                name: "parallelismo",
                table: "networks");

            migrationBuilder.DropColumn(
                name: "server_dns",
                table: "networks");

            migrationBuilder.DropColumn(
                name: "tentativi",
                table: "networks");

            migrationBuilder.DropColumn(
                name: "timeout_ms",
                table: "networks");
        }
    }
}
