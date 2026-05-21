# QUICK REFERENCE: Post-Audit Verification Commands

**Documento Rápido para Verificación y Testing**

---

## 🔧 BUILD & COMPILATION

### Build Local
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX
dotnet build
# Esperado: SUCCESS (0 errors, 8 warnings OpenVAS non-critical)
```

### Build Release
```powershell
dotnet build -c Release
# Para deployment a producción
```

### Check Errors Only
```powershell
dotnet build 2>&1 | grep -i "error"
# Si no hay output: 0 errores ✅
```

---

## 📊 DATABASE VERIFICATION

### Connect to PostgreSQL
```powershell
# Windows PowerShell - si tienes psql instalado
psql -U <user> -d <database> -h <host>

# O desde WSL
wsl psql -U <user> -d <database> -h <host>
```

### Check DnsEnumerations Table
```sql
-- Verificar tabla existe
\dt "DnsEnumerations"

-- Listar campos
\d "DnsEnumerations"

-- Debería mostrar:
-- Column        |           Type            | Collation | Nullable | Default
-- ─────────────────────────────────────────────────────────────────────────
-- Id            | uuid                      |           | not null |
-- IdEjecucion   | uuid                      |           | not null |
-- IdTargets     | uuid                      |           | not null |
-- Ip            | text                      |           |          |
-- Dominio       | text                      |           |          |
-- TipoDns       | text                      |           |          |
-- FechaResolucion | timestamp with time zone |           |          |
-- Exitoso       | boolean                   |           | not null | false
-- Mensaje       | text                      |           |          |
```

### Migration Status
```powershell
dotnet ef migrations list
# Debería incluir:
# 20260306090259_InitialCreate
# 20260310083740_AddEscaneoPendiente
# 20260323000000_AddDnsEnumerations
# 20260323105938_UpdateDnsEnumerationForDnsxIntegration (✅ ÚLTIMA)
```

### Apply Pending Migrations
```powershell
dotnet ef database update
```

---

## 🧪 END-TO-END TESTING

### 1. Create Scan
```powershell
$token = "YOUR_JWT_TOKEN"
$body = @{
    scanName = "TestDnsxFix"
    domains = @("example.com", "google.com")
} | ConvertTo-Json

Invoke-RestMethod -Uri "http://localhost:5000/api/scans" `
                  -Method POST `
                  -Headers @{"Authorization" = "Bearer $token"} `
                  -ContentType "application/json" `
                  -Body $body

# Guardar el scanId retornado
```

### 2. Check Scan Status
```powershell
$scanId = "YOUR_SCAN_ID_FROM_STEP_1"

Invoke-RestMethod -Uri "http://localhost:5000/api/scans/$scanId" `
                  -Method GET `
                  -Headers @{"Authorization" = "Bearer $token"}

# Esperar hasta que status sea "completed"
# Phases: subfinder → nmap → httpx → dnsx → openvas
```

### 3. Get DNS Results
```powershell
Invoke-RestMethod -Uri "http://localhost:5000/api/dns/scan/$scanId" `
                  -Method GET `
                  -Headers @{"Authorization" = "Bearer $token"} | ConvertTo-Json

# Debería retornar:
# {
#   "data": [
#     {
#       "id": "...",
#       "idEjecucion": "...",
#       "idTargets": "...",
#       "ip": "1.2.3.4",
#       "dominio": "example.com",
#       "tipoDns": "PTR",
#       "fechaResolucion": "...",
#       "exitoso": true,
#       "mensaje": null
#     }
#   ]
# }
```

### 4. Check Ejecucion Exists
```powershell
$ejecucionId = "EXTRACTION_FROM_PREVIOUS_RESPONSE"

$queryResult = Invoke-RestMethod -Uri "http://localhost:5000/api/ejecuciones/$ejecucionId" `
                                 -Method GET `
                                 -Headers @{"Authorization" = "Bearer $token"}

