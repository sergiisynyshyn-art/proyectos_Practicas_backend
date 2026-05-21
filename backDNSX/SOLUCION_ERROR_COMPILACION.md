# ⚡ SOLUCIÓN RÁPIDA: Error de Compilación (Archivo Bloqueado)

## ❌ Problema

Cuando intentas compilar desde Rider, obtienes este error:

```
Error MSB3027: No se pudo copiar "...BackEnd.exe"
The process cannot access the file because it is being used by another process.
El archivo se ha bloqueado por: "BackEnd (9888)"
```

## ✅ Solución

### Opción 1: Automática (Recomendada)

Ejecuta este comando en PowerShell:

```powershell
taskkill /pid 9888 /f
cd BackEnd
dotnet clean
dotnet build
dotnet run
```

### Opción 2: Manual desde Rider

1. **Detener el BackEnd en ejecución**:
   - En la terminal integrada de Rider, presiona `Ctrl+C`
   - O usa: `taskkill /pid 9888 /f` en PowerShell

2. **Limpiar y recompilar**:
   - En Rider: `Build` → `Clean`
   - En Rider: `Build` → `Build Project`

3. **Reiniciar**:
   - `dotnet run` en la terminal

### Opción 3: Si el PID cambió

Si el PID no es 9888, primero encontrarlo:

```powershell
Get-Process dotnet | Select-Object ProcessName, Id
```

Luego matar el proceso con el PID encontrado:

```powershell
taskkill /pid [PID] /f
```

---

## 🔍 Por Qué Ocurre

- El **BackEnd sigue ejecutándose** en memoria
- La compilación intenta **copiar el nuevo `.exe`**
- El archivo anterior **está bloqueado** por el proceso en ejecución
- Necesitas **detener el proceso antes de compilar**

---

## 🚀 Después de Compilar

Siempre que modifiques código:

1. ✅ **Compila** (Rider Ctrl+Shift+F9 o `dotnet build`)
2. ✅ **Reinicia** el BackEnd (`dotnet run`)

---

## 📌 Estados de Compilación

| Estado | Significado | Solución |
|--------|------------|----------|
| ✅ `Compilación correcta. 0 Errores` | Compiló bien | Puedes ejecutar |
| ⚠️ `3 Advertencia(s), 0 Errores` | Compiló pero con warnings | Ejecuta (warnings no impiden) |
| ❌ `Error MSB3027` | Proceso bloqueado | Mata el proceso e intenta de nuevo |
| ❌ `Error CS...` | Error de código | Arregla el código fuente |

---

**Status**: RESUELTO ✅  
**Última actualización**: 20 de Marzo 2026, 08:57 UTC

