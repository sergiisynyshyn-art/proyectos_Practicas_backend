# Docker Setup - Arquitectura de Scanning

## Descripción

Este proyecto contiene una arquitectura de microservicios en Docker para un sistema completo de scanning de vulnerabilidades:

- **BackEnd API**: Gestión de base de datos y usuarios
- **Nmap API**: Descubrimiento de hosts y puertos
- **HttpX API**: Enumeración de aplicaciones web
- **OpenVas Orchestrator**: Orquestación e integración

## Arquitectura

```
┌─────────────────────────────────────────────┐
│           Docker Compose Network            │
│          (scanning_network - Bridge)        │
└─────────────────────────────────────────────┘
         │              │              │
    ┌────▼──┐      ┌────▼──┐      ┌───▼────┐
    │ Nmap  │      │ HttpX │      │ OpenVas│
    │ 5165  │      │ 5223  │      │  5120  │
    └────┬──┘      └────┬──┘      └───┬────┘
         │              │              │
    ┌────▼──────────────▼──────────────▼────┐
    │         Backend API (5000)             │
    │        + PostgreSQL (5432)             │
    └────────────────────────────────────────┘
```

## Requisitos

- **Docker** 20.10+
- **Docker Compose** 2.0+
- Mínimo 4GB RAM disponible
- Mínimo 10GB espacio en disco

## Iniciar Servicios

### 1. Build y Start
```bash
cd C:\Users\jorge.morgado\Desktop\back
docker-compose up -d --build
```

### 2. Verificar Estado
```bash
docker-compose ps
```

Expected output:
```
NAME                      COMMAND                  SERVICE      STATUS           PORTS
backend_api               dotnet BackEnd.dll       backend      Up 2 minutes     0.0.0.0:5000->5000/tcp
httpx_scanner             dotnet HttpXApi.dll      httpx        Up 2 minutes     0.0.0.0:5223->5223/tcp
nmap_scanner              dotnet Nmap.dll          nmap         Up 2 minutes     0.0.0.0:5165->5165/tcp
openvas_orchestrator      dotnet OpenVas.dll       openvas      Up 2 minutes     0.0.0.0:5120->5120/tcp
postgres_scanning         postgres:16-alpine       postgres     Up 2 minutes     0.0.0.0:5432->5432/tcp
```

### 3. Ver Logs
```bash
# Todos los servicios
docker-compose logs -f

# Servicio específico
docker-compose logs -f nmap
docker-compose logs -f httpx
docker-compose logs -f openvas
docker-compose logs -f backend
```

## URLs de Servicios

| Servicio | URL | Descripción |
|----------|-----|-------------|
| Backend | http://localhost:5000 | API REST principal |
| Nmap | http://localhost:5165 | Scanner de hosts/puertos |
| HttpX | http://localhost:5223 | Scanner web |
| OpenVas Orch | http://localhost:5120 | Orquestador |
| PostgreSQL | localhost:5432 | Base de datos |

## Configuración

### Variables de Entorno

#### Backend (appsettings.json)
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=postgres;Port=5432;Database=scanning_db;Username=admin;Password=admin123"
  }
}
```

#### OpenVas (appsettings.json)
```json
{
  "ServiceUrls": {
    "Nmap": "http://nmap:5165",
    "Httpx": "http://httpx:5223"
  },
  "OpenVas": {
    "Url": "http://openvas-backend:9392"
  }
}
```

## Ejemplos de Uso

### Escaneo Completo
```bash
curl -X POST "http://localhost:5120/api/fullscan/start" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "192.168.1.0/24",
    "nmapScanType": "normal",
    "runHttpx": true,
    "runNmap": true
  }'
```

### Solo Nmap
```bash
curl -X POST "http://localhost:5165/api/nmap/scan" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "example.com",
    "scanType": "normal"
  }'
