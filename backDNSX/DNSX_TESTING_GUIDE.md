# 🧪 GUÍA RÁPIDA DE TESTING - DNSX INTEGRATION

## 📋 Checklist Pre-Test

- [ ] Backend compilado sin errores
- [ ] Database migrado (nueva columna `resultado_dnsx`)
- [ ] appsettings.json con URL DnsX correcta
- [ ] DnsX microservicio disponible en puerto 5400
- [ ] Frontend con campo `resultado_dnsx` en modelos

---

## ✅ TEST 1: Verificar Compilación

```bash
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd
dotnet build -c Release 2>&1 | Select-String -Pattern "error" | Select-Object -First 5
```

**Resultado esperado:** No debe haber líneas con "error"

---

## ✅ TEST 2: Verificar Migración BD

```bash
# Conectarse a PostgreSQL
psql -U practicas -d jorge -h 10.30.0.2 -p 5434

# Verificar columna
SELECT column_name FROM information_schema.columns 
WHERE table_name = 'escaneos_pendiente' 
AND column_name = 'resultado_dnsx';
```

**Resultado esperado:**
```
 column_name  
──────────────
 resultado_dnsx
```

---

## ✅ TEST 3: Iniciar Backend

```bash
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd
dotnet run --project BackEnd.csproj
```

**Resultado esperado:**
```
═══ ScanQueueProcessor iniciado ═══
Listening on http://localhost:5100
```

---

## ✅ TEST 4: Verificar ScanOrchestratorService

Llamar a endpoint de prueba:

```bash
POST http://localhost:5100/api/dnsx/test
Content-Type: application/json

{
  "domains": ["example.com", "google.com"]
}
```

**Resultado esperado:**
```json
{
  "results": [
    {
      "domain": "example.com",
      "records": [
        {
          "type": "A",
          "value": "93.184.216.34",
          "ttl": 3600
        }
      ],
      "success": true
    }
  ],
  "executedAt": "2026-03-19T12:00:00Z",
  "executionTimeSeconds": 1.23
}
```

---

## ✅ TEST 5: Crear Escaneo Completo

### Vía UI Frontend
1. Navegar a "Nuevo Escaneo"
2. Agregar target: `google.com`
3. Habilitar "Discovery"
4. Iniciar escaneo

### Vía API REST
```bash
POST http://localhost:5100/api/scans
Content-Type: application/json

{
  "nombre": "Test DNSX",
  "descripcion": "Testing DNSX integration",
  "targets": [
    {
      "host": "google.com",
      "discovery": true
    }
  ]
}
```

---

## ✅ TEST 6: Monitorear Progreso

```bash
GET http://localhost:5100/api/escaneos-pendientes/{scanId}
```

**Fases esperadas en orden:**
1. `subfinder` → 15% ✅
2. `dnsx` → 30% ✅ (NUEVA)
3. `nmap` → 45% ✅
4. `httpx` → 65% ✅
5. `openvas` → 85% ✅
6. `guardando_resultados` → 95% ✅
7. `completado` → 100% ✅

---

## ✅ TEST 7: Verificar Datos en BD

```bash
# Conectarse a PostgreSQL
psql -U practicas -d jorge -h 10.30.0.2 -p 5434

# Ver resultado_dnsx del último escaneo
SELECT 
    id, 
    estado, 
    fase_actual,
    resultado_dnsx
FROM escaneos_pendiente 
ORDER BY fecha_creacion DESC 
LIMIT 1;
```

**Resultado esperado:**
```
                  id                  | estado    | fase_actual | resultado_dnsx
──────────────────────────────────────┼───────────┼─────────────┼───────────────────
 a1b2c3d4-e5f6-7890-abcd-ef1234567890 | completado| NULL        | {"results": [...]}
```

---

## ✅ TEST 8: Verificar Datos en Frontend

En `scan-detail.component.ts`:
```typescript
console.log('resultado_dnsx:', this.scanDetail.resultado_dnsx);
```

**Resultado esperado:** JSON con registros DNS

---

## 🔍 LOGS A MONITOREAR

### En Backend (Console)
```
[Fase 1] Subfinder: 3 dominios para descubrir
[Fase 2] DnsX: 3 dominios para enumeración DNS
[Fase 2] DnsX completado: 5 resultados de DNS
[Fase 3] Nmap: 10 targets para escanear
```

### Si DnsX falla (esperado, no crítico)
```
[Fase 2] DnsX falló (no crítico): Connection refused
[Fase 2] DnsX omitido: no hay dominios para enumeración
```

---

## ⚠️ TROUBLESHOOTING

### Error: "resultados_dnsx column not found"
```
SOLUCIÓN: Ejecutar migraciones
dotnet ef database update
```

### Error: "Cannot connect to DnsX service"
```
SOLUCIÓN: Verificar puerto 5400
netstat -ano | findstr :5400
```

### Error: "DnsX respondió 404"
```
SOLUCIÓN: Verificar endpoint en appsettings.json
"ServiceUrls": { "Dnsx": "http://65.21.193.31:5400" }
```

### Error: "Timeout in DnsX call"
```
SOLUCIÓN: Aumentar timeout en ScanOrchestratorService
_httpClient.Timeout = TimeSpan.FromMinutes(5);
```

---

## 📊 CASOS DE PRUEBA

### TC-1: Escaneo exitoso con DNSX
- **Entrada:** Domain con Discovery=true
- **Esperado:** resultado_dnsx con registros DNS
- **Validar:** Tabla `escaneos_pendiente` contiene datos

### TC-2: DNSX falla (servicio no disponible)
- **Entrada:** Detener servicio DnsX
- **Esperado:** Fase continúa, resultado_dnsx vacío
- **Validar:** Escaneo completa sin errores

### TC-3: Múltiples dominios
- **Entrada:** 5 dominios en escaneo
- **Esperado:** DnsX procesa todos
- **Validar:** resultado_dnsx contiene 5 resultados

### TC-4: Dominio no resuelve
- **Entrada:** Dominio inválido/no existente
- **Esperado:** DnsX retorna error específico
- **Validar:** "success": false en resultado

### TC-5: IP sin DNS (no aplica a DNSX)
- **Entrada:** Agregar IP directamente
- **Esperado:** DNSX se omite (solo dominios)
- **Validar:** fase_actual salta de subfinder a nmap

---

## 🎯 CRITERIO DE ACEPTACIÓN

✅ PASS si:
- [ ] Backend compila sin errores
- [ ] Columna `resultado_dnsx` existe en BD
- [ ] Fase DNSX ejecuta en orden correcto
- [ ] Datos se almacenan en BD correctamente
- [ ] Frontend recibe `resultado_dnsx` completo
- [ ] Fallo de DNSX no rompe pipeline
- [ ] Progreso se actualiza correctamente (30%)

❌ FAIL si:
- [ ] Error de compilación
- [ ] Columna BD falta
- [ ] DNSX no se ejecuta
- [ ] Datos no se guardan
- [ ] Fase anterior/siguiente no funciona

---

## 📞 CONTACTO

Si encuentras problemas:
1. Revisar logs del backend
2. Verificar conexión a DnsX
3. Confirmar migración de BD
4. Consultar appsettings.json

---

*Guía de Testing - DNSX Integration*  
*Fecha: 2026-03-19*  
*Estado: Listo para Testing*

