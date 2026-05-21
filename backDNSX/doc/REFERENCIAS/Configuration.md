# ⚙️ Configuración

## Variables de Entorno

### BackEnd

#### ConnectionStrings
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=dnsx_db;Username=postgres;Password=postgres;Port=5432"
  }
}
```

**Opciones:**
- **PostgreSQL**: `Host=localhost;Database=dnsx_db;Username=postgres;Password=...`
- **SQL Server**: `Server=localhost;Database=dnsx_db;Integrated Security=true;`
- **SQLite**: `Data Source=dnsx.db`

#### ServiceUrls
```json
{
  "ServiceUrls": {
    "Subfinder": "http://localhost:5300",
    "Nmap": "http://localhost:5165",
    "Httpx": "http://localhost:5223",
    "DnsX": "http://localhost:5210",
    "OpenVas": "http://localhost:5120"
  }
}
```

#### JwtSettings
```json
{
  "JwtSettings": {
    "SecretKey": "tu-clave-secreta-de-al-menos-32-caracteres",
    "ExpirationMinutes": 60
  }
}
```

**Nota**: En producción, usar valores seguros (no hardcoded).

#### Logging
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.EntityFrameworkCore": "Warning"
    }
  }
}
```

### DnsX

#### DnsxSettings
```json
{
  "DnsxSettings": {
    "ResolversFilePath": "DnsX/resolvers.txt",
    "TimeoutSeconds": 30
  }
}
```

---

## Puertos Predeterminados

| Servicio | Puerto | Descripción |
|----------|--------|-------------|
| BackEnd | 5000 | API REST principal |
| DnsX | 5210 | Resolución DNS |
| Subfinder | 5300 | Descubrimiento |
| Nmap | 5165 | Escaneo de puertos |
| HttpX | 5223 | Detección de tech |
| OpenVAS | 5120 | Análisis de CVEs |
| PostgreSQL | 5432 | Base de datos |

---

## Docker Compose

```yaml
version: '3.8'

services:
  # Base de Datos
  postgres:
    image: postgres:14
    environment:
      POSTGRES_DB: dnsx_db
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: postgres
    ports:
      - "5432:5432"
    volumes:
      - pgdata:/var/lib/postgresql/data

  # BackEnd
  backend:
    build: ./BackEnd
    ports:
      - "5000:5000"
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      ConnectionStrings__DefaultConnection: "Host=postgres;Database=dnsx_db;Username=postgres;Password=postgres"
    depends_on:
      - postgres
    networks:
      - dnsx-network

  # DnsX
  dnsx:
    build: ./DnsX
    ports:
      - "5210:5210"
    environment:
      ASPNETCORE_ENVIRONMENT: Development
    networks:
      - dnsx-network

  # Subfinder
  subfinder:
    image: projectdiscovery/subfinder:latest
    ports:
      - "5300:5300"
    networks:
      - dnsx-network

  # ... otros servicios

networks:
  dnsx-network:
    driver: bridge

volumes:
  pgdata:
```

---

## appsettings.Development.json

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
    "SecretKey": "desarrollo-clave-corta-solo-para-testing-no-usar-en-prod",
    "ExpirationMinutes": 120
  },
  
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.EntityFrameworkCore": "Information"
    }
  }
}
```

---

## appsettings.Production.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=${DB_HOST};Database=${DB_NAME};Username=${DB_USER};Password=${DB_PASSWORD}"
  },
  
  "ServiceUrls": {
    "Subfinder": "http://subfinder:5300",
    "Nmap": "http://nmap:5165",
    "Httpx": "http://httpx:5223",
    "DnsX": "http://dnsx:5210",
    "OpenVas": "http://openvas:5120"
  },
  
  "JwtSettings": {
    "SecretKey": "${JWT_SECRET_KEY}",
    "ExpirationMinutes": 60
  },
  
  "Logging": {
    "LogLevel": {
      "Default": "Warning",
      "Microsoft.EntityFrameworkCore": "Error"
    }
  }
}
```

---

## Variables de Entorno (Docker)

### .env file
```
# Database
DB_HOST=postgres
DB_NAME=dnsx_db
DB_USER=postgres
DB_PASSWORD=postgres

# JWT
JWT_SECRET_KEY=tu-clave-de-32-caracteres-minimo

# Environment
ASPNETCORE_ENVIRONMENT=Development
```

**Uso en docker-compose:**
```yaml
environment:
  - DB_HOST=${DB_HOST}
  - DB_USER=${DB_USER}
```

---

## CORS

```csharp
// Program.cs
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()      // ⚠️ No en producción
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Para producción:
options.AddPolicy("AllowFrontend", policy =>
{
    policy.WithOrigins("https://yourdomain.com")
          .AllowAnyMethod()
          .AllowAnyHeader()
          .AllowCredentials();
});
```

---

## HTTPS/SSL

### Generar certificado (Development)
```powershell
dotnet dev-certs https --trust
```

### Habilitar HTTPS
```json
{
  "Kestrel": {
    "Endpoints": {
      "Https": {
        "Url": "https://localhost:5001"
      }
    }
  }
}
```

---

## Proxy Reverso (Nginx)

```nginx
server {
    listen 80;
    server_name your-domain.com;

    location / {
        proxy_pass http://backend:5000;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }

    location /api/dns {
        proxy_pass http://dnsx:5210;
        proxy_set_header Host $host;
    }
}
```

---

## Límites y Timeouts

```csharp
// Program.cs
builder.Services.AddHttpClient("default")
    .ConfigureHttpClient(client =>
    {
        client.Timeout = TimeSpan.FromMinutes(10);
    });
```

```json
{
  "Kestrel": {
    "Limits": {
      "MaxRequestBodySize": 104857600,  // 100 MB
      "RequestHeadersTimeout": "00:00:30"
    }
  }
}
```

---

## Base de Datos

### Migration Commands

```powershell
# Crear migration
dotnet ef migrations add InitialCreate

# Actualizar BD
dotnet ef database update

# Ver migrations
dotnet ef migrations list

# Revert última migration
dotnet ef migrations remove
```

### Seed Data (opcional)

```csharp
// Data/AppDbContext.cs
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    // Agregar usuarios de prueba
    modelBuilder.Entity<Usuario>().HasData(
        new Usuario 
        { 
            Id = Guid.NewGuid(),
            Email = "admin@example.com",
            PasswordHash = "..." // BCrypt hash
        }
    );
}
```

---

## Próximos Pasos

- 🆘 Problemas: [`Troubleshooting.md`](Troubleshooting.md)
- ⚡ Comandos rápidos: [`Quick_Commands.md`](Quick_Commands.md)
- 🔌 APIs: [`../TECNICA/04_API_Reference.md`](../TECNICA/04_API_Reference.md)

