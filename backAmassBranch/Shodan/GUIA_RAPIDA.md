# 🔍 Guía Rápida - Aplicación Shodan en Consola

## 📋 Descripción
Aplicación de consola en C# (.NET 10.0) que integra la API de Shodan para realizar búsquedas de dispositivos, consultar IPs y obtener información de reconocimiento.

## 🚀 Requisitos
- .NET 10.0 o superior
- JetBrains Rider (o Visual Studio / Visual Studio Code)
- API Key de Shodan (obtén la tuya en https://account.shodan.io)

## 📁 Estructura del Proyecto

```
Shodan/
├── Program.cs                 # Punto de entrada - Validación y menú principal
├── Services/
│   └── ShodanClient.cs       # Cliente HTTP para la API de Shodan
├── UI/
│   └── ShodanMenu.cs         # Menú interactivo en consola
├── Shodan.csproj             # Configuración del proyecto
└── Properties/
    └── launchSettings.json    # Configuración de depuración
```

## 🔧 Configuración

### Paso 1: Obtener API Key
1. Accede a https://account.shodan.io
2. Inicia sesión o crea una cuenta
3. Copia tu API Key

### Paso 2: Configurar la clave en el proyecto
Abre `Program.cs` y reemplaza:
```csharp
const string ShodanApiKey = "YOUR_SHODAN_API_KEY_HERE";
```
Con tu API Key real:
```csharp
const string ShodanApiKey = "tu_clave_real_aqui";
```

## 🎮 Cómo ejecutar

### Desde terminal:
```bash
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Shodan
dotnet run
```

### Desde JetBrains Rider:
1. Abre el proyecto
2. Presiona `Shift+F10` (o usa el botón Run)

## 📖 Funciones disponibles

### 1. 🔎 Buscar dispositivos (search)
- **Entrada**: Query de búsqueda (ej: "nginx", "apache", "ssh")
- **Salida**: Lista de dispositivos encontrados en JSON
- **Ejemplo**: Buscar todos los servidores nginx públicos

### 2. 🖥️ Información de una IP (host)
- **Entrada**: Dirección IP (ej: "8.8.8.8", "1.1.1.1")
- **Salida**: Información detallada de la IP en JSON
- **Ejemplo**: Puertos abiertos, servicios, ubicación geográfica

### 3. 🌐 Mi IP Pública (myip)
- **Entrada**: Ninguna (solo presiona la opción)
- **Salida**: Tu dirección IP pública según Shodan
- **Uso**: Verificar cómo te ve Shodan desde internet

### 4. 📊 Contar resultados (count)
- **Entrada**: Query de búsqueda
- **Salida**: Número total de dispositivos encontrados
- **Ejemplo**: Contar cuántos servidores Apache existen

## 📝 Ejemplos de búsquedas útiles

```
nginx                    - Servidores Nginx
apache                   - Servidores Apache
ssh                      - Servidores SSH abiertos
ftp                      - Servidores FTP abiertos
country:US              - Dispositivos en Estados Unidos
port:443                - Dispositivos en puerto 443
http.status:200         - Respuestas HTTP exitosas
product:IIS             - Servidores IIS
os:Linux                - Dispositivos con Linux
```

## 🛠️ Clases principales

### ShodanClient
Cliente HTTP para consumir la API de Shodan.

**Métodos principales:**
```csharp
Task<JsonElement> SearchAsync(string query, int page = 1)
Task<JsonElement> HostAsync(string ipAddress)
Task<JsonElement> MyIPAsync()
Task<JsonElement> CountAsync(string query)
```

### ShodanMenu
Menú interactivo en consola con validación de entrada.

**Métodos:**
```csharp
Task ShowMenuAsync()                          // Muestra el menú principal
private async Task HandleSearchAsync()        // Opción de búsqueda
private async Task HandleHostAsync()          // Opción de información IP
private async Task HandleMyIPAsync()          // Opción de MI IP
private async Task HandleCountAsync()         // Opción de conteo
```

## 🐛 Solución de problemas

### "API Key no configurada"
- Verifica que hayas reemplazado `YOUR_SHODAN_API_KEY_HERE` en Program.cs
- Asegúrate de que tu clave sea válida

### "Error al conectar con la API de Shodan"
- Verifica tu conexión a internet
- Comprueba que tu API Key sea válida
- Algunos tipos de suscripción tienen límites

### "La aplicación se cierra sin mostrar nada"
- Ejecuta desde terminal para ver los mensajes de error
- Comprueba que tengas .NET 10.0 instalado: `dotnet --version`

## 🌐 Más información

- **Documentación oficial de Shodan**: https://shodan.readthedocs.io
- **API de Shodan**: https://api.shodan.io/
- **Cuenta de Shodan**: https://account.shodan.io

## 📄 Licencia
Este proyecto es de uso educativo.

---

**Última actualización**: Marzo 2026
**Versión**: 1.0
**Estado**: ✅ Funcional y listo para usar

