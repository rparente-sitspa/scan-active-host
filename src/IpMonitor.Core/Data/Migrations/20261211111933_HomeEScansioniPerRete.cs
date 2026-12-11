using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IpMonitor.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class HomeEScansioniPerRete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "scan_run_networks",
                columns: table => new
                {
                    scan_run_id = table.Column<int>(type: "INTEGER", nullable: false),
                    network_id = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scan_run_networks", x => new { x.scan_run_id, x.network_id });
                    table.ForeignKey(
                        name: "FK_scan_run_networks_networks_network_id",
                        column: x => x.network_id,
                        principalTable: "networks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_scan_run_networks_scan_runs_scan_run_id",
                        column: x => x.scan_run_id,
                        principalTable: "scan_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_home_networks",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "INTEGER", nullable: false),
                    network_id = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_home_networks", x => new { x.user_id, x.network_id });
                    table.ForeignKey(
                        name: "FK_user_home_networks_networks_network_id",
                        column: x => x.network_id,
                        principalTable: "networks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_user_home_networks_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_scan_run_networks_network_id",
                table: "scan_run_networks",
                column: "network_id");

            migrationBuilder.CreateIndex(
                name: "IX_user_home_networks_network_id",
                table: "user_home_networks",
                column: "network_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "scan_run_networks");

            migrationBuilder.DropTable(
                name: "user_home_networks");
        }
    }
}
