# 📊 Diagrama del Flujo - DNSX Fix

## Antes (Problema)
```
┌─────────────────────────────────────────────────────────────────┐
│                         BackEnd                                  │
│                                                                   │
│  1. Lee appsettings.Development.json                            │
│     └─> "DnsX" : null/undefined (FALTABA CONFIGURACIÓN)  ❌     │
│                                                                   │
│  2. Intenta llamar a DNSX                                       │
│     └─> URL: null                                               │
│     └─> HttpClient.PostAsync(null) ❌ EXCEPCIÓN              │
│                                                                   │
│  3. Catch atrapa la excepción                                   │
│     └─> _logger.LogWarning(...) ⚠️                              │
│     └─> Continúa con OpenVAS (DNSX IGNORADO)                   │
│                                                                   │
│  4. Scan completado pero sin datos de DNSX                      │
│     └─> Los registros DNS no están disponibles ❌              │
└─────────────────────────────────────────────────────────────────┘

RESULTADO: DNSX se saltaba silenciosamente
```

## Después (Solución)
```
┌─────────────────────────────────────────────────────────────────┐
│                         BackEnd                                  │
│                                                                   │
│  1. Lee appsettings.Development.json                            │
│     └─> "DnsX" : "http://localhost:5210"  ✅                   │
│                                                                   │
│  2. Intenta llamar a DNSX                                       │
│     └─> URL: http://localhost:5210                              │
│     └─> HttpClient.PostAsync($"{DnsxUrl}/api/dns/batch")  ✅  │
│                                                                   │
│  3. DNSX procesa las IPs                                         │
│     ┌─────────────────────────────────────┐                     │
│     │         DnsX (localhost:5210)        │                     │
│     │                                      │                     │
│     │  GET  /api/dns/health ─────────┐   │                     │
│     │  POST /api/dns/batch  ◄─────┐  │   │                     │
│     │  GET  /api/dns/ptr/{ip}      │  │   │                     │
│     └──────────────────────────────┼──────┘                     │
│                                    │                             │
│  4. Respuesta con resultados       │                             │
│     └─> DnsxBatchResultDto  ✅    │                             │
│     └─> { Results: [...] }         │                             │
│     └─> Registros DNS disponibles  │                             │
│                                                                   │
│  5. Si hay error:                                               │
│     └─> Logging completo con stack trace  ✅                    │
│     └─> Fácil debugging                                         │
│                                                                   │
│  6. Scan completado con datos de DNSX                           │
│     └─> Registros DNS incluidos  ✅                            │
└─────────────────────────────────────────────────────────────────┘

RESULTADO: DNSX funciona correctamente
```

---

## Flujo de Configuración

```
appsettings.json (Producción)
│
├─ "DnsX": "http://localhost:5210"  ✓ Configurado
│
└─> En Development:
    │
    appsettings.Development.json (Desarrollo)
    │
    ├─ "ServiceUrls": {
    │  ├─ "Subfinder": "http://65.21.193.31:5300"
    │  ├─ "Nmap": "http://65.21.193.31:5165"
    │  ├─ "Httpx": "http://65.21.193.31:5223"
    │  ├─ "DnsX": "http://localhost:5210"  ✅ AHORA EXISTE
    │  └─ "OpenVas": "http://65.21.193.31:5120"
    │  }
    │
    └─> ScanOrchestratorService.DnsxUrl
       = configuration["ServiceUrls:DnsX"]
       = "http://localhost:5210"  ✅ Correctamente configurado
```

---

## Flujo de Requests

```
CLIENTE
  │
  ├─ POST /api/dns/test-dnsx
  │  ├─ Body: ["8.8.8.8", "1.1.1.1"]
  │  └─> Respuesta: { success: true, resultsCount: 2, results: [...] }
  │
  └─ [SCAN COMPLETO]
     │
     ├─ Fase 1-3: Subfinder, Nmap, HttpX (en servidores remotos)
     │
     ├─ Fase 4: DNSX (localhost:5210)
     │  ├─ Log: "[Orchestrator] Llamando a DNSX (http://localhost:5210) para X IP(s)"
     │  ├─ POST http://localhost:5210/api/dns/batch
     │  ├─ { ips: ["8.8.8.8", "1.1.1.1", ...] }
     │  │
     │  └─> DnsX responde:
     │      {
     │        "results": [
     │          {
     │            "ip": "8.8.8.8",
     │            "ptrRecord": "dns.google",
     │            "success": true,
     │            "timestamp": "2026-03-23T..."
     │          },
     │          ...
     │        ],
     │        "successCount": 2,
     │        "failureCount": 0,
     │        "executionTimeSeconds": 1.23,
     │        "executedAt": "2026-03-23T..."
     │      }
     │
     ├─ Log: "[Orchestrator] DNSX completado: 2 registros resueltos"
     │
     ├─ Fase 5: OpenVAS (servidor remoto)
     │
     └─ Scan completado con TODOS los datos

RESULTADO: Los resultados de DNSX se guardan y están disponibles
```

---

## Estados de Error Posibles

```
┌─────────────────────────────────────────────────────────────┐
│ Si DnsX NO está corriendo                                   │
├─────────────────────────────────────────────────────────────┤
│ Síntoma: Connection refused (tcp:5210)                     │
│ Log: "[Orchestrator] Error llamando a DNSX en http://..." │
│ Solución: cd DnsX; dotnet run --configuration Development │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│ Si resolvers.txt no existe                                 │
├─────────────────────────────────────────────────────────────┤
│ Síntoma: FileNotFound en DnsX                              │
│ Log: "Error inicializando resolvers..." (en DnsX)          │
│ Solución: Copia resolvers.txt a C:\Users\...             │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│ Si appsettings.Development.json NO tiene DnsX             │
├─────────────────────────────────────────────────────────────┤
│ Síntoma: NULL reference exception                          │
│ Log: "URL cannot be null" (cuando post a null)             │
│ Solución: Agregar "DnsX": "http://localhost:5210"         │
└─────────────────────────────────────────────────────────────┘
```

---

## Testing Visual

```
Terminal 1 (DnsX):
│
├─ 🚀 [DnsXLauncher] Iniciando servicio de lanzamiento de DnsX...
├─ 📁 [DnsXLauncher] Ruta DnsX: C:\Users\...\DnsX
├─ 🟢 [DnsXLauncher] Proceso DnsX iniciado (PID: 12345)
├─ ⏳ [DnsXLauncher] Esperando a que DnsX esté listo...
├─ 🔵 [DnsX] Listening on http://localhost:5210
└─ ✅ [DnsXLauncher] DnsX está listo


Terminal 2 (BackEnd):
│
├─ 🚀 [DnsXLauncher] DnsX está listo en http://localhost:5210
├─ [Fase 4] DNSX: 5 IPs para resolver registros DNS
├─ [Orchestrator] Llamando a DNSX (http://localhost:5210) para 5 IP(s)
└─ [Orchestrator] DNSX completado: 5 registros resueltos


Terminal 3 (Test):
│
├─ curl -X POST http://localhost:5000/api/dns/test-dnsx ...
└─ { "success": true, "message": "Conexión a DNSX verificada...", ... }
```

---

## Summary

| Antes | Después |
|-------|---------|
| 🔴 DNSX se saltaba | 🟢 DNSX funciona |
| 🔴 Sin logs útiles | 🟢 Logs con URL y stack trace |
| 🔴 Difícil de debuggear | 🟢 Fácil de debuggear |
| 🔴 Sin endpoint de test | 🟢 Endpoint de test disponible |
| 🔴 Excepción silenciosa | 🟢 Error visible en logs |

