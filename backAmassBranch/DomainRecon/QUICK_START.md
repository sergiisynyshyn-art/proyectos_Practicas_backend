# 🚀 DOMAINRECON - QUICK START

## ⚡ En 5 Minutos

### 1️⃣ Configurar API Key (2 min)
```json
// DomainRecon/appsettings.json
{
  "SecurityTrails": {
    "ApiKey": "YOUR_API_KEY_HERE"
  }
}
```

### 2️⃣ Compilar (1 min)
```powershell
cd DomainRecon
dotnet build
```

### 3️⃣ Ejecutar (1 min)
```powershell
dotnet run
```

### 4️⃣ Probar (1 min)
```bash
curl "http://localhost:5230/api/recon/full?ipAddress=1.1.1.1"
```

---

## 🎯 Endpoints Rápidos

| Endpoint | Uso |
|----------|-----|
| `GET /api/recon/full?ipAddress=IP` | IP → Dominios → Subdominios |
| `GET /api/recon/reverse-ip?ipAddress=IP` | IP → Dominios |
| `GET /api/recon/enum-subdomains?domain=DOMAIN` | Dominio → Subdominios |
| `GET /api/recon/health` | Health check |

---

## 🔧 Requisitos

- ✅ Amass instalado (`where amass`)
- ✅ SecurityTrails API Key
- ✅ .NET 10 SDK

---

## 📊 Respuesta Ejemplo

```json
{
  "ipAddress": "1.1.1.1",
  "domainsWithSubdomains": [
    {
      "domain": "cloudflare.com",
      "subdomains": ["mail.cloudflare.com", "api.cloudflare.com"],
      "subdomainCount": 2
    }
  ],
  "totalDomains": 1,
  "totalSubdomains": 2,
  "scannedAt": "2026-03-16T16:00:00Z"
}
```

---

## 📚 Documentación

- `README.md` - Guía completa
- `TECH_DOCS.md` - Documentación técnica
- `ENTREGA.md` - Instrucciones de entrega
- `DomainRecon.http` - Ejemplos REST

---

## ✅ Status

🟢 **LISTO PARA USAR**

Compilación: ✅ Exitosa
Proyecto: ✅ Agregado a BackEnd.sln
Documentación: ✅ Completa
Endpoints: ✅ 5 funcionales

