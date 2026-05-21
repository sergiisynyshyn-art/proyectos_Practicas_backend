# Configuración de Puertos - Amass

## Puerto Actual: 5227

El servicio Amass ahora corre en: **http://localhost:5227**

---

## 🔍 Ver Puertos en Uso

### En PowerShell

```powershell
# Ver todos los puertos en uso
netstat -ano

# Ver puertos en uso con nombres de procesos
Get-NetTCPConnection | Select-Object LocalAddress, LocalPort, State, @{Name="Process";Expression={(Get-Process -Id $_.OwningProcess).Name}} | Format-Table -AutoSize

# Ver qué proceso está usando un puerto específico (ej: 5226)
Get-NetTCPConnection -LocalPort 5226 | Select-Object -ExpandProperty OwningProcess | ForEach-Object {Get-Process -Id $_}
```

### En CMD

```cmd
# Ver qué proceso usa puerto 5226
netstat -ano | findstr :5226

# Ejemplo de salida: TCP 0.0.0.0:5226 0.0.0.0:0 LISTENING 12345
# El número 12345 es el PID del proceso
tasklist | findstr 12345
```

---

## 🚫 Liberar un Puerto (Si es Necesario)

Si necesitas liberar un puerto que está en uso:

### PowerShell

```powershell
# 1. Encontrar el PID (número de proceso)
$port = 5226
$process = Get-NetTCPConnection -LocalPort $port -ErrorAction SilentlyContinue
$pid = $process.OwningProcess

# 2. Ver detalles del proceso
Get-Process -Id $pid | Select-Object Name, Id, ProcessName

# 3. Terminar el proceso
Stop-Process -Id $pid -Force

# Verificar que se liberó
Get-NetTCPConnection -LocalPort $port -ErrorAction SilentlyContinue | Write-Host "Puerto aún en uso" -ForegroundColor Red
```

### CMD

```cmd
# 1. Ver qué usa puerto 5226
netstat -ano | findstr :5226

# 2. Matar el proceso (reemplazar 12345 con el PID)
taskkill /PID 12345 /F
```

---

## 🔄 Cambiar el Puerto

Si necesitas usar un puerto diferente al 5227:

### 1. Editar `appsettings.json`:
```json
{
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://localhost:NUEVOPuerto"
      }
    }
  }
}
```

### 2. Editar `appsettings.Development.json`:
```json
{
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://localhost:NUEVOpuerto"
      }
    }
  }
}
```

### 3. Reiniciar la aplicación

---

## 📋 Puertos Recomendados

| Puerto | Estado | Recomendado |
|--------|--------|-------------|
| 5226   | ❓ En uso | ❌ NO |
| 5227   | ✔️ Libre | ✅ SÍ (ACTUAL) |
| 5228   | Disponible | ✅ Alternativa |
| 5229   | Disponible | ✅ Alternativa |
| 8080   | Común | Evitar si es posible |
| 3000   | Común (Node/Frontend) | Evitar |

---

## 🧪 Probar el Servicio

```bash
# Con nuevo puerto (5227)
curl "http://localhost:5227/api/amass/enum?domain=google.com"

# Con puerto personalizado
curl "http://localhost:TUpuerto/api/amass/enum?domain=google.com"
```

---

## ⚙️ Alternativa: Sin Archivo de Configuración

Puedes también pasar el puerto como variable de entorno:

```powershell
# En PowerShell
$env:ASPNETCORE_URLS = "http://localhost:5227"
dotnet run

# O directamente
dotnet run --urls "http://localhost:5227"
```