$queryResult | ConvertTo-Json
# Debería retornar objeto con Id, IdScan, FechaScan
```

---

## 🔍 SQL DIAGNOSTIC QUERIES

### 1. Check for Orphaned DNS Records
```sql
SELECT COUNT(*) as OrphanCount
FROM "DnsEnumerations" d
WHERE NOT EXISTS (
    SELECT 1 FROM "Ejecuciones" WHERE "Id" = d."IdEjecucion"
);
-- ✅ Should return: 0
```

### 2. Check DNS Records per Ejecucion
```sql
SELECT e."Id", COUNT(d."Id") as DnsCount
FROM "Ejecuciones" e
LEFT JOIN "DnsEnumerations" d ON d."IdEjecucion" = e."Id"
WHERE e."Id" IN ('recent-ejecucion-ids')
GROUP BY e."Id";
-- ✅ Should show DNS counts > 0 for recent executions
```

### 3. Check All FK Integrity
```sql
-- DNS Enumerations FKs
SELECT COUNT(*) as DnsOrphans FROM "DnsEnumerations" d
WHERE NOT EXISTS (SELECT 1 FROM "Ejecuciones" WHERE "Id" = d."IdEjecucion");

-- Targets FKs
SELECT COUNT(*) as TargetsOrphans FROM "Targets" t
WHERE NOT EXISTS (SELECT 1 FROM "Ejecuciones" WHERE "Id" = t."IdEjecucion");

-- OpenPorts FKs
SELECT COUNT(*) as PortsOrphans FROM "OpenPorts" op
WHERE NOT EXISTS (SELECT 1 FROM "Targets" WHERE "Id" = op."IdTargets");

-- All should return 0
```

### 4. Recent Scan Summary
```sql
SELECT 
    s."Id" as ScanId,
    s."ScanName",
    e."Id" as EjecucionId,
    COUNT(DISTINCT t."Id") as TargetCount,
    COUNT(DISTINCT d."Id") as DnsCount,
    e."FechaScan"
FROM "Scans" s
LEFT JOIN "Ejecuciones" e ON e."IdScan" = s."Id"
LEFT JOIN "Targets" t ON t."IdEjecucion" = e."Id"
LEFT JOIN "DnsEnumerations" d ON d."IdEjecucion" = e."Id"
WHERE e."FechaScan" > NOW() - INTERVAL '24 hours'
GROUP BY s."Id", s."ScanName", e."Id", e."FechaScan"
ORDER BY e."FechaScan" DESC;
```

---

## 📝 LOGGING & DEBUGGING

### Check Logs for DNSX Phase
```powershell
# Si logs están en archivo
Get-Content -Path "logs/backendapi.log" -Tail 100 | Select-String "DNSX|Fase 4"

# Si logs están en consola durante desarrollo
# Buscar en output:
# [Fase 4] DNSX: X IPs para resolver registros DNS
# [SaveResults] Guardando X registros DNS
# [SaveResults] Ejecucion creada con ID: ...
```

### Check for Transaction Errors
```powershell
Get-Content -Path "logs/backendapi.log" -Tail 100 | 
  Select-String "SaveResultsToDatabase|transaction|rollback|commit"
```

### Check Transaction in Code
```powershell
# En ScanQueueProcessor.cs líneas ~630-640
# Debería haber:
# using var transaction = await context.Database.BeginTransactionAsync(ct);
# ... código ...
# await transaction.CommitAsync(ct);
```

---

## 🚀 DEPLOYMENT VERIFICATION

### Before Deploying
```powershell
# 1. Compile
dotnet build -c Release
# ✅ Should be SUCCESS

# 2. Check appsettings
type BackEnd\appsettings.Production.json | 
  Select-String "ConnectionStrings|JWT|Cors"
# ✅ Should have correct values (no wildcards in CORS)

# 3. Check migrations
dotnet ef migrations list | Select-Object -Last 1
# ✅ Should be: UpdateDnsEnumerationForDnsxIntegration
```

### After Deploying
```powershell
# 1. Health check
curl http://localhost:5000/health

# 2. Simple scan test
# (Create scan as above)

# 3. Verify DNS endpoint
curl -H "Authorization: Bearer $token" \
     http://localhost:5000/api/dns/scan/$scanId
