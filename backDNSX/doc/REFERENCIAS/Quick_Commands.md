# ⚡ Comandos Rápidos

## Setup Inicial

```powershell
# Clonar
git clone <repo>
cd backDNSX

# Restaurar packages
dotnet restore

# Build
dotnet build

# Migrations BD
cd BackEnd
dotnet ef database update
cd ..
```

---

## Ejecutar Aplicación

### Desarrollo (Local)

```powershell
# Terminal 1: BackEnd
cd BackEnd
dotnet run

# Terminal 2: DnsX
cd DnsX
dotnet run

# Terminal 3: Otros (Docker)
docker-compose up
```

### Producción (Docker)

```powershell
docker-compose up -d

# Logs
docker-compose logs -f backend
docker-compose logs -f dnsx

# Detener
docker-compose down
```

---

## Testing

### Test DnsX

```powershell
# Test de IP válida
curl -X GET "http://localhost:5210/api/dns/ptr/8.8.8.8"

# Test de IP inválida
curl -X GET "http://localhost:5210/api/dns/ptr/invalid"

# Health check
curl -X GET "http://localhost:5210/api/dns/health"
```

### Test BackEnd

```powershell
# Health check
curl -X GET "http://localhost:5000/health"

# Swagger
# Abre en browser: http://localhost:5000/swagger
```

### PowerShell Script

```powershell
# Test DnsX
$response = Invoke-RestMethod `
  -Uri "http://localhost:5210/api/dns/ptr/8.8.8.8" `
  -Method Get
$response | ConvertTo-Json

# Crear usuario
$body = @{
    email = "test@example.com"
    password = "Password123!"
} | ConvertTo-Json

$response = Invoke-RestMethod `
  -Uri "http://localhost:5000/api/auth/register" `
  -Method Post `
  -ContentType "application/json" `
  -Body $body

Write-Host "User ID: $($response.id)"
Write-Host "Token: $($response.token)"
```

---

## Base de Datos

### PostgreSQL

```powershell
# Conectar
psql -h localhost -U postgres -d dnsx_db

# Comandos SQL
SELECT COUNT(*) FROM "Usuarios";
SELECT * FROM "DnsEnumerations" LIMIT 10;
SELECT ip, dominio, fecha_resolucion FROM "DnsEnumerations" WHERE exitoso = true;
```

### Migrations

```powershell
cd BackEnd

# Crear migration
dotnet ef migrations add AddNewTable

# Actualizar BD
dotnet ef database update

# Listar migrations
dotnet ef migrations list

# Revert
dotnet ef migrations remove
```

---

## Debugging

### Logs en Consola

```powershell
# En appsettings.Development.json
{
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "Microsoft.EntityFrameworkCore.Database.Command": "Information"
    }
  }
}

# Luego ejecutar
dotnet run
```

### Breakpoints en VS/Rider

```csharp
// Agregar en código
System.Diagnostics.Debugger.Break();

// Luego ejecutar
dotnet run
```

### SQL Queries

```powershell
# Ver SQL generado por EF Core
# En Program.cs:
var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
optionsBuilder.LogTo(Console.WriteLine);
```

---

## Docker

### Build Imagen

```powershell
# BackEnd
cd BackEnd
docker build -t backend:latest .
cd ..

# DnsX
cd DnsX
docker build -t dnsx:latest .
cd ..
```

### Docker Compose

```powershell
# Iniciar todos los servicios
docker-compose up -d

# Ver estado
docker-compose ps

# Ver logs
docker-compose logs -f

# Detener específico
docker-compose stop backend

# Reiniciar específico
docker-compose restart backend

# Eliminar todo
docker-compose down -v  # -v elimina volumes
```

### Docker Network

```powershell
# Ver redes
docker network ls

# Inspeccionar red
docker network inspect dnsx-network

# Ejecutar comando en container
docker exec -it backend-container bash
```

---

## Monitoreo

### Ver Procesos

```powershell
# Ver puertos en uso
netstat -ano | findstr :5000
netstat -ano | findstr :5210

# Kill proceso
taskkill /PID 12345 /F
```

### Performance

