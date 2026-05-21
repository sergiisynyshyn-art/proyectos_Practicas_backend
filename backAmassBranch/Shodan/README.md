# 🔍 Aplicación Shodan - API Client en Consola

## 🎯 Descripción General

Una aplicación de consola moderna en **C# con .NET 10.0** que proporciona un cliente completo para la **API de Shodan**. Esta herramienta permite realizar búsquedas de dispositivos conectados a internet, obtener información detallada de direcciones IP y realizar análisis de reconocimiento.

## ✨ Características

✅ **Cliente HTTP completo** para la API de Shodan  
✅ **Menú interactivo** en consola con interfaz amigable  
✅ **4 operaciones principales** (búsqueda, host info, mi IP, conteo)  
✅ **Resultados en JSON formateado** para fácil lectura  
✅ **Manejo robusto de errores**  
✅ **Validación de entrada** del usuario  
✅ **Código limpio y comentado**  
✅ **Compatible con JetBrains Rider, Visual Studio y VS Code**  

## 🏗️ Arquitectura

### Estructura de Carpetas

```
Shodan/
├── 📄 Program.cs                    # Punto de entrada - Lógica principal
├── 📁 Services/
│   └── ShodanClient.cs             # Cliente HTTP para Shodan API
├── 📁 UI/
│   └── ShodanMenu.cs               # Menú interactivo en consola
├── 📁 bin/                         # Binarios compilados
├── 📁 obj/                         # Archivos de objeto
├── 📁 Properties/
│   └── launchSettings.json         # Configuración de ejecución
├── 📄 Shodan.csproj                # Configuración del proyecto
├── 📄 appsettings.json             # Configuración de aplicación
├── 📄 appsettings.Development.json # Configuración de desarrollo
├── 📄 GUIA_RAPIDA.md               # Guía de inicio rápido
├── 📄 README.md                    # Este archivo
├── 📄 .env.example                 # Template para variables de entorno
└── 📄 test-shodan.ps1              # Script de prueba
```

### Componentes Principales

#### **Program.cs**
- Punto de entrada de la aplicación
- Valida la configuración de API Key
- Instancia el cliente y menú
- Manejo global de excepciones

#### **ShodanClient.cs**
Cliente HTTP asincrónico que encapsula todas las operaciones:

```csharp
// Búsqueda de dispositivos
Task<JsonElement> SearchAsync(string query, int page = 1)

// Información detallada de una IP
Task<JsonElement> HostAsync(string ipAddress)

// Obtener tu IP pública según Shodan
Task<JsonElement> MyIPAsync()

// Contar resultados de una búsqueda
Task<JsonElement> CountAsync(string query)
```

#### **ShodanMenu.cs**
Menú interactivo que gestiona:
- Interfaz de usuario en consola
- Entrada del usuario con validación
- Llamadas a métodos del cliente
- Formateo y presentación de resultados

## 🚀 Instalación y Ejecución

### Requisitos Previos

