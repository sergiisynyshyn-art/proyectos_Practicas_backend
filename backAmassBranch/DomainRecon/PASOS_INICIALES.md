# 🎯 INSTRUCCIONES PASO A PASO - DomainRecon

## Para Empezar en 5 Minutos

### Paso 1: Abre la Carpeta del Proyecto
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
```

### Paso 2: Compila el Proyecto
```powershell
dotnet build
```
Esperado: "Compilación correcta" (0 errores)

### Paso 3: Ejecuta el Servidor
```powershell
dotnet run
```
Esperado: "Now listening on: http://localhost:5000"

### Paso 4: Abre otra Terminal PowerShell

En la nueva terminal, prueba uno de estos comandos:

**Opción A: Desde PowerShell**
```powershell
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/health" | ConvertTo-Json
```

**Opción B: Desde el Navegador**
```
http://localhost:5000/api/recon/health
```

**Opción C: Pruebas Automatizadas**
```powershell
powershell -ExecutionPolicy Bypass -File "run_tests.ps1"
```

---

## Si Algo Falla

### Error: "Puerto 5000 en uso"
```powershell
dotnet run --urls="http://localhost:8080"
```

### Error: "Amass no encontrado"
```powershell
amass --version
```
Si no funciona, instala Amass desde: https://github.com/OWASP/Amass/releases

### Error: "No se puede conectar"
1. Verifica que el servidor está corriendo (debe haber un mensaje "Now listening on")
2. Espera 3-5 segundos
3. Intenta nuevamente

---

## Documentación

- **Rápida:** `QUICKSTART.md` (2 minutos)
- **Técnica:** `GUIA_DESARROLLO.md` (1 hora)
- **Ejemplos:** `EJEMPLOS_CLIENTES.md` (tu lenguaje)
- **Pruebas:** `PRUEBAS_COMPLETAS.md`
- **Navegación:** `INDICE.md`

---

## Probar Endpoints

### Health Check
```
http://localhost:5000/api/recon/health
```

### Buscar Subdominios
```
http://localhost:5000/api/recon/enum-subdomains?domain=google.com
```

### Reverse IP
```
http://localhost:5000/api/recon/reverse-ip?ipAddress=8.8.8.8
```

---

## ¡Listo!

Ya estás ejecutando la API REST de DomainRecon.

Ahora puedes:
- ✅ Integrar con tu aplicación
- ✅ Explorar los endpoints
- ✅ Leer la documentación
- ✅ Ejecutar pruebas

¡Disfruta! 🚀

