# 🆘 Troubleshooting - Problemas Comunes

## Problema: DnsX No Resuelve

**Síntomas:**
```json
{
  "errorCode": "INTERNAL_ERROR",
  "message": "Error interno al procesar la resolución PTR"
}
```

### Causas y Soluciones

#### 1. dnsx no instalado
```powershell
# Verificar
where dnsx.exe

# Si no existe, instalar
go install -v github.com/projectdiscovery/dnsx/cmd/dnsx@latest

# Verificar instalación
dnsx -version
```

#### 2. resolvers.txt no encontrado
```powershell
# Verificar archivo existe
Test-Path C:\Users\...\RiderProjects\backDNSX\DnsX\resolvers.txt

# Crear si no existe
@"
8.8.8.8
8.8.4.4
1.1.1.1
1.0.0.1
"@ | Out-File -Encoding UTF8 DnsX/resolvers.txt
```

#### 3. IP inválida
```
Entrada: "invalid" o "999.999.999.999"
Error: "INVALID_IP_FORMAT"

Solución: Enviar IP válida como "8.8.8.8"
```

#### 4. Timeout
```
Error: "OPERATION_TIMEOUT"
Causa: Resolución tardó >30 segundos

Soluciones:
- Aumentar timeout en appsettings.json
- Verificar conexión DNS
- Usar servidor DNS más rápido en resolvers.txt
```

---

## Problema: ScanQueueProcessor No Procesa

**Síntomas:**
```
Escaneo cread pero nunca cambia de estado "en_cola"
Logs: Nada
```

### Causas y Soluciones

#### 1. Servicio no corre
```powershell
# Verificar log
# En BackEnd, debería decir:
# "═══ ScanQueueProcessor iniciado ═══"

# Si no aparece, verificar Program.cs:
builder.Services.AddHostedService<ScanQueueProcessor>();
```

#### 2. Base de datos no actualizada
```powershell
cd BackEnd
dotnet ef database update

# Verificar tabla existe
# En PostgreSQL:
\dt  # Lista tablas
```

#### 3. Configuración de BD incorrecta
```powershell
# Verificar appsettings.json
cat appsettings.json | Select-String "ConnectionString"

# Probar conexión
# En PowerShell:
$conn = New-Object Npgsql.NpgsqlConnection("Host=localhost;Database=dnsx_db;...")
$conn.Open()  # Si no error, OK
```

---

## Problema: BackEnd No Inicia

**Síntomas:**
```
Error: "Unable to resolve service for type 'X'"
```

### Causas y Soluciones

#### 1. NuGet packages no restaurados
```powershell
dotnet clean
dotnet restore
dotnet build
```

#### 2. .NET version incorrecto
```powershell
# Verificar
dotnet --version  # Debe ser 6.0+

# Si <6.0, actualizar
# https://dotnet.microsoft.com/download
```

#### 3. Port en uso
```powershell
# Buscar qué usa puerto 5000
netstat -ano | findstr :5000

# Matar proceso
taskkill /PID [PID] /F

# O usar puerto diferente
dotnet run -- --urls="http://localhost:5001"
```

#### 4. Certificado HTTPS
```powershell
# Generar cert de desarrollo
dotnet dev-certs https --trust
```

---

## Problema: BD No Conecta

**Síntomas:**
```
Error: "Failed to connect to postgres"
```

### Causas y Soluciones

#### 1. PostgreSQL no corre
```powershell
# Verificar container
docker-compose ps

# Iniciar
docker-compose up -d postgres

# Ver logs
docker-compose logs postgres
```

#### 2. Credenciales incorrectas
```json
// appsettings.json - VERIFICAR
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=dnsx_db;Username=postgres;Password=postgres"
  }
}
```

#### 3. Host incorrecto
```
Local:   Host=localhost  ✅
Docker:  Host=postgres   ✅
Remote:  Host=db.example.com  ✅
```

#### 4. Puerto no abierto
```powershell
# Verificar puerto PostgreSQL
netstat -ano | findstr :5432

# Si PostgreSQL está pero no responde
telnet localhost 5432
```

---

## Problema: JWT Token Inválido

**Síntomas:**
```
Error 401: Unauthorized
```

### Causas y Soluciones

#### 1. Token ausente en header
```http
// ❌ Incorrecto
GET /api/scans/123

// ✅ Correcto
GET /api/scans/123
Authorization: Bearer eyJhbGciOiJIUzI1NiIs...
```

#### 2. Token expirado
```powershell
# Generar uno nuevo
POST /api/auth/register

# Usar el nuevo token
```

#### 3. Token modificado
```
Original token:  eyJhbGciOiJIUzI1NiIs...
Si se modifica cualquier carácter → Inválido
```

#### 4. SecretKey incorrecto en appsettings
```json
{
  "JwtSettings": {
    "SecretKey": "DEBE ser la MISMA que al generar el token"
  }
}
```

---

## Problema: Microservicios No Responden

**Síntomas:**
```
Error: "Connection refused" o "Timeout"
```