- **.NET 10.0** (descargar desde https://dotnet.microsoft.com)
- **Git** (opcional, para clonar)
- **IDE** (JetBrains Rider, Visual Studio, VS Code, etc.)

### Pasos de Instalación

#### 1. Obtener API Key de Shodan

```bash
1. Visita https://account.shodan.io
2. Crea una cuenta (free tier disponible)
3. Navega a tu perfil y copia tu API Key
```

#### 2. Clonar o descargar el proyecto

```bash
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Shodan
```

#### 3. Configurar la API Key

Abre `Program.cs` y reemplaza:

```csharp
const string ShodanApiKey = "YOUR_SHODAN_API_KEY_HERE";
```

Con tu clave real:

```csharp
const string ShodanApiKey = "xxxxxxxxxxxxxxxx";
```

#### 4. Restaurar dependencias (opcional)

```bash
dotnet restore
```

#### 5. Compilar

```bash
dotnet build
```

#### 6. Ejecutar

```bash
dotnet run
```

## 📖 Guía de Uso

### Desde la Línea de Comandos

```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Shodan
dotnet run
```

### Desde JetBrains Rider

1. Abre el proyecto en Rider
2. Presiona `Shift + F10` o usa el botón **Run**
3. La aplicación se abrirá en la consola integrada

### Usando el Script de Prueba

```powershell
# PowerShell
.\test-shodan.ps1

# Bash (si tienes WSL)
pwsh test-shodan.ps1
```

## 🎮 Opciones del Menú

### Opción 1: Buscar Dispositivos 🔎

```
Búsqueda: nginx
Página: 1 (opcional)

Resultado:
{
  "matches": [...],
  "total": 1234567,
  "page": 1
}
```

**Ejemplos de búsquedas:**
- `nginx` - Servidores Nginx
- `apache` - Servidores Apache
- `ssh` - Servidores SSH abiertos
- `country:MX` - Dispositivos en México
- `port:443` - Dispositivos en puerto 443

### Opción 2: Información de IP 🖥️

```
IP: 8.8.8.8

Resultado:
{
  "ip": "8.8.8.8",
  "ports": [53],
  "hostnames": [...],
  "org": "Google",
  "country_code": "US",
  "data": [...]
}
```

### Opción 3: Mi IP Pública 🌐

```
Sin entrada necesaria

Resultado:
{
  "ip": "203.0.113.45"
}
```

### Opción 4: Contar Resultados 📊

```
Búsqueda: apache

Resultado:
{
  "total": 3456789,
  "matches": 100
}
```

## 🔍 Casos de Uso Ejemplos

### Reconocimiento de Seguridad

```
1. Buscar: "ssl.cert.subject.CN:example.com"
   → Encuentra certificados SSL de tu dominio

2. Buscar: "org:MyCompany"
   → Identifica dispositivos de tu empresa en internet

3. Buscar: "port:22 country:US"
   → Encuentra servidores SSH públicos en EE.UU.
```

### Análisis de Exposición

```
1. Buscar: "org:MiEmpresa ssh"
   → Verifica si tienes servidores SSH expuestos

2. Buscar: "org:MiEmpresa port:3306"
   → Identifica bases de datos MySQL expuestas

3. Buscar: "hostname:*.miempresa.com"
   → Encuentra subdominios indexados en Shodan
```

### Inteligencia de Amenazas

```
1. Buscar: "product:Apache http.status:500"
   → Encuentra servidores que dan errores

2. Buscar: "ssl.cert.subject.O:CompetitorName"
   → Analiza infraestructura de competidores
```

## 🐛 Solución de Problemas

### Problema: "API Key no configurada"

**Solución:**
1. Abre `Program.cs`
2. Reemplaza `YOUR_SHODAN_API_KEY_HERE` con tu clave
3. Guarda el archivo
4. Ejecuta de nuevo

### Problema: "Error al conectar con la API"

**Soluciones posibles:**
- Verifica tu conexión a internet
- Comprueba que tu API Key sea válida
- Verifica los límites de tu suscripción en Shodan
- La API de Shodan podría estar offline

### Problema: ".NET 10.0 no encontrado"

**Solución:**
```bash
# Verifica tu versión de .NET
dotnet --version

# Descarga .NET 10.0 desde https://dotnet.microsoft.com
# Reinicia tu terminal/IDE
```

### Problema: "La aplicación se abre y cierra inmediatamente"

**Solución:**
- Ejecuta desde terminal en lugar del IDE
- Verifica que no haya errores durante la compilación
- Comprueba que tengas .NET correctamente instalado

## 📚 Ejemplos de Código

### Usar el cliente directamente

```csharp
var client = new ShodanClient("tu_api_key");

// Buscar
var results = await client.SearchAsync("nginx");
Console.WriteLine(ShodanClient.FormatJson(results));

// Info de IP
var ipInfo = await client.HostAsync("8.8.8.8");
Console.WriteLine(ShodanClient.FormatJson(ipInfo));

// Mi IP
var myIp = await client.MyIPAsync();
Console.WriteLine(ShodanClient.FormatJson(myIp));

// Contar
var count = await client.CountAsync("apache");
Console.WriteLine(ShodanClient.FormatJson(count));
```

## 🔐 Seguridad

⚠️ **Importante:**

- **NO commits tu API Key** al repositorio git
- Usa `git ignore` para archivos `.env`
- Si expones tu clave, cámbiala inmediatamente en Shodan
- Considera usar variables de entorno en producción

## 📊 Límites de API

El plan gratuito de Shodan incluye:
- ✅ Búsquedas limitadas
- ✅ Consultas de IP limitadas
- ✅ Acceso a funciones básicas

Para más información, visita: https://shodan.io/pricing

## 🤝 Contribuciones

Este es un proyecto educativo. Si tienes mejoras:
1. Crea una rama
2. Realiza tus cambios
3. Comparte tu feedback

## 📖 Documentación Oficial

- **Shodan API Docs**: https://shodan.readthedocs.io/
- **Shodan Main**: https://www.shodan.io/
- **Account Shodan**: https://account.shodan.io/

## 📄 Licencia

Este proyecto es de uso educativo y de prueba.

## 👨‍💻 Requisitos de Desarrollo

- **Lenguaje**: C#
- **Framework**: ASP.NET Core / .NET 10.0
- **Runtime**: .NET 10.0
- **IDE recomendado**: JetBrains Rider

## ✅ Estado del Proyecto

| Componente | Estado |
|-----------|--------|
| ShodanClient | ✅ Completo |
| ShodanMenu | ✅ Completo |
| SearchAsync | ✅ Funcional |
| HostAsync | ✅ Funcional |
| MyIPAsync | ✅ Funcional |
| CountAsync | ✅ Funcional |
| UI/UX | ✅ Mejorado |
| Documentación | ✅ Completa |

---

**Versión**: 1.0  
**Última actualización**: Marzo 2026  
**Estado**: ✅ Listo para producción

