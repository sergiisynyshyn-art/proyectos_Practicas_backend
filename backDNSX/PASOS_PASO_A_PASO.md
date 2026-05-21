# 🎯 PASOS PASO A PASO - Implementación de la Solución

## 📋 Estado Actual
Todos los cambios **ya están implementados**. Solo necesitas verificar que funcionan.

---

## ✅ PASO 1: Verifica que la configuración está correcta

### Abre el archivo:
```
BackEnd/appsettings.Development.json
```

### Busca la sección `ServiceUrls` y verifica:
```json
"ServiceUrls": {
  "Subfinder": "http://65.21.193.31:5300",
  "Nmap": "http://65.21.193.31:5165",
  "Httpx": "http://65.21.193.31:5223",
  "DnsX": "http://localhost:5210",  ← DEBE ESTAR AQUÍ
  "OpenVas": "http://65.21.193.31:5120"
}
```

**Resultado esperado:** ✅ La línea `"DnsX": "http://localhost:5210"` está presente

---

## ✅ PASO 2: Inicia DnsX

### Abre una terminal PowerShell:
```powershell
# Navega a la carpeta de DnsX
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX

# Inicia DnsX
dotnet run --configuration Development
```

### Qué deberías ver:
```
info: DnsX.Services.DnsxResolver[0]
      🚀 DNSX iniciado con X resolvers
      
info: DnsXLauncherService[0]
      ✅ [DnsXLauncher] DnsX está listo en http://localhost:5210
      
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://localhost:5210
```

**Resultado esperado:** ✅ DnsX está escuchando en el puerto 5210

---

## ✅ PASO 3: Verifica que DnsX responde

### Abre otra terminal PowerShell:
```powershell
# Prueba el health check
curl http://localhost:5210/api/dns/health

# O si tienes curl:
Invoke-WebRequest -Uri "http://localhost:5210/api/dns/health" -Method Get
```

### Qué deberías ver:
```json
{
  "status": "healthy",
  "message": "Servicio DNS funcionando correctamente",
  "dnsxAvailable": true,
  "timestamp": "2026-03-23T..."
}
```

**Resultado esperado:** ✅ DnsX responde correctamente

---

## ✅ PASO 4: Inicia BackEnd

### En una tercera terminal PowerShell:
```powershell
# Navega a la carpeta de BackEnd
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd

# Inicia BackEnd
dotnet run --configuration Development
```

### Qué deberías ver en los logs:
```
info: BackEnd.Services.DnsXLauncherService[0]
      🚀 [DnsXLauncher] Iniciando servicio de lanzamiento de DnsX...
      
info: BackEnd.Services.DnsXLauncherService[0]
      ✅ [DnsXLauncher] DnsX está listo en http://localhost:5210

info: Microsoft.Hosting.Lifetime[14]
      Application started. Press Ctrl+C to shut down.
      
info: Microsoft.Hosting.Lifetime[15]
      Hosting environment: Development
```

**Resultado esperado:** ✅ BackEnd inicia correctamente y detecta DnsX

---

## ✅ PASO 5: Prueba el endpoint de test

### En una cuarta terminal PowerShell:
```powershell
# Prueba el endpoint de test DNSX
curl -X POST http://localhost:5000/api/dns/test-dnsx `
  -H "Content-Type: application/json" `
  -d '["8.8.8.8", "1.1.1.1"]'

# O con Invoke-WebRequest:
$body = '["8.8.8.8", "1.1.1.1"]' | ConvertFrom-Json
Invoke-WebRequest -Uri "http://localhost:5000/api/dns/test-dnsx" `
  -Method Post `
  -ContentType "application/json" `
  -Body ($body | ConvertTo-Json)
```

### Qué deberías ver:
```json
{
  "success": true,
  "message": "Conexión a DNSX verificada exitosamente",
  "resultsCount": 2,
  "results": [
    {
      "ip": "8.8.8.8",
      "ptrRecord": "dns.google",
      "success": true,
      "timestamp": "2026-03-23T..."
    },
    {
      "ip": "1.1.1.1",
      "ptrRecord": "one.one.one.one",
      "success": true,
      "timestamp": "2026-03-23T..."
    }
  ]
}
```

**Resultado esperado:** ✅ El endpoint responde correctamente

### En los logs de BackEnd verás:
```
info: BackEnd.Controllers.DnsController[0]
      [DNS Test] Probando DNSX con 2 IP(s): 8.8.8.8, 1.1.1.1
      
