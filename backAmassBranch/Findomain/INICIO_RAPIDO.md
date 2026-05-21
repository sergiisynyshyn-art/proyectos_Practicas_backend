# 🚀 INICIO RÁPIDO - Findomain Test Console

## ⚡ 30 Segundos para Empezar

### 1️⃣ Abre PowerShell en el directorio Findomain
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Findomain
```

### 2️⃣ Ejecuta el script (elige una opción)

#### 🖥️ Consola Interactiva (RECOMENDADO para empezar)
```powershell
.\test-findomain.ps1
```
Luego selecciona:
- **1** para escanear un dominio
- **3** para pruebas rápidas automáticas
- **4** para ver estadísticas

#### 🌐 Servidor REST
```powershell
.\test-findomain.ps1 -Mode server
```
Endpoints disponibles:
- http://localhost:5223/api/findomain/scan?domain=google.com
- http://localhost:5223/api/findomain/scan?domain=github.com&timeout=120

#### 🧪 Pruebas Automáticas
```powershell
.\test-findomain.ps1 -Mode quick
```

#### 🎯 Probar un Dominio Específico
```powershell
.\test-findomain.ps1 -Mode test -Domain midominio.com -Timeout 120
```

---

## ✅ Requisitos (Verificar primero)

```powershell
# 1. PowerShell 5.1+
$PSVersionTable.PSVersion

# 2. .NET 8.0+
dotnet --version

# 3. Findomain instalado
findomain --version

# 4. Si no tienes findomain:
# Opción A - Descargar: https://github.com/Findomain/Findomain/releases
# Opción B - Cargo (si tienes Rust): cargo install findomain
```

---

## 📋 Todas las Opciones del Script

```powershell
# Modo consola (por defecto)
.\test-findomain.ps1

# Modo servidor
.\test-findomain.ps1 -Mode server

# Modo pruebas rápidas
.\test-findomain.ps1 -Mode quick
.\test-findomain.ps1 -Mode quick -Domain ejemplo.com

# Modo test individual
.\test-findomain.ps1 -Mode test -Domain google.com

# Sin compilar (si ya está compilado)
.\test-findomain.ps1 -NoCompile

# Con logs de compilación
.\test-findomain.ps1 -ShowLogs

# Combinadas
.\test-findomain.ps1 -Mode quick -NoCompile
.\test-findomain.ps1 -Mode test -Domain midominio.com -Timeout 180 -NoCompile
```

---

## 🎯 Ejemplos Prácticos

### Ejemplo 1: Escanear google.com (Consola)
```powershell
.\test-findomain.ps1
# Selecciona opción 1
# Ingresa: google.com
# Espera los resultados
```

### Ejemplo 2: Pruebas Automáticas
```powershell
.\test-findomain.ps1 -Mode quick
# Se escanean 3 dominios automáticamente
# google.com, github.com, ejemplo.com
```

### Ejemplo 3: Servidor REST + Cliente HTTP
```powershell
# Terminal 1 - Levantar servidor
.\test-findomain.ps1 -Mode server

# Terminal 2 - Usar cliente HTTP (en tu IDE)
# Abre: Findomain.http
# Presiona Run en alguno de los 4 ejemplos
```

### Ejemplo 4: Dominio Personalizado
```powershell
.\test-findomain.ps1 -Mode test -Domain amazon.com -Timeout 150
```

---

## 🔍 Menú Interactivo Explicado

Cuando ejecutas `.\test-findomain.ps1` sin argumentos, verás:

```
┌────────────────────────────────────────┐
│          MENÚ PRINCIPAL                │
├────────────────────────────────────────┤
│ 1. Escanear dominio                    │  ← Ingresa dominio manualmente
│ 2. Escanear con timeout personalizado  │  ← Configura timeout (segundos)
│ 3. Pruebas rápidas (dominios comunes)  │  ← Automático (google, github, etc)
│ 4. Ver estadísticas                    │  ← Ve cuántos escáneres completaste
│ 5. Salir                               │  ← Cerrar programa
└────────────────────────────────────────┘
```

---

## 🆘 Solución de Problemas

### ❌ "findomain no está instalado"
```powershell
# Opción 1: Descargar desde GitHub
# https://github.com/Findomain/Findomain/releases

