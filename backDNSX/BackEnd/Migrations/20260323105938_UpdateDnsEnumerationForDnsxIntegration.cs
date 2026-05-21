using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BackEnd.Migrations
{
    /// <inheritdoc />
    public partial class UpdateDnsEnumerationForDnsxIntegration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_dns_enumerations_Targets_id_target",
                table: "dns_enumerations");

            migrationBuilder.DropPrimaryKey(
                name: "pk_dns_enumerations",
                table: "dns_enumerations");

            migrationBuilder.DropIndex(
                name: "ix_dns_enumerations_domain",
                table: "dns_enumerations");

            migrationBuilder.DropIndex(
                name: "ix_dns_enumerations_id_target",
                table: "dns_enumerations");

            migrationBuilder.DropColumn(
                name: "domain",
                table: "dns_enumerations");

            migrationBuilder.DropColumn(
                name: "ttl",
                table: "dns_enumerations");

            migrationBuilder.RenameTable(
                name: "dns_enumerations",
                newName: "DnsEnumerations");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "DnsEnumerations",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "valor",
                table: "DnsEnumerations",
                newName: "TipoDns");

            migrationBuilder.RenameColumn(
                name: "tipo_registro",
                table: "DnsEnumerations",
                newName: "Ip");

            migrationBuilder.RenameColumn(
                name: "id_target",
                table: "DnsEnumerations",
                newName: "IdTargets");

            migrationBuilder.RenameColumn(
                name: "fecha_escaneo",
                table: "DnsEnumerations",
                newName: "FechaResolucion");

            migrationBuilder.AddColumn<string>(
                name: "ResultadoDnsx",
                table: "EscaneosPendientes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Dominio",
                table: "DnsEnumerations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EjecucionId",
                table: "DnsEnumerations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Exitoso",
                table: "DnsEnumerations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "IdEjecucion",
                table: "DnsEnumerations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "Mensaje",
                table: "DnsEnumerations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetId",
                table: "DnsEnumerations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_DnsEnumerations",
                table: "DnsEnumerations",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_DnsEnumerations_EjecucionId",
                table: "DnsEnumerations",
                column: "EjecucionId");

            migrationBuilder.CreateIndex(
                name: "IX_DnsEnumerations_TargetId",
                table: "DnsEnumerations",
                column: "TargetId");

            migrationBuilder.AddForeignKey(
                name: "FK_DnsEnumerations_Ejecuciones_EjecucionId",
                table: "DnsEnumerations",
                column: "EjecucionId",
                principalTable: "Ejecuciones",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_DnsEnumerations_Targets_TargetId",
                table: "DnsEnumerations",
                column: "TargetId",
                principalTable: "Targets",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DnsEnumerations_Ejecuciones_EjecucionId",
                table: "DnsEnumerations");

            migrationBuilder.DropForeignKey(
                name: "FK_DnsEnumerations_Targets_TargetId",
                table: "DnsEnumerations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DnsEnumerations",
                table: "DnsEnumerations");

            migrationBuilder.DropIndex(
                name: "IX_DnsEnumerations_EjecucionId",
                table: "DnsEnumerations");

            migrationBuilder.DropIndex(
                name: "IX_DnsEnumerations_TargetId",
                table: "DnsEnumerations");

            migrationBuilder.DropColumn(
                name: "ResultadoDnsx",
                table: "EscaneosPendientes");

            migrationBuilder.DropColumn(
                name: "Dominio",
                table: "DnsEnumerations");

            migrationBuilder.DropColumn(
                name: "EjecucionId",
                table: "DnsEnumerations");

            migrationBuilder.DropColumn(
                name: "Exitoso",
                table: "DnsEnumerations");

            migrationBuilder.DropColumn(
                name: "IdEjecucion",
                table: "DnsEnumerations");

            migrationBuilder.DropColumn(
                name: "Mensaje",
                table: "DnsEnumerations");

            migrationBuilder.DropColumn(
                name: "TargetId",
                table: "DnsEnumerations");

            migrationBuilder.RenameTable(
                name: "DnsEnumerations",
                newName: "dns_enumerations");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "dns_enumerations",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "TipoDns",
                table: "dns_enumerations",
                newName: "valor");

            migrationBuilder.RenameColumn(
                name: "Ip",
                table: "dns_enumerations",
                newName: "tipo_registro");

            migrationBuilder.RenameColumn(
                name: "IdTargets",
                table: "dns_enumerations",
                newName: "id_target");

            migrationBuilder.RenameColumn(
                name: "FechaResolucion",
                table: "dns_enumerations",
                newName: "fecha_escaneo");

            migrationBuilder.AddColumn<string>(
                name: "domain",
                table: "dns_enumerations",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ttl",
                table: "dns_enumerations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "pk_dns_enumerations",
                table: "dns_enumerations",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_dns_enumerations_domain",
                table: "dns_enumerations",
                column: "domain");

            migrationBuilder.CreateIndex(
                name: "ix_dns_enumerations_id_target",
                table: "dns_enumerations",
                column: "id_target");

            migrationBuilder.AddForeignKey(
                name: "FK_dns_enumerations_Targets_id_target",
                table: "dns_enumerations",
                column: "id_target",
                principalTable: "Targets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
