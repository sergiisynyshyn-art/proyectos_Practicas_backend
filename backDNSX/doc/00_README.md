# 📖 Documentación - backDNSX

## 🚀 Punto de Inicio

Elige según tu necesidad:

### ⚡ Si tienes 5 minutos
👉 **Lee**: [`01_START_HERE.md`](01_START_HERE.md)
- Qué es el proyecto
- Setup básico
- Verificación rápida

### 📚 Si tienes 20 minutos
👉 **Lee**: [`GUIAS/01_Installation.md`](GUIAS/01_Installation.md)
- Instalación completa
- Configuración
- Primeros pasos

### 🏗️ Si tienes 45 minutos
👉 **Lee**: [`TECNICA/00_Architecture.md`](TECNICA/00_Architecture.md)
- Arquitectura global
- Flujo de escaneo
- Componentes principales

---

## 📑 Índice Completo

### 🎯 INICIO (GUIAS)
```
GUIAS/
├── 01_Installation.md          ← Setup inicial
├── 02_Quick_Start.md           ← Primeros pasos
├── 03_DnsX_Service.md          ← DnsX en detalle
└── 04_Scan_Flow.md             ← Flujo de escaneo completo
```

### 🔧 TÉCNICA (TECNICA)
```
TECNICA/
├── 00_Architecture.md          ← Arquitectura general
├── 01_Backend_Structure.md     ← Estructura del backend
├── 02_Services.md              ← Servicios principales
├── 03_Database_Models.md       ← Modelos y relaciones BD
└── 04_API_Reference.md         ← Endpoints disponibles
```

### 📋 REFERENCIAS (REFERENCIAS)
```
REFERENCIAS/
├── Quick_Commands.md           ← Comandos útiles
├── Troubleshooting.md          ← Problemas comunes
└── Configuration.md            ← Variables de entorno
```

---

## ✅ Estado del Proyecto

| Componente | Estado | Descripción |
|-----------|--------|-------------|
| **DnsX** | ✅ Completo | Resolución DNS PTR funcionando |
| **Subfinder** | ✅ Completo | Descubrimiento de subdominios |
| **Nmap** | ✅ Completo | Escaneo de puertos |
| **HttpX** | ✅ Completo | Detección de tecnologías web |
| **OpenVAS** | ✅ Completo | Análisis de vulnerabilidades |
| **Backend** | ✅ Completo | APIs REST, BD, autenticación |
| **Documentación** | ✅ Actualizada | Guías y referencias |

---

## 🎯 Flujo General

```
Usuario → Crear Escaneo
    ↓
Backend Cola (ScanQueueProcessor)
    ↓
Subfinder (descubrimiento)
    ↓
Nmap (escaneo puertos)
    ↓
HttpX (tecnologías)
    ↓
DnsX ⭐ (resolución DNS)
    ↓
OpenVAS (vulnerabilidades)
    ↓
Guardar en BD
    ↓
Usuario ve resultados
```

**Ver detalles**: [`GUIAS/04_Scan_Flow.md`](GUIAS/04_Scan_Flow.md)

---

## 🔗 Enlaces Rápidos

- 🚀 **Empezar**: [`01_START_HERE.md`](01_START_HERE.md)
- 🏗️ **Arquitectura**: [`TECNICA/00_Architecture.md`](TECNICA/00_Architecture.md)
- 🧪 **Testing**: [`REFERENCIAS/Quick_Commands.md`](REFERENCIAS/Quick_Commands.md)
- ⚙️ **Config**: [`REFERENCIAS/Configuration.md`](REFERENCIAS/Configuration.md)
- 🆘 **Ayuda**: [`REFERENCIAS/Troubleshooting.md`](REFERENCIAS/Troubleshooting.md)

---

## 📞 Soporte Rápido

**P: ¿Cómo empiezo?**
R: Lee [`01_START_HERE.md`](01_START_HERE.md) (5 min)

**P: ¿Dónde está la arquitectura?**
R: [`TECNICA/00_Architecture.md`](TECNICA/00_Architecture.md) (30 min)

**P: ¿Qué hace DnsX?**
R: [`GUIAS/03_DnsX_Service.md`](GUIAS/03_DnsX_Service.md) (10 min)

**P: ¿Cómo fluye el escaneo?**
R: [`GUIAS/04_Scan_Flow.md`](GUIAS/04_Scan_Flow.md) (20 min)

**P: Tengo un problema**
R: [`REFERENCIAS/Troubleshooting.md`](REFERENCIAS/Troubleshooting.md)

---

**Última actualización**: 23/03/2026  
**Versión**: 1.0 - Completa y funcional

