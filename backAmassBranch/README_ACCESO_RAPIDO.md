# 🎯 ACCESO RÁPIDO - DOMAINRECON

## 📍 INICIO AQUÍ

**Archivo recomendado para leer primero:**
```
START_HERE_DOMAINRECON.md
```

---

## 🚀 3 PASOS PARA EMPEZAR

### 1. Instalar Amass
```powershell
# Descargar desde:
https://github.com/owasp-amass/amass/releases

# Extraer en: C:\Tools\amass
# Agregar a PATH
# Verificar:
where amass
amass --version
```

### 2. Ejecutar servidor
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
dotnet run
```

### 3. Probar API
```powershell
curl "http://localhost:5230/api/recon/amass?domain=example.com"
```

---

## 📚 DOCUMENTACIÓN POR TEMA

### Principiante
- **START_HERE_DOMAINRECON.md** ← Comienza aquí
- **GUIA_EJECUCION_DOMAINRECON.md**

### Instalación
- **INSTALACION_AMASS.md**

### Testing
- **EJEMPLOS_RESPUESTAS_DOMAINRECON.md**
- **test-domainrecon-api.ps1** (ejecutable)
- **DomainRecon/DomainRecon.http** (REST Client)

### Técnico
- **RESUMEN_DOMAINRECON_COMPLETO.md**
- **DomainRecon/README.md**

### Navegación
- **INDICE_DOMAINRECON.md**
- **LISTA_ARCHIVOS_DOMAINRECON.md**

---

## 🎯 ENDPOINTS

```
GET  /api/recon/health
GET  /api/recon/amass?domain=example.com
POST /api/recon/amass
GET  /api/recon/scan?domain=example.com
```

**Base URL**: `http://localhost:5230`

---

## ✅ CHECKLIST

- [ ] Leer START_HERE_DOMAINRECON.md
- [ ] Instalar Amass
- [ ] Ejecutar: dotnet run
- [ ] Probar health check
- [ ] Probar escaneo
- [ ] Ver ejemplos en EJEMPLOS_RESPUESTAS_DOMAINRECON.md

---

## 📁 UBICACIÓN DEL PROYECTO

```
C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon\
```

---

## 🆘 PROBLEMAS

**"Amass no encontrado"**
→ INSTALACION_AMASS.md

**"Puerto en uso"**
→ `dotnet run --urls "http://localhost:5231"`

**"Error de compilación"**
→ `dotnet clean && dotnet restore && dotnet build`

---

**Última actualización**: 16 de Marzo, 2026
**Estado**: ✅ LISTO PARA USAR

