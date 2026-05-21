# ✅ Cómo Ejecutar Amass Correctamente

## El Problema
Amass.exe se estaba ejecutando en background creando **procesos residuales** que bloqueaban los puertos. Esto causaba conflictos de localhost.

---

## ✨ La Solución: Script Automático (RECOMENDADO)

### Opción 1: Ejecutar script seguro (MÁS FÁCIL)

```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Amass

# Ejecutar el script que limpia todo automáticamente
.\run_safe.ps1
```

**Esto hará automáticamente:**
- ✅ Limpiar procesos residuales de Amass.exe
- ✅ Liberar el puerto 5229
- ✅ Compilar la aplicación
- ✅ Ejecutar el servidor

---

## 🛠️ Opción 2: Ejecución Manual

Si prefieres hacerlo paso a paso:

### Paso 1: Limpiar procesos residuales
```powershell
# Matar todos los procesos Amass
Get-Process -Name "amass" -ErrorAction SilentlyContinue | Stop-Process -Force

# Verificar que se mataron
tasklist | findstr amass  # No debería devolver nada
```

### Paso 2: Liberar puerto 5229
```powershell
# Ver qué usa el puerto
netstat -ano | findstr :5229

# Si hay algo, matarlo (reemplaza 12345 con el PID)
Stop-Process -Id 12345 -Force
```

### Paso 3: Compilar
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Amass
dotnet build --configuration Release
```

### Paso 4: Ejecutar
```powershell
dotnet run
```

---

## 🧪 Probar la Aplicación

Una vez que veas esto en la consola:
```
Application started. Press Ctrl+C to shut down.
```

En otra ventana PowerShell:

```powershell
# Test 1: Verificar que el servidor responde
curl http://localhost:5229/api/amass/enum?domain=google.com

# Test 2: Con Invoke-WebRequest (PowerShell nativo)
Invoke-WebRequest -Uri "http://localhost:5229/api/amass/enum?domain=google.com" | ConvertTo-Json
```

---

## 📋 Respuesta Esperada

```json
{
  "domain": "google.com",
  "subdomains": [
    "mail.google.com",
    "accounts.google.com",
    "apis.google.com",
    "calendar.google.com",
    ...
  ]
}
```

---

## ⚡ Mejoras Implementadas en el Código

El `AmassService.cs` ahora:

1. **Usa un Lock** para evitar ejecuciones simultáneas
   ```csharp
   lock (_lockObject) { ... }
   ```

2. **Limpia procesos residuales** automáticamente
   ```csharp
   CleanupAmassProcesses(); // Mata Amass.exe si está corriendo
   ```

3. **Espera a que termine** con timeout de 15 segundos
   ```csharp
   process.WaitForExit(15000);
   ```

4. **Siempre mata el proceso** en el finally
   ```csharp
   if (!process.HasExited)
       process.Kill();
   ```

---

## 🚨 Si Aún Hay Problemas

### Amass sigue bloqueando puertos
```powershell
# Ver TODOS los procesos usando puertos
Get-NetTCPConnection -State Listen | Select-Object LocalPort, @{Name="Process";Expression={(Get-Process -Id $_.OwningProcess).Name}} | Sort-Object LocalPort

# Matar TODO relacionado con Amass
Get-Process -Name "*amass*" -ErrorAction SilentlyContinue | Stop-Process -Force
```

### El puerto 5229 sigue en uso
```powershell
# Usar otro puerto (modificar launchSettings.json)
# O usar un puerto dinámico (dejar vacío la URL)
```

---

## 📝 Archivos Clave

- `run_safe.ps1` - Script automático para ejecutar sin conflictos
- `AmassService.cs` - Servicio mejorado con limpieza automática
- `launchSettings.json` - Puerto configurado en 5229

---

## ✅ Checklist Antes de Ejecutar

- [ ] ¿Amass está descargado e instalado?
- [ ] ¿Amass está en el PATH del sistema?
- [ ] ¿Ejecutaste `run_safe.ps1` o limpiaste procesos manualmente?
- [ ] ¿El puerto 5229 está libre?
- [ ] ¿Ves "Application started" en la consola?
- [ ] ¿Las peticiones a /api/amass/enum responden?

