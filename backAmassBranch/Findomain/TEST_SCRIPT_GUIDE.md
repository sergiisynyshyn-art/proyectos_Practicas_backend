# 🧪 Guía de Uso: test-findomain.ps1

Script de pruebas automatizadas para Findomain que permite ejecutar escáneres sin levantar el backend completo.

## 📋 Requisitos Previos

- PowerShell 5.1+ (Windows)
- .NET SDK 8.0+
- `findomain` instalado en el sistema (agregar al PATH)
- Permisos para ejecutar scripts PowerShell en Windows

### Habilitar Ejecución de Scripts (si es necesario)

```powershell
Set-ExecutionPolicy -ExecutionPolicy RemoteSigned -Scope CurrentUser
```

## 🚀 Modos de Ejecución

### 1. Modo Consola (Por Defecto)

Interfaz interactiva con menú de opciones.

```powershell
.\test-findomain.ps1
# o explícitamente:
.\test-findomain.ps1 -Mode console
```

**Características:**
- Menú interactivo con 4 opciones
- Escanear dominio individual
- Escanear con timeout personalizado
- Ejecutar pruebas rápidas
- Salir de la aplicación

---

### 2. Modo Servidor

Levanta el API REST en `http://localhost:5223`.

```powershell
.\test-findomain.ps1 -Mode server
```

**Endpoints disponibles:**
- `GET /api/findomain/scan?domain=ejemplo.com` - Escanear dominio
- `GET /api/findomain/scan?domain=google.com&timeout=120` - Con timeout personalizado

**Nota:** Presiona `Ctrl+C` para detener el servidor.

---

### 3. Modo Pruebas Rápidas

Ejecuta escáneres automáticos en dominios predefinidos.

```powershell
# Pruebas predeterminadas (google.com, github.com, ejemplo.com)
.\test-findomain.ps1 -Mode quick

# Agregar dominio personalizado a las pruebas
.\test-findomain.ps1 -Mode quick -Domain midominio.com
```

**Dominios que se escanean por defecto:**
- `google.com`
- `github.com`
- `ejemplo.com`

---

### 4. Modo Test Individual

Prueba un dominio específico con parámetros personalizados.

```powershell
.\test-findomain.ps1 -Mode test -Domain google.com -Timeout 120
```

**Parámetros:**
- `-Domain`: Dominio a escanear (requerido)
- `-Timeout`: Tiempo máximo en segundos (default: 60)

---

## 📚 Parámetros Disponibles

| Parámetro | Tipo | Default | Descripción |
|-----------|------|---------|-------------|
| `-Mode` | string | `console` | Modo de ejecución: `console`, `server`, `quick`, `test` |
| `-Domain` | string | - | Dominio a escanear (requerido en modo `test`) |
| `-Timeout` | int | 60 | Timeout en segundos para el escaneo |
| `-NoCompile` | switch | - | Evita compilar (usa build anterior) |
| `-ShowLogs` | switch | - | Muestra logs detallados de compilación |

---

## 💡 Ejemplos de Uso

### Iniciar consola interactiva
```powershell
.\test-findomain.ps1
```

### Levantar servidor API
```powershell
.\test-findomain.ps1 -Mode server
```

### Ejecutar pruebas automáticas
```powershell
.\test-findomain.ps1 -Mode quick
```

### Probar un dominio específico
```powershell
.\test-findomain.ps1 -Mode test -Domain midominio.com -Timeout 120
```

### Sin recompilar (si ya está compilado)
```powershell
.\test-findomain.ps1 -NoCompile
```

### Con logs detallados de compilación
```powershell
.\test-findomain.ps1 -ShowLogs
```

---

## 🔍 Flujo del Script

1. **Banner** → Muestra información inicial
2. **Verificación** → Comprueba que `findomain` está instalado
3. **Compilación** → Compila el proyecto (a menos que `-NoCompile` sea usado)
4. **Ejecución** → Ejecuta según el modo especificado

---

## 🛠️ Solución de Problemas

### Error: "findomain no está instalado"

```powershell
# En Windows, descarga desde: https://github.com/Findomain/Findomain/releases
# O usar Cargo (si tienes Rust instalado):
cargo install findomain

# Verificar instalación:
findomain --version
```

### Error: "No se puede ejecutar scripts en este sistema"

```powershell
# Ejecutar como Administrator en PowerShell:
Set-ExecutionPolicy -ExecutionPolicy RemoteSigned -Scope CurrentUser -Force
```

### El servidor no responde en localhost:5223

- Verifica que no hay otra aplicación usando ese puerto
- Prueba con: `netstat -ano | findstr :5223` (Windows)
- Si el puerto está en uso, cambia en `Program.cs` o `appsettings.json`

### Timeout muy corto/largo

Ajusta el parámetro `-Timeout` según necesites:
```powershell
.\test-findomain.ps1 -Mode test -Domain google.com -Timeout 300
```

---

## 📊 Integración con Findomain.http

Usa `Findomain.http` con el servidor levantado:

1. Levanta el servidor:
   ```powershell
   .\test-findomain.ps1 -Mode server
   ```

2. En tu editor/IDE, abre `Findomain.http` y ejecuta las pruebas HTTP

---

## 📝 Archivos Relacionados

- **FindomainTestConsole.cs** - Interfaz de consola interactiva
- **FinddomainService.cs** - Lógica de escaneo
- **Findomain.http** - Pruebas HTTP REST
- **test-findomain.ps1** - Este script

---

## ✨ Notas Importantes

- El script **preserva la compilación anterior** si usas `-NoCompile`
- Los escáneres pueden tardar según el dominio y configuración de Findomain
- El servidor API escucha en `https://localhost:5223` (HTTPS)
- Los logs se muestran en tiempo real durante la ejecución

---

**Última actualización:** 2024
**Versión del Script:** 2.0

