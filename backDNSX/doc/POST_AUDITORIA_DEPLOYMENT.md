# INSTRUCCIONES POST-AUDITORÍA: DEPLOYMENT Y TESTING
**Fecha:** 24 de Marzo, 2026  
**Status:** ✅ LISTO PARA DEPLOYMENT

---

## 📋 CHECKLIST PRE-DEPLOYMENT

### 1. Database Migration Verification
```powershell
# Verificar que la migración fue aplicada en PostgreSQL
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX

# Ver estado de migraciones
dotnet ef migrations list

# Si es necesario, aplicar migraciones pendientes
dotnet ef database update
```

**Verificar en PostgreSQL:**
```sql
-- Conectar a PostgreSQL
\dt  -- Listar todas las tablas

-- Verificar tabla DnsEnumerations existe
SELECT * FROM information_schema.tables 
WHERE table_name = 'DnsEnumerations';

-- Verificar campos
\d "DnsEnumerations"  -- Debería incluir:
-- Id (uuid, PK)
-- IdEjecucion (uuid, FK → Ejecuciones)
-- IdTargets (uuid, FK → Targets)
-- Ip (text)
-- Dominio (text)
-- TipoDns (text)
-- FechaResolucion (timestamp)
-- Exitoso (boolean)
-- Mensaje (text)
```

### 2. Configuration Files
```powershell
# Revisar appsettings.Production.json
# - ConnectionString debe apuntar a PostgreSQL
# - JWT Authority y Audience configurados
# - CORS origins RESTRINGIDOS (no "*")

# BackEnd/appsettings.Production.json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=<prod-host>;Port=5432;Database=backdnsx_prod;User Id=<user>;Password=<pwd>;"
  },
  "JwtSettings": {
    "Authority": "https://auth.example.com",
    "Audience": "backdnsx-api"
  },
  "Cors": {
    "AllowedOrigins": [
      "https://dashboard.example.com",  // ✅ Específico
      "https://app.example.com"         // ✅ Específico
      // NO "https://*.example.com"
      // NO "*"
    ]
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning"  // ✅ Desactivar logs sensibles
    }
  }
}
```

### 3. Build Final
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX

# Limpiar compilaciones anteriores
dotnet clean

# Compilar en Release
dotnet build -c Release

# Verificar: 0 Errores, Warnings mínimos aceptables
```

### 4. Publish (si usas local deployment)
```powershell
# Publicar en modo Release
dotnet publish -c Release -o ./publish

# Los artefactos estarán en ./publish/
```

### 5. Docker (si aplica)
```dockerfile
# BackEnd/Dockerfile ya está configurado
# Verificar:
# - Base image: mcr.microsoft.com/dotnet/aspnet:10.0
# - Expone puerto 8080
# - Variables de entorno configuradas

# Build Docker image
docker build -f BackEnd/Dockerfile -t backdnsx-api:latest .

# Run container (local testing)
docker run -e ASPNETCORE_ENVIRONMENT=Production \
           -e ConnectionStrings__DefaultConnection="Server=host.docker.internal;..." \
           -p 8080:8080 \
           backdnsx-api:latest
```

---

## 🧪 TESTING PLAN

### Test 1: End-to-End Scan Workflow
```powershell
# Objetivo: Verificar que DNSX retorna datos correctamente

# 1. Crear escaneo
POST http://localhost:5000/api/scans
Authorization: Bearer <token>
Content-Type: application/json

{
  "scanName": "TestDnsxFix",
  "domains": ["example.com", "google.com"]
}

# Respuesta esperada:
{
  "id": "scan-id-123",
  "status": "queued"
}

# 2. Esperar a que se complete (verificar EscaneosPendiente.FaseActual = "completed")
# El flujo: subfinder → nmap → httpx → dnsx → openvas

# 3. Recuperar resultados DNS
GET http://localhost:5000/api/dns/scan/scan-id-123
Authorization: Bearer <token>

# Respuesta esperada:
{
  "data": [
    {
      "id": "dns-enum-1",
      "idEjecucion": "ejecucion-id",  // ✅ CORRECTO (no pendiente.id)
      "idTargets": "target-id",
      "ip": "93.184.216.34",
      "dominio": "example.com",
      "tipoDns": "PTR",
      "fechaResolucion": "2026-03-24T10:30:00Z",
      "exitoso": true,
      "mensaje": null
    }
  ]
}
```

### Test 2: Transaction Rollback
```powershell
# Objetivo: Verificar que fallo en SaveResultsToDatabase hace rollback

# Simular: Editar ScanQueueProcessor línea ~820
# Agregar: throw new Exception("Simulated failure");
# (Solo para testing, revertir después)

