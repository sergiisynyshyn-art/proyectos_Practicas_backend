namespace BackEnd.Data;

using Microsoft.EntityFrameworkCore;

public static class DatabaseBootstrapper
{
    public static async Task EnsureStripeBillingSchemaAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        try
        {
            await dbContext.Database.ExecuteSqlRawAsync(@"
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'Usuarios') THEN
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""StripeCustomerId"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""StripeSubscriptionId"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionStatus"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionCurrentPeriodEndUtc"" timestamp with time zone;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionPriceId"" text;
        ALTER TABLE ""Usuarios"" ADD COLUMN IF NOT EXISTS ""SubscriptionPlanCode"" text;
        CREATE INDEX IF NOT EXISTS ""IX_Usuarios_StripeCustomerId"" ON ""Usuarios"" (""StripeCustomerId"");
        CREATE INDEX IF NOT EXISTS ""IX_Usuarios_StripeSubscriptionId"" ON ""Usuarios"" (""StripeSubscriptionId"");
        CREATE INDEX IF NOT EXISTS ""IX_Usuarios_SubscriptionPlanCode"" ON ""Usuarios"" (""SubscriptionPlanCode"");
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'TargetUsuarios') THEN
        ALTER TABLE ""TargetUsuarios"" ADD COLUMN IF NOT EXISTS ""IdUsuarioTargetPermitido"" uuid;
        CREATE INDEX IF NOT EXISTS ""IX_TargetUsuarios_IdUsuarioTargetPermitido"" ON ""TargetUsuarios"" (""IdUsuarioTargetPermitido"");
    END IF;
END $$;
");

            await dbContext.Database.ExecuteSqlRawAsync(@"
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

            await dbContext.Database.ExecuteSqlRawAsync(@"
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'TargetUsuarios')
       AND EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'UsuarioTargetPermitidos') THEN
        IF NOT EXISTS (
            SELECT 1
            FROM pg_constraint
            WHERE conname = 'FK_TargetUsuarios_UsuarioTargetPermitidos_IdUsuarioTargetPermitido'
        ) THEN
            ALTER TABLE ""TargetUsuarios""
                ADD CONSTRAINT ""FK_TargetUsuarios_UsuarioTargetPermitidos_IdUsuarioTargetPermitido""
                FOREIGN KEY (""IdUsuarioTargetPermitido"") REFERENCES ""UsuarioTargetPermitidos"" (""Id"") ON DELETE SET NULL;
        END IF;
    END IF;
END $$;
");

            await dbContext.Database.ExecuteSqlRawAsync(@"
INSERT INTO ""UsuarioTargetPermitidos"" (""Id"", ""IdUsuario"", ""Clave"", ""Host"", ""Ip"", ""Discovery"", ""NormalizedKey"", ""FechaCreacion"")
SELECT
    (
        substr(md5(random()::text || clock_timestamp()::text), 1, 8) || '-' ||
        substr(md5(random()::text || clock_timestamp()::text), 1, 4) || '-' ||
        substr(md5(random()::text || clock_timestamp()::text), 1, 4) || '-' ||
        substr(md5(random()::text || clock_timestamp()::text), 1, 4) || '-' ||
        substr(md5(random()::text || clock_timestamp()::text), 1, 12)
    )::uuid AS ""Id"",
    s.""IdUsuario"" AS ""IdUsuario"",
    COALESCE(NULLIF(trim(tu.""Clave""), ''),
        CASE
            WHEN NULLIF(lower(trim(tu.""Host"")), '') IS NOT NULL THEN 'host:' || lower(trim(tu.""Host""))
            ELSE 'ip:' || lower(trim(tu.""Ip""))
        END
    ) AS ""Clave"",
    COALESCE(lower(trim(tu.""Host"")), '') AS ""Host"",
    COALESCE(lower(trim(tu.""Ip"")), '') AS ""Ip"",
    tu.""Discovery"" AS ""Discovery"",
    CASE
        WHEN NULLIF(lower(trim(tu.""Host"")), '') IS NOT NULL THEN 'host:' || lower(trim(tu.""Host""))
        WHEN NULLIF(lower(trim(tu.""Ip"")), '') IS NOT NULL THEN 'ip:' || lower(trim(tu.""Ip""))
        ELSE ''
    END AS ""NormalizedKey"",
    NOW() AS ""FechaCreacion""
FROM ""TargetUsuarios"" tu
INNER JOIN ""Scans"" s ON s.""Id"" = tu.""IdScan""
WHERE (NULLIF(lower(trim(tu.""Host"")), '') IS NOT NULL OR NULLIF(lower(trim(tu.""Ip"")), '') IS NOT NULL)
ON CONFLICT (""IdUsuario"", ""NormalizedKey"") DO NOTHING;
");

            await dbContext.Database.ExecuteSqlRawAsync(@"
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'CPEs') THEN
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CPEs_UrlCpe"" ON ""CPEs"" (""UrlCpe"");
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'CVEs') THEN
        CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CVEs_Codigo"" ON ""CVEs"" (""Codigo"");
    END IF;
END $$;
");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not ensure Stripe billing columns on Usuarios table.");
        }
    }
}
