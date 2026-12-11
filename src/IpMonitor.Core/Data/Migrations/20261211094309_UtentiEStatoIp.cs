using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IpMonitor.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class UtentiEStatoIp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ip_status",
                columns: table => new
                {
                    ip_id = table.Column<int>(type: "INTEGER", nullable: false),
                    stato = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    nota = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    modificato_da = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    modificato_il = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ip_status", x => x.ip_id);
                    table.ForeignKey(
                        name: "FK_ip_status_ip_addresses_ip_id",
                        column: x => x.ip_id,
                        principalTable: "ip_addresses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    utente = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    utente_normalizzato = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    hash_password = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ruolo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    attivo = table.Column<bool>(type: "INTEGER", nullable: false),
                    deve_cambiare_password = table.Column<bool>(type: "INTEGER", nullable: false),
                    tentativi_falliti = table.Column<int>(type: "INTEGER", nullable: false),
                    bloccato_fino_al = table.Column<DateTime>(type: "TEXT", nullable: true),
                    security_stamp = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    creato_il = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_users_utente_normalizzato",
                table: "users",
                column: "utente_normalizzato",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ip_status");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