info: BackEnd.Services.ScanOrchestratorService[0]
      [Orchestrator] Llamando a DNSX (http://localhost:5210) para 2 IP(s)
      
info: BackEnd.Services.ScanOrchestratorService[0]
      [Orchestrator] DNSX completado: 2 registros resueltos
      
info: BackEnd.Controllers.DnsController[0]
      [DNS Test] DNSX respondió exitosamente: 2 resultados
```

**Resultado esperado:** ✅ Los logs muestran que DNSX está funcionando

---

## ✅ PASO 6: Ejecuta un scan completo

### A través de la UI o API, ejecuta un nuevo scan:
```
POST /api/scans/create-and-run
Body: {
  "domainOrIp": "example.com",
  "includeNmap": true,
  "includeHttpx": true,
  "includeOpenVas": true,
  ...
}
```

### Qué deberías ver en los logs:
```
[Fase 4] DNSX: X IPs para resolver registros DNS
[Orchestrator] Llamando a DNSX (http://localhost:5210) para X IP(s)
[Orchestrator] DNSX completado: X registros resueltos
[Fase 4] DNSX completado: X registros resueltos
```

**Resultado esperado:** ✅ DNSX se ejecuta como parte del scan

---

## 🔍 Si Algo Falla

### Error: "Connection refused (tcp:5210)"

**Problema:** DnsX no está corriendo
**Solución:**
```powershell
cd DnsX
dotnet run --configuration Development
```

### Error: "Unable to connect to http://localhost:5210"

**Problema:** El puerto no está escuchando
**Solución:**
```powershell
# Verifica que el puerto 5210 está escuchando
netstat -an | findstr 5210

# Si no aparece nada, reinicia DnsX
```

### Error: "FileNotFound resolvers.txt"

**Problema:** El archivo resolvers.txt no existe
**Solución:**
```powershell
# Verifica que existe el archivo
cat C:\Users\serhii.synyshyn\resolvers.txt

# Si no existe, cópialo de algún lugar o créalo con contenido válido
```

### Error: "DnsX falló: Value cannot be null"

**Problema:** La configuración todavía no está correcta
**Solución:**
```powershell
# Verifica el contenido de appsettings.Development.json
cat BackEnd\appsettings.Development.json | findstr /C:"DnsX"

# Deberías ver:
# "DnsX": "http://localhost:5210"
```

---

## 📊 Monitoreo en Tiempo Real

Para seguir el proceso en tiempo real:

### Terminal 1 - DnsX:
```
Mira que las IPs se están resolviendo
🔵 [DnsX] Resolviendo IP: 8.8.8.8
🔵 [DnsX] PTR Record encontrado: dns.google
```

### Terminal 2 - BackEnd:
```
Mira los logs de DNSX
[Orchestrator] Llamando a DNSX (http://localhost:5210) para X IP(s)
[Orchestrator] DNSX completado: X registros resueltos
```

### Terminal 3 - Testing:
```
Mira la respuesta del endpoint
{
  "success": true,
  "resultsCount": X,
  "results": [...]
}
```

---

## ✅ Checklist de Verificación Final

- [ ] DnsX inicia correctamente
- [ ] DnsX responde a /api/dns/health
- [ ] BackEnd detecta DnsX en los logs
- [ ] El endpoint /api/dns/test-dnsx funciona
- [ ] Los logs muestran las URLs correctas
- [ ] Un scan completo incluye datos de DNSX
- [ ] No hay errores "Value cannot be null"

**Si todos están ✓, el problema está completamente solucionado.**

---

## 🎓 Siguientes Pasos

1. **Ejecuta varios scans** para asegurar que funciona consistentemente
2. **Revisa los datos de DNSX** en los resultados del scan
3. **Verifica los registros DNS** en la base de datos
4. Si todo funciona, **elimina los documentos temporales** (DNSX_DEBUG_GUIDE.md, etc.)

---

## 📞 Si Necesitas Ayuda

1. Ejecuta el script de verificación:
   ```powershell
   .\verify-dnsx.ps1
   ```

2. Revisa los logs completos:
   - Terminal de DnsX: Errores de resolución DNS
   - Terminal de BackEnd: Errores de conexión

3. Verifica la documentación:
   - DNSX_QUICK_FIX.md - Guía rápida
   - DNSX_DEBUG_GUIDE.md - Guía completa
   - FLUJO_DNSX_VISUAL.md - Diagramas

---

**Sigue estos pasos y el problema estará solucionado. ✅**

