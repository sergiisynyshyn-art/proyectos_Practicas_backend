using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BackEnd.Migrations
{
    /// <inheritdoc />
    public partial class AddEscaneoPendiente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EscaneosPendientes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IdScan = table.Column<Guid>(type: "uuid", nullable: false),
                    Estado = table.Column<string>(type: "text", nullable: false),
                    FaseActual = table.Column<string>(type: "text", nullable: true),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaInicio = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FechaFin = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MensajeError = table.Column<string>(type: "text", nullable: true),
                    ResultadoSubfinder = table.Column<string>(type: "text", nullable: true),
                    ResultadoNmap = table.Column<string>(type: "text", nullable: true),
                    ResultadoHttpx = table.Column<string>(type: "text", nullable: true),
                    ResultadoOpenvas = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EscaneosPendientes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EscaneosPendientes_Scans_IdScan",
                        column: x => x.IdScan,
                        principalTable: "Scans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EscaneosPendientes_Estado",
                table: "EscaneosPendientes",
                column: "Estado");

            migrationBuilder.CreateIndex(
                name: "IX_EscaneosPendientes_IdScan",
                table: "EscaneosPendientes",
                column: "IdScan");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EscaneosPendientes");
        }
    }
}