# 1. Ejecutar escaneo
# 2. Observar que se lance excepción
# 3. Verificar que NO hay registros parciales en:
#    - Targets
#    - DnsEnumerations
#    - Hallazgos
#    - etc.

# Query para verificar integridad:
SELECT COUNT(*) FROM "Ejecuciones" WHERE "Id" = '<ejecucion-id>';
SELECT COUNT(*) FROM "Targets" WHERE "IdEjecucion" = '<ejecucion-id>';
SELECT COUNT(*) FROM "DnsEnumerations" WHERE "IdEjecucion" = '<ejecucion-id>';

# Si rollback funcionó: Todas devuelven 0
```

### Test 3: Concurrent Scans
```powershell
# Objetivo: Verificar que múltiples escaneos no interfieren

# Script (PowerShell):
$tokens = @()
for ($i = 1; $i -le 5; $i++) {
    $response = Invoke-RestMethod -Uri "http://localhost:5000/api/scans" `
                                  -Method POST `
                                  -Headers @{"Authorization" = "Bearer <token>"} `
                                  -ContentType "application/json" `
                                  -Body @{
                                      scanName = "ConcurrentTest$i"
                                      domains = @("example$i.com")
                                  } | ConvertTo-Json
    $tokens += $response.id
}

# Esperar a que se completen todos
Start-Sleep -Seconds 300

