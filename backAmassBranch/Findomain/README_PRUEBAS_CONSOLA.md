# Findomain - Pruebas por Consola

Esta guía te ayudará a ejecutar pruebas de Findomain sin necesidad de levantar todo el backend.

## 📋 Requisitos Previos

- .NET 10.0 o superior instalado
- `findomain` ejecutable disponible en el PATH (o en el sistema)
- PowerShell o CMD para ejecutar los comandos

## 🚀 Opción 1: Ejecutar la Consola de Pruebas Interactiva

### Paso 1: Navega al directorio del proyecto Findomain

```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Findomain
```

### Paso 2: Ejecuta el programa de consola

```powershell
dotnet run -- --launch-profile Findomain
```

O si prefieres compilar primero:

```powershell
dotnet build
dotnet bin\Debug\net10.0\Findomain.dll
```

### Paso 3: Selecciona una opción del menú

```
╔════════════════════════════════════════════════╗
║     Findomain Test Console - Modo Standalone   ║
╚════════════════════════════════════════════════╝

┌────────────────────────────────────────┐
│          MENÚ PRINCIPAL                │
├────────────────────────────────────────┤
│ 1. Escanear dominio                    │
│ 2. Escanear con timeout personalizado  │
│ 3. Pruebas rápidas (dominios comunes)  │
│ 4. Salir                               │
└────────────────────────────────────────┘
```

## 🧪 Opción 2: Pruebas Rápidas con Script PowerShell

Crea un archivo llamado `test-findomain.ps1`:

```powershell
# Script de pruebas rápidas para Findomain

$projectPath = "C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Findomain"
$testDomains = @("google.com", "github.com", "ejemplo.com")

Write-Host "═══════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "    Findomain - Script de Pruebas Rápidas" -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════════`n" -ForegroundColor Cyan

Set-Location $projectPath

# Compilar si es necesario
Write-Host "🔨 Compilando proyecto..." -ForegroundColor Yellow
dotnet build -c Debug | Out-Null

# Ejecutar pruebas
Write-Host "`n✅ Compilación completada`n" -ForegroundColor Green

$testDomains | ForEach-Object {
    Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Cyan
    Write-Host "🧪 Probando dominio: $_" -ForegroundColor Cyan
    Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Cyan
    
    # Aquí puedes agregar la lógica de prueba específica
    Write-Host "Dominio a procesar: $_`n"
}

Write-Host "✅ Pruebas completadas" -ForegroundColor Green
```

Ejecuta el script:

```powershell
.\test-findomain.ps1
```

## 📝 Casos de Prueba Manual

### Prueba 1: Escaneo básico
```
Opción: 1
Dominio: google.com
```

### Prueba 2: Escaneo con timeout personalizado
```
Opción: 2
Dominio: github.com
Timeout: 45 (segundos)
```

### Prueba 3: Pruebas automáticas rápidas
```
Opción: 3
(Se ejecutan automáticamente con los dominios: google.com, github.com, ejemplo.com)
```

## 🔍 Qué Esperar en los Resultados

Cada escaneo devuelve:
- ✅ **Estado**: success, error, timeout o parse_error
- 📊 **Cantidad de subdominios** encontrados
- ⏱️ **Tiempo de ejecución** en segundos
- 🔗 **Lista de subdominios** (máximo 20, con indicación de más si existen)

## 🐛 Solución de Problemas

### Error: "findomain no se encontró"
**Solución**: Asegúrate de que `findomain` está instalado y disponible en el PATH
```powershell
findomain --version
```

### Error: "No se encontraron subdominios"
**Posibles causas**:
- El dominio no tiene subdominios públicos
- Timeout insuficiente
- Problemas de conectividad

### Error de timeout
**Solución**: Intenta con un timeout más largo en la opción 2 (ej: 120 segundos)

## 📚 Archivos Relacionados

- `FindomainService.cs`: Lógica principal de escaneo
- `FinddomainController.cs`: Endpoint REST (no necesario para las pruebas por consola)
- `FindomainTestConsole.cs`: **Programa de consola interactivo** (Este archivo)
- `FindomainDto.cs`: Modelos de datos

## ✨ Características

✅ Menú interactivo fácil de usar
✅ Escaneos individuales y pruebas automáticas
✅ Timeouts personalizables
✅ Salida formateada y clara
✅ Manejo robusto de errores
✅ Sin necesidad de levantar el backend completo

---

**Última actualización**: 2026-03-17
**Versión de .NET**: 10.0

