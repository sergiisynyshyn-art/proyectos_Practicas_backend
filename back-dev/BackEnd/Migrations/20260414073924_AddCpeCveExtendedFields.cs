using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BackEnd.Migrations
{
    /// <inheritdoc />
    public partial class AddCpeCveExtendedFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'Usuarios') THEN
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""StripeCustomerId"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""StripeSubscriptionId"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionCurrentPeriodEndUtc"" timestamp with time zone;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionPlanCode"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionPriceId"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionStatus"" text;
        CREATE INDEX IF NOT EXISTS ""IX_Usuarios_StripeCustomerId"" ON ""Usuarios"" (""StripeCustomerId"");
        CREATE INDEX IF NOT EXISTS ""IX_Usuarios_StripeSubscriptionId"" ON ""Usuarios"" (""StripeSubscriptionId"");
        CREATE INDEX IF NOT EXISTS ""IX_Usuarios_SubscriptionPlanCode"" ON ""Usuarios"" (""SubscriptionPlanCode"");
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'TargetUsuarios') THEN
        ALTER TABLE ""TargetUsuarios"" ADD COLUMN IF NOT EXISTS ""IdUsuarioTargetPermitido"" uuid;
        CREATE INDEX IF NOT EXISTS ""IX_TargetUsuarios_IdUsuarioTargetPermitido"" ON ""TargetUsuarios"" (""IdUsuarioTargetPermitido"");
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'CVEs') THEN
        ALTER TABLE ""CVEs"" ADD COLUMN IF NOT EXISTS ""CvssVector"" text;
        ALTER TABLE ""CVEs"" ADD COLUMN IF NOT EXISTS ""Cwes"" text NOT NULL DEFAULT '[]';
        ALTER TABLE ""CVEs"" ADD COLUMN IF NOT EXISTS ""FechaModificacion"" timestamp with time zone NOT NULL DEFAULT NOW();
        ALTER TABLE ""CVEs"" ADD COLUMN IF NOT EXISTS ""Referencias"" text NOT NULL DEFAULT '[]';
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CVEs_Codigo"" ON ""CVEs"" (""Codigo"");
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'CPEs') THEN
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""Edition"" text NOT NULL DEFAULT '*';
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""Language"" text NOT NULL DEFAULT '*';
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""Other"" text NOT NULL DEFAULT '*';
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""Parte"" text NOT NULL DEFAULT 'a';
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""SwEdition"" text NOT NULL DEFAULT '*';
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""TargetHw"" text NOT NULL DEFAULT '*';
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""TargetSw"" text NOT NULL DEFAULT '*';
        ALTER TABLE ""CPEs"" ADD COLUMN IF NOT EXISTS ""Update"" text NOT NULL DEFAULT '*';
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CPEs_UrlCpe"" ON ""CPEs"" (""UrlCpe"");
    END IF;
END $$;
");

            migrationBuilder.Sql(@"
CREATE TABLE IF NOT EXISTS ""UsuarioTargetPermitidos"" (
    ""Id"" uuid NOT NULL,
    ""IdUsuario"" uuid NOT NULL,
    ""Clave"" text NOT NULL,
    ""Host"" text NOT NULL,
    ""Ip"" text NOT NULL,
    ""Discovery"" boolean NOT NULL,
    ""NormalizedKey"" text NOT NULL,
    ""FechaCreacion"" timestamp with time zone NOT NULL,
    CONSTRAINT ""PK_UsuarioTargetPermitidos"" PRIMARY KEY (""Id""),
    CONSTRAINT ""FK_UsuarioTargetPermitidos_Usuarios_IdUsuario"" FOREIGN KEY (""IdUsuario"") REFERENCES ""Usuarios"" (""Id"") ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS ""IX_UsuarioTargetPermitidos_IdUsuario_NormalizedKey""
ON ""UsuarioTargetPermitidos"" (""IdUsuario"", ""NormalizedKey"");
");

            migrationBuilder.Sql(@"
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'TargetUsuarios')
       AND EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'UsuarioTargetPermitidos') THEN
        IF NOT EXISTS (
            SELECT 1 FROM pg_constraint
            WHERE conname = 'FK_TargetUsuarios_UsuarioTargetPermitidos_IdUsuarioTargetPermitido'
        ) THEN
            ALTER TABLE ""TargetUsuarios""
                ADD CONSTRAINT ""FK_TargetUsuarios_UsuarioTargetPermitidos_IdUsuarioTargetPermitido""
                FOREIGN KEY (""IdUsuarioTargetPermitido"") REFERENCES ""UsuarioTargetPermitidos"" (""Id"") ON DELETE SET NULL;
        END IF;
    END IF;
END $$;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TargetUsuarios_UsuarioTargetPermitidos_IdUsuarioTargetPermi~",
                table: "TargetUsuarios");

            migrationBuilder.DropTable(
                name: "UsuarioTargetPermitidos");

            migrationBuilder.DropIndex(
                name: "IX_TargetUsuarios_IdUsuarioTargetPermitido",
                table: "TargetUsuarios");

            migrationBuilder.DropIndex(
                name: "IX_CVEs_Codigo",
                table: "CVEs");

            migrationBuilder.DropIndex(
                name: "IX_CPEs_UrlCpe",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "StripeCustomerId",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "StripeSubscriptionId",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "SubscriptionCurrentPeriodEndUtc",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "SubscriptionPlanCode",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "SubscriptionPriceId",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "SubscriptionStatus",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "IdUsuarioTargetPermitido",
                table: "TargetUsuarios");

            migrationBuilder.DropColumn(
                name: "CvssVector",
                table: "CVEs");

            migrationBuilder.DropColumn(
                name: "Cwes",
                table: "CVEs");

            migrationBuilder.DropColumn(
                name: "FechaModificacion",
                table: "CVEs");

            migrationBuilder.DropColumn(
                name: "Referencias",
                table: "CVEs");

            migrationBuilder.DropColumn(
                name: "Edition",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "Other",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "Parte",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "SwEdition",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "TargetHw",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "TargetSw",
                table: "CPEs");

            migrationBuilder.DropColumn(
                name: "Update",
                table: "CPEs");
        }
    }
}
