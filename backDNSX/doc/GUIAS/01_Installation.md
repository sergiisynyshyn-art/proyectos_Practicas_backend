# 📦 Instalación y Setup

## Requisitos Previos

```powershell
# Verificar .NET
dotnet --version  # Debe ser 6.0+

# Verificar Git
git --version

# Verificar Docker (opcional pero recomendado)
docker --version
```

---

## 1️⃣ Clonar Repositorio

```powershell
cd C:\Proyectos  # O donde guardes proyectos
git clone <URL-REPO>
cd backDNSX
```

---

## 2️⃣ Restaurar NuGet Packages

```powershell
# En la raíz del proyecto
dotnet restore
```

---

## 3️⃣ Compilar Solución

```powershell
dotnet build BackEnd.sln
```

Si hay errores, verifica:
- ✅ .NET version 6+
- ✅ NuGet packages restaurados
- ✅ Archivos no corruptos

---

## 4️⃣ Instalar Herramientas Externas

### dnsx (Requerido para DnsX)
```powershell
# Windows - Opción 1: Go
go install -v github.com/projectdiscovery/dnsx/cmd/dnsx@latest

# Windows - Opción 2: Descarga pre-compilado
# https://github.com/projectdiscovery/dnsx/releases
# Coloca dnsx.exe en PATH o en C:\Tools\
```

### Herramientas opcionales (si corres localmente sin Docker)
```powershell
# Subfinder
go install -v github.com/projectdiscovery/subfinder/v2/cmd/subfinder@latest

# Nmap
choco install nmap  # O descarga desde nmap.org

# HttpX
go install -v github.com/projectdiscovery/httpx/cmd/httpx@latest
```

---

## 5️⃣ Configurar Base de Datos

### Opción A: PostgreSQL Local

```powershell
# Crear BD
CREATE DATABASE dnsx_db;

# En appsettings.Development.json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=dnsx_db;Username=postgres;Password=YOUR_PASSWORD"
  }
}
```

### Opción B: SQL Server Local

```powershell
# Crear BD
CREATE DATABASE dnsx_db;

# En appsettings.Development.json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=dnsx_db;Integrated Security=true;"
  }
}
```

### Opción C: SQLite (Development)

```powershell
# En appsettings.Development.json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=dnsx.db"
  }
}
```

---

## 6️⃣ Aplicar Migrations

```powershell
cd BackEnd

# Crear BD desde migrations
dotnet ef database update

# O crear migration nueva si es necesario
dotnet ef migrations add InitialCreate
dotnet ef database update
```

---

## 7️⃣ Configurar appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=dnsx_db;Username=postgres;Password=postgres"
  },
  
  "ServiceUrls": {
    "Subfinder": "http://localhost:5300",
    "Nmap": "http://localhost:5165",
    "Httpx": "http://localhost:5223",
    "DnsX": "http://localhost:5210",
    "OpenVas": "http://localhost:5120"
  },
  
  "JwtSettings": {
    "SecretKey": "TuClaveSecretaDe32CaracteresOmás",
    "ExpirationMinutes": 60
  },
  
  "DnsxSettings": {
    "ResolversFilePath": "DnsX/resolvers.txt",
    "TimeoutSeconds": 30
  }
}
```

---

## 8️⃣ Iniciar Servicios (Docker)

```powershell
# En la raíz del proyecto
docker-compose up -d

# Verificar estado
docker-compose ps

# Ver logs
docker-compose logs -f backend
```

---

## 9️⃣ Iniciar BackEnd

```powershell
cd BackEnd

# Development
dotnet run

# Production
dotnet run --configuration Release

# Puerto customizado
dotnet run -- --urls="http://localhost:5001"
```

BackEnd correrá en:
- 🔗 http://localhost:5000 (predeterminado)
- 📚 Swagger: http://localhost:5000/swagger

---

## 🔟 Verificación Final

```powershell
# Verificar BackEnd
Invoke-WebRequest http://localhost:5000/health

# Verificar DnsX
Invoke-WebRequest http://localhost:5210/api/dns/ptr/8.8.8.8
# Resultado: {"ip":"8.8.8.8","ptrRecord":"dns.google","success":true}

# Verificar BD
# Ejecuta en PostgreSQL:
\dt  # Lista todas las tablas
SELECT COUNT(*) FROM "Usuarios";
```

---

## ✅ Checklist Final

- [ ] .NET 6+ instalado
- [ ] Repository clonado
- [ ] NuGet packages restaurados
- [ ] Solución compila sin errores
- [ ] dnsx instalado y en PATH
- [ ] BD configurada y migration aplicada
- [ ] appsettings.json actualizado
- [ ] Docker compose corriendo (si usas Docker)
- [ ] BackEnd inicia sin errores
- [ ] Endpoints responden (health check)

✅ **Si todo está verde**, continúa con [`02_Quick_Start.md`](02_Quick_Start.md)