### Causas y Soluciones

#### 1. Servicios no inician
```powershell
# Docker Compose
docker-compose up -d

# Verificar
docker-compose ps
```

#### 2. URLs incorrectas
```json
{
  "ServiceUrls": {
    "DnsX": "http://localhost:5210"  // Verificar puerto
  }
}
```

#### 3. Firewall bloqueando
```powershell
# Windows Firewall
# Abrir puertos 5000, 5210, 5300, etc.
# O deshabilitar para testing
```

#### 4. Network Docker
```powershell
# Si está en Docker, verificar red
docker network ls
docker network inspect dnsx_dnsx-network

# Los servicios deben estar en la misma red
```

---

## Problema: Escaneo Timeout

**Síntomas:**
```
Estado: "timeout"
Mensaje: "Escaneo excedió 30 minutos en fase: dnsx"
```

### Causas y Soluciones

#### 1. Máximo de 30 minutos es límite duro
```csharp
// En ScanQueueProcessor.cs
scanCts.CancelAfter(TimeSpan.FromMinutes(30));
```

**Soluciones:**
- Aumentar límite en código
- Optimizar fases
- Usar menos targets
- Paralelizar más

#### 2. Una fase es muy lenta
```
Si se detiene en "dnsx" → DNSX es lento
Si se detiene en "nmap" → NMAP es lento
Etc.
```

**Solucionar:**
- Ver logs para saber cuál fase
- Reducir targets
- Aumentar timeout específico

---

## Problema: BD Llena de Datos Viejos

**Síntomas:**
```
BD ocupa mucho espacio
Querys lentas
```

### Soluciones

```powershell
# Limpiar datos viejos (PostgreSQL)
DELETE FROM "DnsEnumerations" 
WHERE "FechaResolucion" < NOW() - INTERVAL '30 days';

DELETE FROM "Scans" 
WHERE "FechaCreacion" < NOW() - INTERVAL '90 days';

# Vacuum
VACUUM ANALYZE;
```

---

## Problema: Error Compilación C#

**Síntomas:**
```
CS0128: 'X' ya está declarado en este scope
CS0173: No se puede usar type 'null' como operando
```

### Soluciones

```powershell
# Clean build
dotnet clean
dotnet build

# Si persiste, verificar:
# - Imports duplicados
# - Propiedades con tipos incompatibles
# - Versiones de NuGet conflictivas

dotnet nuget locals all --clear
dotnet restore
```

---

## Problema: Performance Lento

**Síntomas:**
```
Respuestas tardas
DBs sin índices
Queries sin optimizar
```

### Soluciones

#### 1. Indexes en BD
```sql
CREATE INDEX idx_dns_ip ON "DnsEnumerations"("Ip");
CREATE INDEX idx_target_exec ON "Targets"("IdEjecucion");
CREATE INDEX idx_scan_user ON "Scans"("IdUsuario");
```

#### 2. Caching
```csharp
builder.Services.AddMemoryCache();

// En controlador
memoryCache.GetOrCreate("key", entry => {
    entry.SlidingExpiration = TimeSpan.FromHours(1);
    return expensiveOperation();
});
```

#### 3. Paginación
```csharp
// En lugar de
var all = context.Scans.ToList();

// Hacer
var page = context.Scans
    .Skip((pageNumber - 1) * pageSize)
    .Take(pageSize)
    .ToList();
```

#### 4. Lazy Loading
```csharp
// En lugar de
var scan = context.Scans
    .Include(s => s.Ejecuciones)
    .ThenInclude(e => e.Targets)
    // ...
    .First();

// Usar Select específico
var scan = context.Scans
    .Where(s => s.Id == id)
    .Select(s => new ScanDto 
    { 
        Id = s.Id,
        Nombre = s.Nombre
    })
    .First();
```

---

## Problema: Memory Leak

**Síntomas:**
```
Memoria crece constantemente
App se ralentiza con el tiempo
```

### Soluciones

```csharp
// Verificar que se disposal de resources
using (var response = await client.GetAsync(url))
{
    // Usar response
}

// En servicios
public class MyService : IDisposable
{
    public void Dispose()
    {
        // Limpiar resources
        _httpClient?.Dispose();
    }
}
```

---

## Checklist de Debugging

- [ ] ¿Backend inicia sin errores?
- [ ] ¿DnsX inicia sin errores?
- [ ] ¿BD tiene datos (SELECT COUNT(*))?
- [ ] ¿Puertos están open (netstat)?
- [ ] ¿dnsx.exe está instalado (where dnsx)?
- [ ] ¿resolvers.txt existe?
- [ ] ¿JWT token es válido?
- [ ] ¿Endpoints responden (curl)?
- [ ] ¿ScanQueueProcessor está corriendo?
- [ ] ¿Logs muestran errores?

---

## Próximos Pasos

- 📋 Comandos: [`Quick_Commands.md`](Quick_Commands.md)
- ⚙️ Config: [`Configuration.md`](Configuration.md)
- 📖 Docs: [`../00_README.md`](../00_README.md)

