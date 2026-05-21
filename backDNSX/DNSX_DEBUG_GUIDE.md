# 🔍 Guía de Debug - Problema de DNSX Se Saltando

## 📋 Problemas Identificados y Solucionados

### 1. ✅ Configuración Faltante en appsettings.Development.json
**Problema:** El archivo `appsettings.Development.json` no tenía la configuración de DnsX, lo que causaba que BackEnd no supiera a dónde llamar.

**Solución:** Se agregó la línea faltante:
```json
"DnsX": "http://localhost:5210"
```

**Archivo Afectado:** `BackEnd/appsettings.Development.json`

### 2. ✅ Mejor Logging de Errores
**Problema:** Los errores de DNSX se estaban capturando pero solo se registraba el mensaje de error, sin el stack trace completo.

**Solución:** Se mejoró el logging en `ScanQueueProcessor.cs` (línea 303-307):
```csharp
catch (Exception ex) when (ex is not OperationCanceledException)
{
    _logger.LogError(ex, "[Fase 4] DNSX falló con excepción completa");
    _logger.LogWarning("[Fase 4] DNSX falló: {Error}", ex.Message);
    _logger.LogWarning("[Fase 4] Stack Trace: {StackTrace}", ex.StackTrace);
    scanErrors.Add($"DNSX - Error: {ex.Message}");
    // Continuar con OpenVAS incluso si DNSX falla
}
```

**Archivo Afectado:** `BackEnd/Services/ScanQueueProcessor.cs`

### 3. ✅ Logging Mejorado en ScanOrchestratorService
**Problema:** No se sabía cuál era la URL de DnsX siendo utilizada.

**Solución:** Se añadió la URL al logging:
```csharp
_logger.LogInformation("[Orchestrator] Llamando a DNSX ({Url}) para {Count} IP(s)", DnsxUrl, ips.Count);
// ...
_logger.LogError(ex, "[Orchestrator] Error llamando a DNSX en {Url}", DnsxUrl);
```

**Archivo Afectado:** `BackEnd/Services/ScanOrchestratorService.cs`

### 4. ✅ Endpoint de Test para Verificar DNSX
**Nuevo:** Se agregó un nuevo endpoint sin autenticación para probar la conexión a DNSX.

**Endpoint:** `POST /api/dns/test-dnsx`
**Body:** 
```json
["8.8.8.8", "1.1.1.1"]
```

**Respuesta Exitosa:**
```json
{
  "success": true,
  "message": "Conexión a DNSX verificada exitosamente",
  "resultsCount": 2,
  "results": { ... }
}
```

**Archivo Afectado:** `BackEnd/Controllers/DnsController.cs`

## 🔧 Pasos para Verificar

### Paso 1: Asegurar que DnsX está corriendo
```powershell
# Navega a la carpeta de DnsX
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX

# Inicia DnsX
dotnet run --configuration Development
```

Deberías ver logs como:
```
info: DnsX.Services.DnsxResolver[0]
      🚀 DNSX iniciado con X resolvers
```

### Paso 2: Verificar que DnsX responde
```powershell
# En otra terminal, prueba el health check
curl http://localhost:5210/api/dns/health
```

Deberías recibir:
```json
{
  "status": "healthy",
  "message": "Servicio DNS funcionando correctamente",
  "dnsxAvailable": true,
  "timestamp": "2026-03-23T..."
}
```

### Paso 3: Inicia BackEnd
```powershell
# Navega a la carpeta de BackEnd
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd

# Inicia BackEnd
dotnet run --configuration Development
```

### Paso 4: Prueba el nuevo endpoint de test
```powershell
# Prueba sin autenticación
curl -X POST http://localhost:5000/api/dns/test-dnsx `
  -H "Content-Type: application/json" `
  -d '["8.8.8.8", "1.1.1.1"]'
```

Deberías recibir:
```json
{
  "success": true,
  "message": "Conexión a DNSX verificada exitosamente",
  "resultsCount": 2,
  "results": { ... }
}
```

### Paso 5: Revisar los logs
Busca en los logs de BackEnd mensajes como:
```
[Orchestrator] Llamando a DNSX (http://localhost:5210) para 2 IP(s)
[Orchestrator] DNSX completado: 2 registros resueltos
```

## ⚠️ Si DNSX sigue fallando

### Verificación de conectividad
```powershell
# Verifica que el puerto 5210 está escuchando
netstat -an | findstr 5210
```

Deberías ver algo como:
```
TCP    127.0.0.1:5210       0.0.0.0:0              LISTENING
```

### Revisar el archivo resolvers.txt
```powershell
# Verifica que el archivo existe
cat C:\Users\serhii.synyshyn\resolvers.txt
```

Si no existe, copia un archivo resolvers.txt válido a esa ubicación.

### Logs detallados
Revisa los logs de DnsX para ver si hay errores específicos:
```
info: DnsX.Services.DnsxResolver[0]
      Error inicializando resolvers...
```

## 🎯 Cambios en Configuración

### appsettings.Development.json
**Antes:**
```json
"ServiceUrls": {
  "Subfinder": "http://65.21.193.31:5300",
  "Nmap": "http://65.21.193.31:5165",
  "Httpx": "http://65.21.193.31:5223",
  "OpenVas": "http://65.21.193.31:5120"
}
```

**Después:**
```json
"ServiceUrls": {
  "Subfinder": "http://65.21.193.31:5300",
  "Nmap": "http://65.21.193.31:5165",
  "Httpx": "http://65.21.193.31:5223",
  "DnsX": "http://localhost:5210",
  "OpenVas": "http://65.21.193.31:5120"
}
```

## 📊 Monitoreo en Tiempo Real

Si quieres monitorear qué está pasando en tiempo real:

1. Inicia DnsX y observa sus logs
2. Inicia BackEnd y observa sus logs
3. Ejecuta un scan desde la UI o API
4. Busca los logs de DNSX:
   ```
   [Fase 4] DNSX: X IPs para resolver registros DNS
   [Orchestrator] Llamando a DNSX (http://localhost:5210) para X IP(s)
   [Orchestrator] DNSX completado: X registros resueltos
   ```

## ✨ Conclusión

El problema principal era que **faltaba la configuración de DnsX en appsettings.Development.json**. Esto causaba que BackEnd intentara llamar a una URL `null` o `undefined`, lo que resultaba en una excepción que se atrapaba silenciosamente.

Con estos cambios:
1. ✅ DnsX está correctamente configurado
2. ✅ Los errores se registran completamente (con stack trace)
3. ✅ Puedes probar la conexión a DNSX sin necesidad de un scan completo
4. ✅ Los logs te mostrarán exactamente dónde está el problema si algo sigue fallando