```

### Solo HttpX
```bash
curl "http://localhost:5223/api/httpx/scan?target=example.com"
```

## Gestión de Servicios

### Detener Servicios
```bash
docker-compose down
```

### Detener y Limpiar Volúmenes
```bash
docker-compose down -v
```

### Reconstruir Imágenes
```bash
docker-compose build --no-cache
```

### Reiniciar un Servicio
```bash
docker-compose restart nmap
docker-compose restart httpx
docker-compose restart openvas
docker-compose restart backend
```

### Ver Uso de Recursos
```bash
docker stats
```

## Troubleshooting

### Puerto ya está en uso
```bash
# Cambiar puertos en compose.yaml
# Ejemplo:
ports:
  - "5165:5165"  # Cambiar primer número
  - "5166:5165"  # A este
```

### PostgreSQL no conecta
```bash
# Esperar a que el servicio esté ready
docker-compose logs postgres

# Reiniciar PostgreSQL
docker-compose restart postgres
```

### Nmap/HttpX no disponibles desde OpenVas
```bash
# Verificar conexión de red
docker-compose exec openvas ping nmap
docker-compose exec openvas ping httpx

# Verificar URLs en appsettings.json
# Deben usar nombres de servicio:
# - http://nmap:5165
# - http://httpx:5223
```

### Permisos de Nmap
```bash
# Nmap requiere capacidades especiales
# Ya están configuradas en compose.yaml:
cap_add:
  - NET_ADMIN
  - SYS_ADMIN
```

### Ver logs de un servicio
```bash
docker-compose logs -f --tail=100 nmap
docker-compose logs -f --tail=100 openvas
```

## Volúmenes

### PostgreSQL
```yaml
postgres_data:
  driver: local
```

Ubicación en host: Docker gestiona automáticamente

Para ver ubicación exacta:
```bash
docker volume inspect scanning_postgres_data
```

## Networks

Todos los servicios están en la red `scanning_network` (bridge):

```bash
# Ver red
docker network ls | grep scanning
docker network inspect back_scanning_network
```

## Recursos Recomendados

| Servicio | CPU | RAM | Disco |
|----------|-----|-----|-------|
| Backend | 0.5 CPU | 512MB | 100MB |
| Nmap | 1 CPU | 256MB | 50MB |
| HttpX | 0.5 CPU | 256MB | 50MB |
| OpenVas | 0.5 CPU | 512MB | 100MB |
| PostgreSQL | 0.5 CPU | 512MB | 5GB |
| **Total** | **3 CPU** | **2GB** | **5.3GB** |

## Health Checks

PostgreSQL tiene health check integrado:
```yaml
healthcheck:
  test: ["CMD-SHELL", "pg_isready -U admin"]
  interval: 10s
  timeout: 5s
  retries: 5
```

Backend espera a PostgreSQL:
```yaml
depends_on:
  postgres:
    condition: service_healthy
```

## Actualizar Código

```bash
# 1. Cambiar código localmente
# 2. Rebuild y restart

docker-compose up -d --build nmap      # Rebuild Nmap
docker-compose up -d --build httpx     # Rebuild HttpX
docker-compose up -d --build openvas   # Rebuild OpenVas
docker-compose up -d --build backend   # Rebuild Backend
```

## Backup PostgreSQL

```bash
# Backup
docker-compose exec postgres pg_dump -U admin scanning_db > backup.sql

# Restore
cat backup.sql | docker-compose exec -T postgres psql -U admin scanning_db
```

## Ambiente Production

Para producción, considerar:

1. **Usar imágenes pre-construidas** en Docker Hub
2. **Variables de entorno** en .env file
3. **Secrets** para credenciales
4. **Healthchecks** en todos los servicios
5. **Logging centralizado** (ELK, Graylog)
6. **Monitoreo** (Prometheus, Grafana)
7. **Backups automáticos** de PostgreSQL

Ejemplo .env:
```
DB_USER=admin
DB_PASSWORD=secure_password_123
DB_NAME=scanning_db
OPENVAS_URL=http://openvas-backend:9392
NMAP_TIMEOUT=600
```

## Referencias

- [Docker Compose Documentation](https://docs.docker.com/compose/)
- [Docker Best Practices](https://docs.docker.com/develop/develop-images/dockerfile_best-practices/)
- [Nmap Official](https://nmap.org/)
- [HttpX Project](https://github.com/projectdiscovery/httpx)
- [PostgreSQL Docker](https://hub.docker.com/_/postgres)