# ✅ Should return data (not 404)
```

---

## ⚡ PERFORMANCE MONITORING

### Check Query Performance (PostgreSQL)
```sql
-- Enable query logging
ALTER SYSTEM SET log_min_duration_statement = 1000;  -- Log queries > 1 second
SELECT pg_reload_conf();

-- Then check logs
SELECT query, mean_time, calls
FROM pg_stat_statements
WHERE query LIKE '%DnsEnumerations%'
ORDER BY mean_time DESC;

-- Disable when done
ALTER SYSTEM SET log_min_duration_statement = -1;
SELECT pg_reload_conf();
```

### Monitor Transaction Throughput
```powershell
# Sample query every 10 seconds
while ($true) {
    $count = psql -t -c "SELECT COUNT(*) FROM \"DnsEnumerations\" WHERE \"FechaResolucion\" > NOW() - INTERVAL '10 seconds';"
    Write-Host "$(Get-Date): DNS records in last 10s: $count"
    Start-Sleep -Seconds 10
}
```

---

## 🔐 SECURITY CHECKS

### JWT Token Validation
```powershell
# Get a token (from auth endpoint)
$authToken = "YOUR_JWT_TOKEN"

# Verify it works
Invoke-RestMethod -Uri "http://localhost:5000/api/scans" `
                  -Headers @{"Authorization" = "Bearer $authToken"} `
                  -Method GET

# Should NOT return 401 Unauthorized
```

### CORS Validation
```javascript
// Test from browser console
fetch('http://localhost:5000/api/dns/scan/test', {
  method: 'GET',
  headers: {
    'Authorization': 'Bearer ' + token
  }
})
.then(r => r.json())
.then(console.log)
.catch(e => {
  console.error('CORS issue:', e);
  // If you see CORS error, check appsettings AllowedOrigins
});
```

---

## 🐛 TROUBLESHOOTING

### Issue: 404 - No DNS Results
```
✗ Problem: GET /api/dns/scan/{scanId} returns 404

✓ Solution:
  1. Check: Ejecucion.Id exists
     SELECT "Id" FROM "Ejecuciones" LIMIT 1;
  
  2. Check: DnsEnumerations have correct IdEjecucion
     SELECT COUNT(*) FROM "DnsEnumerations" 
     WHERE "IdEjecucion" = '<ejecucion-id>';
  
  3. If count = 0: DNSX didn't run or save failed
     - Check logs for "[Fase 4] DNSX" errors
     - Check EscaneoPendiente.FaseActual = "dnsx"
```

### Issue: 500 Error in SaveResultsToDatabase
```
✗ Problem: SaveResultsToDatabase throws exception

✓ Solution:
  1. Check transaction is wrapped:
     grep -n "using var transaction" ScanQueueProcessor.cs
     grep -n "transaction.CommitAsync" ScanQueueProcessor.cs
  
  2. Check logs for the actual error
  
  3. Verify all FK relationships exist:
     SELECT * FROM "Ejecuciones" WHERE "Id" = '<id>';
     SELECT * FROM "Targets" WHERE "IdEjecucion" = '<id>';
```

### Issue: Multiple Scans Interfering
```
✗ Problem: Concurrent scans have mixed data

✓ Solution:
  1. Verify IServiceScopeFactory is used:
     grep -n "IServiceScopeFactory" ScanQueueProcessor.cs
  
  2. Verify SaveResultsToDatabase uses transaction:
     grep -n "BeginTransactionAsync" ScanQueueProcessor.cs
  
  3. Check logs show separate Ejecucion IDs:
     grep "Ejecucion creada con ID:" logs/
     (Should be different GUIDs for each scan)
```

---

## 📞 SUPPORT CONTACTS

| Role | Who | When to Contact |
|------|-----|-----------------|
| **Backend Lead** | [Name] | Architecture issues, major bugs |
| **Database Admin** | [Name] | Migration issues, query performance |
| **DevOps** | [Name] | Deployment issues, infrastructure |
| **Tests** | [Team] | Integration test failures |

---

**Quick Reference Generated:** 24 March 2026  
**For:** Development & Operations Teams  
**Keep this accessible during and after deployment**

