# 🚀 START HERE - backDNSX

## ¿Qué es backDNSX?

**backDNSX** es un sistema integrado de **reconocimiento y análisis de seguridad** que descubre, mapea y valida infraestructura de red.

### Flujo en 30 segundos:
```
Dominio → Descubre subdominios → Escanea puertos → Detecta tech → Resuelve DNS → Encuentra CVEs
```

---

## ⚡ Verificación Rápida (2 minutos)

### Requisitos mínimos
- ✅ .NET 6+
- ✅ Docker (para servicios)
- ✅ dnsx instalado (para resolución DNS)
- ✅ Git

### Test rápido
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX

# Compilar
dotnet build BackEnd/BackEnd.csproj

# Verificar estructura
ls BackEnd/Models/DnsEnumeration.cs
ls DnsX/Services/DnsxResolver.cs
```

Si todo compila ✅, estás listo.

---

## 📦 Estructura Principal

```
backDNSX/
├── BackEnd/                    ← API REST Principal
│   ├── Controllers/
│   │   ├── ScansController.cs  ← Gestión de escaneos
│   │   ├── DnsController.cs    ← API DNS
│   │   └── ...
│   ├── Services/
│   │   ├── ScanOrchestratorService.cs    ← Orquesta flujo
│   │   ├── ScanQueueProcessor.cs         ← Procesa cola
│   │   └── ...
│   └── Models/
│       ├── Scan.cs
│       ├── DnsEnumeration.cs   ← Resultados DNS
│       └── ...
│
├── DnsX/                       ← Microservicio DNS PTR
│   ├── Services/
│   │   └── DnsxResolver.cs     ⭐ Resuelve IPs → Dominios
│   ├── Controllers/
│   │   └── DnsController.cs    ← GET /api/dns/ptr/{ip}
│   └── resolvers.txt           ← Servidores DNS
│
├── subfinder/                  ← Descubrimiento de subdominios
├── Nmap/                       ← Escaneo de puertos
├── HttpXApi/                   ← Detección de tech web
├── OpenVas/                    ← Análisis de vulns
│
└── doc/                        ← 📍 TÚ ESTÁS AQUÍ
```

---

## 🎯 Componentes Clave

### 1️⃣ **BackEnd** (API Principal)
- 📍 Puerto: 5000
- 🔌 Maneja: Usuarios, scans, resultados
- 🛠️ Stack: C#, .NET, EF Core, PostgreSQL

### 2️⃣ **DnsX** (Resolución DNS) ⭐
- 📍 Puerto: 5210
- 🔌 Resuelve: IP → Dominio (PTR records)
- 🛠️ Usa: dnsx CLI
- **Modelo**: `DnsEnumeration`

### 3️⃣ **Servicios Auxiliares**
- **Subfinder**: Descubre subdominios
- **Nmap**: Escanea puertos
- **HttpX**: Detecta tecnologías
- **OpenVAS**: Busca vulnerabilidades

---

## 💾 Base de Datos

### Tabla: `DnsEnumerations`
```csharp
public class DnsEnumeration
{
    public Guid Id { get; set; }
    public Guid IdEjecucion { get; set; }
    public Guid IdTargets { get; set; }
    public string Ip { get; set; }              // ← IP a resolver
    public string? Dominio { get; set; }        // ← Resultado PTR
    public string TipoDns { get; set; }         // ← "PTR"
    public DateTime FechaResolucion { get; set; }
    public bool Exitoso { get; set; }
    public string? Mensaje { get; set; }
}
```

---

## 🔄 Flujo de Escaneo (Conceptual)

```
POST /api/scans/usuario/{id}/crear-y-ejecutar
  ├─ Crea SCAN (estado: en_cola)
  ├─ Crea TARGETUSUARIOS (Host/IP/Discovery flag)
  ├─ Crea ESCANEOPENDIENTE (entra en cola)
  └─ Devuelve ScanId
       ↓
[ScanQueueProcessor corre cada 10s]
  ├─ FASE 1: SUBFINDER   → Descubre subdominios/IPs
  ├─ FASE 2: NMAP        → Escanea puertos
  ├─ FASE 3: HTTPX       → Detecta tecnologías
  ├─ FASE 4: DNSX ⭐    → Resuelve DNS (IP → Dominio)
  ├─ FASE 5: OPENVAS     → Busca vulnerabilidades
  └─ FASE 6: GUARDAR BD  → Persiste resultados
       ↓
GET /api/scans/{id}
  └─ Usuario ve todos los resultados
```

---

## 🧪 Test Básico

### Test 1: Compilar
```bash
cd BackEnd
dotnet build
```

### Test 2: Verificar modelos
```bash
cd BackEnd
dotnet ef dbcontext info  # Si tienes BD configurada
```

### Test 3: Test DnsX
```bash
cd DnsX
dotnet run -- --help  # O según configuración
```

---

## 📚 Próximos Pasos

1. **Instalación completa**: [`GUIAS/01_Installation.md`](01_Installation.md)
2. **Entender arquitectura**: [`TECNICA/00_Architecture.md`](../TECNICA/00_Architecture.md)
3. **Ver flujo de escaneo**: [`GUIAS/04_Scan_Flow.md`](04_Scan_Flow.md)
4. **Configurar**: [`REFERENCIAS/Configuration.md`](../REFERENCIAS/Configuration.md)

---

## 🆘 Primeros Problemas

**P: No compila DnsX**
```
→ Verifica que tienes .NET 6+ instalado
  dotnet --version
```

**P: No encuentra dnsx.exe**
```
→ Instala dnsx: go install -v github.com/projectdiscovery/dnsx/cmd/dnsx@latest
```

**P: Puerto 5000 ya en uso**
```
→ Cambia en appsettings.json: "urls": "http://localhost:5001"
```

Ver más: [`REFERENCIAS/Troubleshooting.md`](../REFERENCIAS/Troubleshooting.md)

---

✅ **¿Verificado todo?** → Continúa con [`GUIAS/01_Installation.md`](01_Installation.md)

