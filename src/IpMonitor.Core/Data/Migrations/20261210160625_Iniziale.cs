using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IpMonitor.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Iniziale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "networks",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    nome = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    cidr = table.Column<string>(type: "TEXT", maxLength: 18, nullable: false),
                    descrizione = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    attiva = table.Column<bool>(type: "INTEGER", nullable: false),
                    collegata_al_server = table.Column<bool>(type: "INTEGER", nullable: false),
                    creata_il = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_networks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "scan_runs",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    inizio = table.Column<DateTime>(type: "TEXT", nullable: false),
                    fine = table.Column<DateTime>(type: "TEXT", nullable: true),
                    esito = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    ip_controllati = table.Column<int>(type: "INTEGER", nullable: false),
                    ip_attivi = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scan_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    chiave = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    valore = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settings", x => x.chiave);
                });

            migrationBuilder.CreateTable(
                name: "ip_addresses",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    network_id = table.Column<int>(type: "INTEGER", nullable: false),
                    indirizzo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    indirizzo_num = table.Column<long>(type: "INTEGER", nullable: false),
                    primo_visto = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ultimo_visto = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ultimo_rtt_ms = table.Column<double>(type: "REAL", nullable: true),
                    hostname_corrente = table.Column<string>(type: "TEXT", nullable: true),
                    mac = table.Column<string>(type: "TEXT", nullable: true),
                    mac_visto_il = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ip_addresses", x => x.id);
                    table.ForeignKey(
                        name: "FK_ip_addresses_networks_network_id",
                        column: x => x.network_id,
                        principalTable: "networks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_presence",
                columns: table => new
                {
                    ip_id = table.Column<int>(type: "INTEGER", nullable: false),
                    data = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    scansioni = table.Column<int>(type: "INTEGER", nullable: false),
                    risposte = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_presence", x => new { x.ip_id, x.data });
                    table.ForeignKey(
                        name: "FK_daily_presence_ip_addresses_ip_id",
                        column: x => x.ip_id,
                        principalTable: "ip_addresses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "hostname_history",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ip_id = table.Column<int>(type: "INTEGER", nullable: false),
                    hostname = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    visto_dal = table.Column<DateTime>(type: "TEXT", nullable: false),
                    visto_fino_al = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hostname_history", x => x.id);
                    table.ForeignKey(
                        name: "FK_hostname_history_ip_addresses_ip_id",
                        column: x => x.ip_id,
                        principalTable: "ip_addresses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ping_samples",
                columns: table => new
                {
                    scan_run_id = table.Column<int>(type: "INTEGER", nullable: false),
                    ip_id = table.Column<int>(type: "INTEGER", nullable: false),
                    riuscito = table.Column<bool>(type: "INTEGER", nullable: false),
                    rtt_ms = table.Column<double>(type: "REAL", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ping_samples", x => new { x.scan_run_id, x.ip_id });
                    table.ForeignKey(
                        name: "FK_ping_samples_ip_addresses_ip_id",
                        column: x => x.ip_id,
                        principalTable: "ip_addresses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ping_samples_scan_runs_scan_run_id",
                        column: x => x.scan_run_id,
                        principalTable: "scan_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_hostname_history_ip_id_visto_fino_al",
                table: "hostname_history",
                columns: new[] { "ip_id", "visto_fino_al" });

            migrationBuilder.CreateIndex(
                name: "IX_ip_addresses_indirizzo",
                table: "ip_addresses",
                column: "indirizzo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ip_addresses_network_id",
                table: "ip_addresses",
                column: "network_id");

            migrationBuilder.CreateIndex(
                name: "IX_ping_samples_ip_id_scan_run_id",
                table: "ping_samples",
                columns: new[] { "ip_id", "scan_run_id" });

            migrationBuilder.CreateIndex(
                name: "IX_scan_runs_inizio",
                table: "scan_runs",
                column: "inizio");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_presence");

            migrationBuilder.DropTable(
                name: "hostname_history");

            migrationBuilder.DropTable(
                name: "ping_samples");

            migrationBuilder.DropTable(
                name: "settings");

            migrationBuilder.DropTable(
                name: "ip_addresses");

            migrationBuilder.DropTable(
                name: "scan_runs");

            migrationBuilder.DropTable(
                name: "networks");
        }
    }
}
