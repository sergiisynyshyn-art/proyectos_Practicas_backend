using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BackEnd.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CPEs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Vendor = table.Column<string>(type: "text", nullable: false),
                    NombreProducto = table.Column<string>(type: "text", nullable: false),
                    Version = table.Column<string>(type: "text", nullable: false),
                    UrlCpe = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CPEs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CVEs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Codigo = table.Column<string>(type: "text", nullable: false),
                    ScoreCvss = table.Column<decimal>(type: "numeric", nullable: false),
                    Severidad = table.Column<string>(type: "text", nullable: false),
                    FechaPublicacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CVEs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Email = table.Column<string>(type: "text", nullable: false),
                    Password = table.Column<string>(type: "text", nullable: false),
                    Token = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CVE_CPEs",
                columns: table => new
                {
                    IdCve = table.Column<Guid>(type: "uuid", nullable: false),
                    IdCpe = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CVE_CPEs", x => new { x.IdCve, x.IdCpe });
                    table.ForeignKey(
                        name: "FK_CVE_CPEs_CPEs_IdCpe",
                        column: x => x.IdCpe,
                        principalTable: "CPEs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CVE_CPEs_CVEs_IdCve",
                        column: x => x.IdCve,
                        principalTable: "CVEs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Scans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IdUsuario = table.Column<Guid>(type: "uuid", nullable: false),
                    Periodo = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "text", nullable: true),
                    Estado = table.Column<string>(type: "text", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Scans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Scans_Usuarios_IdUsuario",
                        column: x => x.IdUsuario,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Ejecuciones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IdScan = table.Column<Guid>(type: "uuid", nullable: false),
                    FechaScan = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ejecuciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Ejecuciones_Scans_IdScan",
                        column: x => x.IdScan,
                        principalTable: "Scans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TargetUsuarios",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IdScan = table.Column<Guid>(type: "uuid", nullable: false),
                    Clave = table.Column<string>(type: "text", nullable: false),
                    Host = table.Column<string>(type: "text", nullable: false),
                    Ip = table.Column<string>(type: "text", nullable: false),
                    Discovery = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TargetUsuarios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TargetUsuarios_Scans_IdScan",
                        column: x => x.IdScan,
                        principalTable: "Scans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Targets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IdEjecucion = table.Column<Guid>(type: "uuid", nullable: false),
                    IdPadre = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscoveryTargetsDomains = table.Column<string>(type: "text", nullable: true),
                    DiscoveryTargetsIp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Targets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Targets_Ejecuciones_IdEjecucion",
                        column: x => x.IdEjecucion,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Targets_Targets_IdPadre",
                        column: x => x.IdPadre,
                        principalTable: "Targets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Hallazgos",
                columns: table => new
                {
                    IdTargets = table.Column<Guid>(type: "uuid", nullable: false),
                    IdCpe = table.Column<Guid>(type: "uuid", nullable: false),
                    Herramientas = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hallazgos", x => new { x.IdTargets, x.IdCpe });
                    table.ForeignKey(
                        name: "FK_Hallazgos_CPEs_IdCpe",
                        column: x => x.IdCpe,
                        principalTable: "CPEs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Hallazgos_Targets_IdTargets",
                        column: x => x.IdTargets,
                        principalTable: "Targets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpenPorts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IdTargets = table.Column<Guid>(type: "uuid", nullable: false),
                    IpPorts = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenPorts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenPorts_Targets_IdTargets",
                        column: x => x.IdTargets,
                        principalTable: "Targets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CVE_CPEs_IdCpe",
                table: "CVE_CPEs",
                column: "IdCpe");

            migrationBuilder.CreateIndex(
                name: "IX_Ejecuciones_IdScan",
                table: "Ejecuciones",
                column: "IdScan");

            migrationBuilder.CreateIndex(
                name: "IX_Hallazgos_IdCpe",
                table: "Hallazgos",
                column: "IdCpe");

            migrationBuilder.CreateIndex(
                name: "IX_OpenPorts_IdTargets",
                table: "OpenPorts",
                column: "IdTargets");

            migrationBuilder.CreateIndex(
                name: "IX_Scans_IdUsuario",
                table: "Scans",
                column: "IdUsuario");

            migrationBuilder.CreateIndex(
                name: "IX_Targets_IdEjecucion",
                table: "Targets",
                column: "IdEjecucion");

            migrationBuilder.CreateIndex(
                name: "IX_Targets_IdPadre",
                table: "Targets",
                column: "IdPadre");

            migrationBuilder.CreateIndex(
                name: "IX_TargetUsuarios_IdScan",
                table: "TargetUsuarios",
                column: "IdScan");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_Email",
                table: "Usuarios",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CVE_CPEs");

            migrationBuilder.DropTable(
                name: "Hallazgos");

            migrationBuilder.DropTable(
                name: "OpenPorts");

            migrationBuilder.DropTable(
                name: "TargetUsuarios");

            migrationBuilder.DropTable(
                name: "CVEs");

            migrationBuilder.DropTable(
                name: "CPEs");

            migrationBuilder.DropTable(
                name: "Targets");

            migrationBuilder.DropTable(
                name: "Ejecuciones");

            migrationBuilder.DropTable(
                name: "Scans");

            migrationBuilder.DropTable(
                name: "Usuarios");
        }
    }
}
