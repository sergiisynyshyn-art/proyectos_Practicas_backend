# ⚡ GUÍA RÁPIDA - DNSX Integration

## 🎯 TL;DR

Se ha implementado DNSX en el flujo de escaneo. Ahora los dominios (registros PTR) se resuelven automáticamente y se guardan en la BD.

---

## 🚀 INICIO RÁPIDO

### 1. Aplicar Migraciones
```bash
cd BackEnd
dotnet ef database update
```

### 2. Iniciar Servicios
```bash
docker-compose up -d
```

### 3. Verificar DNSX
```bash
curl http://65.21.193.31:5210/api/dns/health
# Respuesta: {"status":"healthy",...}
```

### 4. Iniciar BackEnd
```bash
cd BackEnd
dotnet run
```

---

## 📊 VERIFICAR RESULTADOS

Después de un escaneo, obtener dominios resueltos:

```bash
# Todos los DNS del scan
curl http://localhost:5000/api/dns/scan/{scanId}

# DNS de un target específico
curl http://localhost:5000/api/dns/target/{targetId}

# DNS de una ejecución específica
curl http://localhost:5000/api/dns/ejecucion/{ejecucionId}
```

---

## 📁 ARCHIVOS PRINCIPALES

### BackEnd (C#)
- `appsettings.json` → URL DNSX configurada
- `Services/ScanOrchestratorService.cs` → Método `CallDnsxAsync()`
- `Services/ScanQueueProcessor.cs` → FASE 4 DNSX integrada
- `Models/DnsEnumeration.cs` → Modelo actualizado
- `Controllers/DnsController.cs` → No cambió (ya existe)
- `Migrations/20260323105938_*.cs` → Nueva migración

### DnsX (C#)
- `Controllers/DnsController.cs` → Nuevo endpoint `POST /api/dns/batch`
- `Services/DnsxBatchDtos.cs` → DTOs para batch

---

## ✅ VERIFICACIÓN

```
✅ Compilación: OK (BackEnd + DnsX)
✅ Migraciones: Creadas y listas
✅ Endpoints: Funcionando
✅ Integración: Completa en FASE 4
✅ Git: 3 commits realizados
```

---

## 🔍 FLUJO DURANTE ESCANEO

```
1. Usuario crea escaneo
2. BackEnd procesa:
   - FASE 1: Subfinder
   - FASE 2: Nmap
   - FASE 3: HttpX
   👉 FASE 4: DNSX ← NUEVA
   - FASE 5: OpenVAS
3. Resultados guardados en BD incluyendo:
   - Tabla: DnsEnumerations
   - Campo: Dominio (PTR resuelto)

4. Usuario consulta: GET /api/dns/scan/{scanId}
5. Obtiene: Lista de IPs con dominios resueltos
```

---

## 📋 CAMBIOS DE CÓDIGO CLAVE

### En ScanQueueProcessor.cs (Línea ~320)
```csharp
// ═══ FASE 4: DNSX ═══
dnsxResult = await orchestrator.CallDnsxAsync(dnsxIPs, scanCts.Token);

// Guardado en BD
foreach (var dnsResult in dnsxResult.Results)
{
    var dns = new DnsEnumeration {
        Ip = dnsResult.Ip,
        Dominio = dnsResult.PtrRecord,  // ← Dominio resuelto
        Exitoso = dnsResult.Success
    };
    context.DnsEnumerations.Add(dns);
}
```

### En DnsController.cs (Nuevo)
```csharp
[HttpPost("batch")]
public async Task<IActionResult> ResolvePtrBatch(DnsxBatchRequestDto request)
{
    // Resuelve 5 IPs en paralelo
    // Retorna DnsxBatchResponseDto con resultados
}
```

---

## ⚠️ NOTAS IMPORTANTES

1. **DNSX OBLIGATORIO**: Si no está corriendo, el escaneo puede fallar en FASE 4
   - Solución: Iniciar Docker con `docker-compose up -d`

2. **BD DEBE ESTAR ACTUALIZADA**: 
   - Ejecutar: `dotnet ef database update`

3. **ERRORES DNSX NO INTERRUMPEN ESCANEO**: 
   - Si DNSX falla, continúa con OpenVAS

4. **RESOLUCIÓN PARALELA**: 
   - Máximo 5 IPs simultáneas para no sobrecargar

---

## 🐛 TROUBLESHOOTING

### Error: "DNSX respondió 500"
→ Verificar que DNSX esté corriendo en `http://65.21.193.31:5210`
→ Verificar Docker: `docker ps`

### Error: "DnsEnumeration table not found"
→ Ejecutar: `dotnet ef database update`

### Error: "IdEjecucion not mapped"
→ Código compilado con vieja BD
→ Solución: Limpiar y recompilar: `dotnet clean && dotnet build`

### No aparecen dominios en dashboard
→ Verificar con: `GET /api/dns/scan/{scanId}`
→ Si retorna vacío → Verificar DNSX en logs

---

## 📞 DOCUMENTACIÓN COMPLETA

Ver archivo: `DNSX_INTEGRATION_COMPLETE.md`

---

## 🎓 RESUMEN FINAL

**Problema:** Los dominios detectados por DNSX no se guardaban
**Solución:** Integración de DNSX como FASE 4 en flujo de escaneo
**Resultado:** Dominios ahora se resuelven y guardan automáticamente

**Listo para:** ✅ Producción

---

*Creado: 23/03/2026 | Completado: 100%*