# Opción 2: Instalar con Cargo (si tienes Rust)
cargo install findomain

# Verificar después
findomain --version
```

### ❌ "No se puede ejecutar scripts"
```powershell
Set-ExecutionPolicy -ExecutionPolicy RemoteSigned -Scope CurrentUser -Force
```

### ❌ "Error de compilación"
```powershell
# Limpiar y recompilar
cd Findomain
dotnet clean
dotnet build -c Debug
```

### ❌ "Puerto 5223 en uso" (al levantar servidor)
```powershell
# Opción 1: Usar otro puerto (editar appsettings.json)
# Opción 2: Matar el proceso anterior
Get-Process | Where-Object {$_.Handles -gt 500} | Stop-Process
```

---

## 📁 Archivos Importantes

| Archivo | Descripción |
|---------|-------------|
| `test-findomain.ps1` | 🎯 Script principal (START HERE) |
| `FindomainTestConsole.cs` | Consola interactiva en C# |
| `Findomain.http` | Ejemplos de REST API |
| `TEST_SCRIPT_GUIDE.md` | Documentación completa |
| `README_IMPLEMENTACION.md` | Detalles técnicos |
| `FinddomainService.cs` | Lógica de escaneo |
| `FinddomainController.cs` | Endpoints REST |

---

## 📊 Qué Esperar

### Salida Típica
```
📌 Dominio: google.com
📊 Estado: ✅ Éxito
📧 Subdominios encontrados: 150
⏱️  Tiempo de ejecución: 3.45s

🔗 Subdominios encontrados:
─────────────────────────────
  01. www.google.com
  02. api.google.com
  03. mail.google.com
  04. support.google.com
  05. play.google.com
  ... y 145 más
```

### Tiempo Típico
- **google.com**: 2-5 segundos
- **github.com**: 3-7 segundos
- **amazon.com**: 5-10 segundos
- Depende de internet y findomain

---

## ✨ Características Incluidas

✅ Interfaz colorida y amigable  
✅ 4 modos de ejecución  
✅ Estadísticas en tiempo real  
✅ Validación automática de dominios  
✅ Timeout personalizable  
✅ API REST integrada  
✅ Ejemplos HTTP  
✅ Documentación completa  
✅ Código limpio y bien comentado  
✅ Sin dependencias externas  

---

## 🎓 Próximas Acciones

1. **Ahora**: Ejecuta `.\test-findomain.ps1`
2. **Prueba**: Escanea algunos dominios
3. **Explora**: Lee TEST_SCRIPT_GUIDE.md para más opciones
4. **Integra**: Usa Findomain.http en tu IDE favorito
5. **Customiza**: Modifica según tus necesidades

---

## 💡 Tips Útiles

- 🚀 Sin `-NoCompile` compila cada vez (más lento pero seguro)
- ⚡ Con `-NoCompile` es mucho más rápido (si ya está compilado)
- 📊 La opción 4 (estadísticas) es útil para ver tu progreso
- 🌐 El servidor REST es perfecto para integración con otros servicios
- 📝 Los archivos .http funcionan en VS Code, JetBrains, RestClient, etc.

---

## 🔗 Enlaces Útiles

- **Findomain GitHub**: https://github.com/Findomain/Findomain
- **Releases**: https://github.com/Findomain/Findomain/releases
- **Documentación**: Usa `findomain --help`
- **Mi Documentación**: TEST_SCRIPT_GUIDE.md

---

## ✅ Checklist Inicial

- [ ] Verificado PowerShell 5.1+
- [ ] Verificado .NET 8.0+
- [ ] Instalado findomain
- [ ] Ejecutado `findomain --version`
- [ ] Navego a carpeta Findomain
- [ ] Ejecutado `.\test-findomain.ps1`
- [ ] Elegido opción 1 o 3
- [ ] Visto resultados

---

**🎉 ¡LISTO PARA USAR!**

Ejecuta ahora:
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Findomain
.\test-findomain.ps1
```

Luego presiona **1** o **3** en el menú.

---

**Última actualización**: 2024  
**Status**: ✅ Completo  
**Versión**: 2.0

