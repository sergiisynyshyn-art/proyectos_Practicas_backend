# 🗂️ Estructura Completa del Proyecto Shodan

```
Shodan/
│
├── 📄 Program.cs
│   └── Punto de entrada de la aplicación
│       - Valida API Key
│       - Instancia cliente y menú
│       - Manejo de excepciones globales
│
├── 📁 Services/
│   └── 📄 ShodanClient.cs
│       └── Cliente HTTP para API Shodan
│           ├── SearchAsync(query, page)     → Buscar dispositivos
│           ├── HostAsync(ip)                 → Info de IP
│           ├── MyIPAsync()                   → Mi IP pública
│           ├── CountAsync(query)             → Contar resultados
│           └── FormatJson(element)           → Formateo JSON
│
├── 📁 UI/
│   └── 📄 ShodanMenu.cs
│       └── Menú interactivo en consola
│           ├── ShowMenuAsync()               → Menú principal
│           ├── HandleSearchAsync()           → Opción 1
│           ├── HandleHostAsync()             → Opción 2
│           ├── HandleMyIPAsync()             → Opción 3
│           ├── HandleCountAsync()            → Opción 4
│           ├── DisplayResult()               → Mostrar JSON
│           └── PauseAsync()                  → Esperar tecla
│
├── 📁 Properties/
│   └── 📄 launchSettings.json
│       └── Configuración de ejecución
│
├── 📁 bin/ (generado)
│   └── Debug/
│       └── net10.0/
│           └── Shodan.dll
│
├── 📁 obj/ (generado)
│   └── Archivos intermedios de compilación
│
├── 📄 Shodan.csproj
│   └── Configuración del proyecto .NET
│       - SDK: Microsoft.NET.Sdk
│       - TargetFramework: net10.0
│       - OutputType: Exe
│
├── 📄 appsettings.json
│   └── Configuración de aplicación (producción)
│
├── 📄 appsettings.Development.json
│   └── Configuración de aplicación (desarrollo)
│
├── 📄 .env.example
│   └── Template para variables de entorno
│       const string ShodanApiKey = "YOUR_KEY_HERE"
│
├── 📄 README.md
│   └── Documentación completa del proyecto
│       - Descripción general
│       - Instalación y configuración
│       - Guía de uso
│       - Solución de problemas
│       - Casos de uso
│
├── 📄 GUIA_RAPIDA.md
│   └── Guía de inicio rápido
│       - Requisitos
│       - Configuración básica
│       - Funciones disponibles
│       - Búsquedas útiles
│
├── 📄 EJEMPLOS_BUSQUEDAS.md
│   └── Ejemplos de búsquedas en Shodan
│       - Búsquedas básicas
│       - Por país/ubicación
│       - Por organización
│       - Combinaciones avanzadas
│
└── 📄 test-shodan.ps1
    └── Script de prueba PowerShell
        - Verifica .NET
        - Restaura dependencias
        - Compila el proyecto
        - Ejecuta la aplicación
```

## 📊 Diagrama de Flujo de la Aplicación

```
┌─────────────────────────────────┐
│   Inicia Program.cs             │
└────────────┬────────────────────┘
             │
             ▼
┌─────────────────────────────────┐
│   Valida API Key                │
└────────┬────────────────────────┘
         │
         ├─ ❌ API Key vacía?
         │  └─ ¡Salir!
         │
         └─ ✅ API Key válida
            └──────┬─────────────┐
                   │             │
                   ▼             ▼
        ┌─────────────────┐  ┌──────────────┐
        │ ShodanClient    │  │ ShodanMenu   │
        │ (HTTP Client)   │  │ (UI Console) │
        └────────┬────────┘  └──────┬───────┘
                 │                  │
                 ▼                  ▼
         ┌─────────────────────────────────┐
         │   Mostrar Menú Principal        │
         └─────┬───────────────────────┬───┘
               │                       │
        ┌──────┴──────┐        ┌──────┴──────┐
        │ Opción 1-4  │        │  Opción 5   │
        │ (Buscar)    │        │  (Salir)    │
        └──────┬──────┘        └──────┬──────┘
               │                      │
               ▼                      ▼
        ┌─────────────────┐   ┌──────────┐
        │ Llamar método   │   │ Terminar │
        │ del cliente     │   │ App      │
        └────────┬────────┘   └──────────┘
                 │
                 ▼
        ┌─────────────────┐
        │ Obtener JSON    │
        │ de API Shodan   │
        └────────┬────────┘
                 │
                 ▼
        ┌─────────────────┐
        │ Formatear JSON  │
        │ Mostrar en UI   │
        └────────┬────────┘
                 │
                 ▼
        ┌─────────────────┐
        │ Volver al Menú  │
        └─────────────────┘
```

## 🔄 Relaciones entre Clases

```
Program.cs
├── Crea ShodanClient
│   └── Usa HttpClient
│   └── Consume API Shodan
│
└── Crea ShodanMenu
    ├── Recibe ShodanClient
    ├── Maneja interacción usuario
    └── Llama métodos ShodanClient
```

## 📦 Dependencias

### Del Proyecto (.csproj)
- Ninguna dependencia externa requerida
- Usa librerías estándar de .NET 10.0:
  - `System.Net.Http`
  - `System.Text.Json`

### De Compilación
- `.NET 10.0 SDK`
- Compilador C# de .NET

## 🎯 Flujo de una Búsqueda Completa

### Usuario selecciona Opción 1 (Buscar)

```
1. Program.cs (punto de entrada)
   ↓
2. ShodanMenu.ShowMenuAsync()
   ↓
3. Usuario elige opción 1
   ↓
4. ShodanMenu.HandleSearchAsync()
   ├─ Pide query al usuario
   ├─ Pide página (opcional)
   ├─ Valida entrada
   ↓
5. Llamada: ShodanClient.SearchAsync(query, page)
   ├─ Construye URL
   ├─ Valida parámetros
   ├─ HttpClient.GetAsync(url)
   ├─ Espera respuesta API
   ├─ JsonDocument.Parse()
   ↓
6. Retorna JsonElement
   ↓
7. ShodanMenu.DisplayResult(result)
   ├─ Formatea JSON
   ├─ Imprime en consola
   ↓
8. Espera tecla del usuario
   ↓
9. Vuelve al menú principal
```

## ✨ Características Implementadas

- ✅ Cliente HTTP asincrónico
- ✅ 4 métodos principales de API
- ✅ Menú interactivo en consola
- ✅ Validación de entrada
- ✅ Manejo de errores
- ✅ Formateo JSON
- ✅ Documentación completa
- ✅ Scripts de prueba
- ✅ Ejemplos de búsquedas
- ✅ Compatible con .NET 10.0

## 🚀 Pasos para Ejecutar

```
1. cd C:\...\Shodan
2. dotnet run
3. Configurar API Key si es necesario
4. Usar el menú interactivo
```

---

**Proyecto completamente funcional y documentado** ✅