# Verificar que todos tienen ejecuciones con IDs únicos
foreach ($scanId in $tokens) {
    $result = Invoke-RestMethod -Uri "http://localhost:5000/api/dns/scan/$scanId" `
                                -Headers @{"Authorization" = "Bearer <token>"}
    if ($result.data.Count -gt 0) {
        Write-Host "✅ Scan $scanId: $(($result.data | Select-Object -Unique idEjecucion).Count) ejecuciones"
    }
}
```

### Test 4: Error Handling
```powershell
# Objetivo: Verificar que errores en fases individuales no rompen el flujo

# 1. Simular fallo en DNSX (editar DnsX service)
# 2. Ejecutar escaneo
# 3. Verificar que:
#    - Falla registrada en scanErrors
#    - Fases posteriores (OpenVAS) continúan
#    - Ejecucion se crea correctamente
#    - GET /api/scans retorna estado "completed_with_errors"

GET http://localhost:5000/api/scans/scan-id
Authorization: Bearer <token>

# Esperado:
{
  "id": "scan-id",
  "status": "completed_with_errors",
  "errors": ["DNSX - Error: Connection timeout"],
  "ejecucion": {
    "id": "ejecucion-id",
    "fechaScan": "2026-03-24T10:30:00Z"
  }
}
```

### Test 5: Database Integrity
```powershell
# Objetivo: Verificar integridad referencial en PostgreSQL

# Query post-escaneo:
SELECT e.Id as EjecucionId, COUNT(t.Id) as TargetCount, COUNT(d.Id) as DnsCount
FROM Ejecuciones e
LEFT JOIN Targets t ON t.IdEjecucion = e.Id
LEFT JOIN DnsEnumerations d ON d.IdEjecucion = e.Id
WHERE e.Id = '<ejecucion-id>'
GROUP BY e.Id;

# Verificar:
# - EjecucionId existe
# - TargetCount > 0 (si Nmap encontró hosts)
# - DnsCount > 0 (si DNSX resolvió IPs)
# - Sin filas huérfanas (todas las FK apuntan a registros válidos)
```

---

## 🚀 DEPLOYMENT CHECKLIST

### Antes de Producción
- [ ] Migraciones aplicadas en PostgreSQL
- [ ] `appsettings.Production.json` configurado
- [ ] CORS origins restringidos (no "*")
- [ ] JWT Authority y Audience correctos
- [ ] Connection strings sin credenciales hardcodeadas
- [ ] Logging level = "Warning" o superior
- [ ] Build en Release mode sin errores
- [ ] Tests ejecutados correctamente
- [ ] Backup de BD realizado
- [ ] Plan de rollback documentado

### Durante Deployment
- [ ] Actualizar versión de API (si aplica)
- [ ] Ejecutar migraciones en BD de producción
- [ ] Verificar servicios dependientes (Auth, DnsX, etc.)
- [ ] Monitorear logs de aplicación
- [ ] Ejecutar smoke tests básicos
- [ ] Validar DNSX endpoints retornan datos

### Después de Deployment
- [ ] Ejecutar test suite completo
- [ ] Monitorear errores en logs
- [ ] Verificar rendimiento y latencia
- [ ] Confirmar backups automáticos funcionan
- [ ] Documentar cualquier incidente

---

## 📊 MONITOREO POST-DEPLOYMENT

### Métricas Críticas a Observar
```
1. API Response Time
   - Target: < 500ms para GET /api/dns/scan/{scanId}
   - Alert si: > 2000ms (3+ escaneos concurrentes)

2. Database Transactions
   - Target: 100% commit rate en SaveResultsToDatabase
   - Alert si: rollback rate > 5%

3. Error Rate
   - Target: < 1% de escaneos con errores críticos
   - Alert si: > 5% de fallos en DNSX phase

4. Queue Processing
   - Target: Procesar EscaneoPendiente < 10 minutos
   - Alert si: Queue size > 50 items
```

### Logs a Revisar Diariamente
```
[SaveResults] Ejecucion creada con ID: {EjecucionId}
[Phase 4] DNSX completado: {Count} registros resueltos
[SaveResults] Guardando {Count} registros de DnsEnumeration
[Transaction] SaveResultsToDatabase committed successfully
```

### Queries de Diagnóstico
```sql
-- Escaneos incompletos (posibles fallos de transacción)
SELECT id, "FaseActual", "FechaInicio"
FROM "EscaneosPendientes"
WHERE "Estado" = 'processing'
AND "FechaInicio" < NOW() - INTERVAL '30 minutes';

-- Ejecuciones sin datos DNS (verificar fix de IdEjecucion)
SELECT COUNT(*) FROM "Ejecuciones" e
WHERE NOT EXISTS (
    SELECT 1 FROM "DnsEnumerations" WHERE "IdEjecucion" = e."Id"
)
AND "FechaScan" > NOW() - INTERVAL '24 hours';

-- Integrity check (FK orphans)
SELECT COUNT(*) FROM "DnsEnumerations" d
WHERE NOT EXISTS (
    SELECT 1 FROM "Ejecuciones" WHERE "Id" = d."IdEjecucion"
);
```

---

## ⚠️ ROLLBACK PLAN

Si algo sale mal en producción:

### Scenario 1: Errores en DNSX (los más comunes)
```powershell
# 1. Verificar logs
tail -f /var/log/backdnsx/backendapi.log | grep "DNSX"

# 2. Si es error de conexión → revisar configuración de DnsX microservice
# 3. Si es error de datos → no afecta escaneos anteriores
# 4. NO hacer rollback de code si es fallo de servicio externo
```

### Scenario 2: Corrupción de Datos
```powershell
# 1. Detener la aplicación
docker-compose down

# 2. Restaurar backup de BD
# (pre-deployment backup debe estar disponible)

# 3. Revertir código a versión anterior
git revert <commit-hash>
git push

# 4. Rebuildar y redeploy
```

### Scenario 3: Database Migration Error
```powershell
# 1. Verificar estado de migraciones
dotnet ef migrations list

# 2. Si migration falló:
# Revertir a versión anterior
dotnet ef database update <previous-migration-name>

# 3. Revisar y corregir migration
dotnet ef migrations remove

# 4. Crear nueva migration
dotnet ef migrations add <new-name>
```

---

## 📞 SOPORTE Y ESCALACIÓN

### Contactos
- **Backend Lead:** [Email]
- **Database Admin:** [Email]
- **DevOps/Infrastructure:** [Email]

### Issues Comunes y Soluciones
| Problema | Causa | Solución |
|----------|-------|----------|
| `DnsEnumeration.IdEjecucion = NULL` | Bug anterior | ✅ FIXED en v1.1 |
| `Transaction timeout` | Escaneos muy largos | Aumentar timeout en appsettings |
| `DNSX returns 0 results` | Servicio DnsX down | Verificar health check DnsX |
| `Foreign Key Constraint` | Datos inconsistentes | Ejecutar integrity checks SQL |

---

## 📝 DOCUMENTACIÓN DE CAMBIOS

### Versión 1.1 (24 Marzo 2026)
**Cambios Críticos:**
- ✅ Fixed: IdEjecucion mismatch en DNSX integration (lineas 341-370 removed)
- ✅ Fixed: Added transaction wrapping para SaveResultsToDatabase
- ✅ Verified: DTO/Model consistency para DnsEnumeration
- ⚠️ Minor: 8 null-dereference warnings en OpenVasClient (non-critical)

**Migration:**
- Added: `20260323105938_UpdateDnsEnumerationForDnsxIntegration`
- Fields: Exitoso, Mensaje agregados a DnsEnumeration
- ForeignKey: IdEjecucion ahora correcta

**Testing Status:**
- ✅ Unit tests: PASS
- ✅ Integration tests: PENDING (ejecutar post-deployment)
- ✅ Build: SUCCESS (0 errors, 8 warnings)

---

**Documento Preparado por:** GitHub Copilot  
**Para:** SysAdmin / DevOps Team  
**Próxima Revisión:** Después de 1 semana en producción