```powershell
# Tiempo de respuesta
Measure-Command {
    Invoke-RestMethod http://localhost:5000/health
}

# Cargar
# Usa Apache Bench:
ab -n 100 -c 10 http://localhost:5000/health
```

---

## Git

```powershell
# Ver estado
git status

# Agregar cambios
git add .

# Commit
git commit -m "Mensaje"

# Push
git push origin main

# Ver logs
git log --oneline

# Revert commit
git revert HEAD~1
```

---

## Instalación de Herramientas

### dnsx

```powershell
# Opción 1: Go
go install -v github.com/projectdiscovery/dnsx/cmd/dnsx@latest

# Opción 2: Descargar pre-compilado
# https://github.com/projectdiscovery/dnsx/releases
# Copiar a C:\Tools\ o PATH
```

### Subfinder

```powershell
go install -v github.com/projectdiscovery/subfinder/v2/cmd/subfinder@latest
```

### Nmap

```powershell
# Chocolatey
choco install nmap

# O descargar: https://nmap.org/download.html
```

### HttpX

```powershell
go install -v github.com/projectdiscovery/httpx/cmd/httpx@latest
```

---

## Troubleshooting Rápido

### Puerto en uso
```powershell
# Buscar qué usa el puerto 5000
netstat -ano | findstr :5000

# Matar proceso
taskkill /PID 12345 /F

# Usar puerto diferente
dotnet run -- --urls="http://localhost:5001"
```

### BD no conecta
```powershell
# Verificar PostgreSQL corre
docker-compose ps postgres

# Resintciar
docker-compose restart postgres

# Ver logs
docker-compose logs postgres
```

### dnsx no encontrado
```powershell
# Verificar instalado
where dnsx.exe

# Si no existe, instalar
go install -v github.com/projectdiscovery/dnsx/cmd/dnsx@latest

# Verificar ruta PATH
$env:Path -split ";"
```

### Token JWT inválido
```powershell
# Generar uno nuevo
POST /api/auth/register

# Usar en headers
Authorization: Bearer <token>
```

---

## Ejemplos Completos

### Escaneo Completo (PowerShell)

```powershell
# 1. Crear usuario
$registerBody = @{
    email = "pentester@example.com"
    password = "SecurePassword123!"
} | ConvertTo-Json

$user = Invoke-RestMethod `
  -Uri "http://localhost:5000/api/auth/register" `
  -Method Post `
  -ContentType "application/json" `
  -Body $registerBody

$userId = $user.id
$token = $user.token

Write-Host "User ID: $userId"
Write-Host "Token: $token"

# 2. Crear escaneo
$scanBody = @{
    nombre = "Google Scan"
    periodo = 1
    targets = @(
        @{
            clave = "google"
            host = "google.com"
            ip = ""
            discovery = $true
        }
    )
} | ConvertTo-Json

$scan = Invoke-RestMethod `
  -Uri "http://localhost:5000/api/scans/usuario/$userId/crear-y-ejecutar" `
  -Method Post `
  -Headers @{Authorization = "Bearer $token"} `
  -ContentType "application/json" `
  -Body $scanBody

$scanId = $scan.id
Write-Host "Scan ID: $scanId"

# 3. Esperar a que complete
$maxWait = 0
while ($maxWait -lt 180) {  # 3 minutos
    $result = Invoke-RestMethod `
      -Uri "http://localhost:5000/api/scans/$scanId" `
      -Method Get `
      -Headers @{Authorization = "Bearer $token"}
    
    Write-Host "Estado: $($result.estado)"
    
    if ($result.estado -eq "completado") {
        Write-Host "✅ Escaneo completado"
        break
    }
    
    Start-Sleep -Seconds 5
    $maxWait += 5
}

# 4. Ver resultados DNS
$result.ejecuciones[0].targets | ForEach-Object {
    $_.dnsEnumerations | ForEach-Object {
        Write-Host "$($_.ip) → $($_.dominio)"
    }
}
```

---

## Próximos Pasos

- 🆘 Problemas: [`Troubleshooting.md`](Troubleshooting.md)
- ⚙️ Config: [`Configuration.md`](Configuration.md)
- 🔌 APIs: [`../TECNICA/04_API_Reference.md`](../TECNICA/04_API_Reference.md)

