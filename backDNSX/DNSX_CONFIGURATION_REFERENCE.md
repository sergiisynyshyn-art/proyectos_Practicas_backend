# Configuración de DnsxResolver - Guía de Referencia Interna

## Estructura Actual

### 1. **DnsxSettings** (Configuración centralizada)
**Archivo**: `DnsX/Configuration/DnsxSettings.cs`

```csharp
public class DnsxSettings
{
    public string ResolversFilePath { get; set; } = "resolvers.txt";
    public int TimeoutSeconds { get; set; } = 30;
}
```

### 2. **DnsxResolver** (Lógica de resolución)
**Archivo**: `DnsX/Services/DnsxResolver.cs`

Dos constructores:
- **Constructor con DI (Recomendado para API)**:
  ```csharp
  public DnsxResolver(DnsxSettings settings)
  ```
  - Recibe `DnsxSettings` desde `appsettings.json`
  - Usado por controladores HTTP

- **Constructor manual (Útil para testing y consola)**:
  ```csharp
  public DnsxResolver(string? resolversFilePath = null, int timeoutSeconds = 30)
  ```
  - Parámetros opcionales con valores por defecto

### 3. **Configuración en appsettings.json**
**Archivos**:
- `DnsX/appsettings.json` (producción)
- `DnsX/appsettings.Development.json` (desarrollo)

**Ejemplo**:
```json
{
  "DnsxSettings": {
    "ResolversFilePath": "resolvers.txt",
    "TimeoutSeconds": 30
  }
}
```

### 4. **Registro en contenedor DI**
**Archivo**: `DnsX/Program.cs`

```csharp
var dnsxSettings = new DnsxSettings();
builder.Configuration.GetSection("DnsxSettings").Bind(dnsxSettings);

builder.Services.AddSingleton(dnsxSettings);
builder.Services.AddSingleton<DnsxResolver>();
```

---

## Dónde Configurar resolvers.txt

### Opción A: archivo `appsettings.json` (RECOMENDADO)

**Producción** (`appsettings.json`):
```json
"DnsxSettings": {
  "ResolversFilePath": "resolvers.txt"
}
```

**Desarrollo** (`appsettings.Development.json`):
```json
"DnsxSettings": {
  "ResolversFilePath": "resolvers.txt"
}
```

### Opción B: Ruta absoluta (Windows)

```json
"DnsxSettings": {
  "ResolversFilePath": "C:\\etc\\dnsx\\resolvers.txt"
}
```

### Opción C: Ruta absoluta (Linux/Docker)

```json
"DnsxSettings": {
  "ResolversFilePath": "/etc/dnsx/resolvers.txt"
}
```

### Opción D: Ruta relativa a carpeta específica

```json
"DnsxSettings": {
  "ResolversFilePath": "config/resolvers.txt"
}
```

---

## Uso en Controladores

**Archivo**: `DnsX/Controllers/PtrController.cs`

```csharp
[ApiController]
[Route("api/[controller]")]
public class PtrController : ControllerBase
{
    private readonly DnsxResolver _resolver;

    public PtrController(DnsxResolver resolver, ILogger<PtrController> logger)
    {
        _resolver = resolver; // Inyectado automáticamente con DnsxSettings
    }

    [HttpGet("resolve/{ip}")]
    public async Task<IActionResult> ResolvePtr(string ip)
    {
        var result = await _resolver.ResolvePtrAsync(ip);
        return Ok(result);
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
        var settings = HttpContext.RequestServices.GetRequiredService<DnsxSettings>();
        return Ok(new
        {
            resolversFilePath = settings.ResolversFilePath,
            timeoutSeconds = settings.TimeoutSeconds
        });
    }
}
```

**Endpoints disponibles**:
- `GET /api/ptr/resolve/{ip}` → Resuelve PTR para una IP
- `GET /api/ptr/health` → Verifica estado y configuración actual

---

## Uso en Consola (Modo DNSX_CONSOLE_TEST)

**Archivo**: `DnsX/DnsxConsoleTest.cs`

```csharp
var resolversPath = args.Length > 0 ? args[0] : "resolvers.txt";
var resolver = new DnsxResolver(resolversPath);
var result = await resolver.ResolvePtrAsync(ip);
```

---

## Cómo Ejecutar

### API Web (Producción/Desarrollo)
```powershell
dotnet run --project "DnsX\DnsX.csproj"
```

### Modo Consola (Testing)
```powershell
dotnet run --project "DnsX\DnsX.csproj" -p:DefineConstants=DNSX_CONSOLE_TEST --no-launch-profile
```
Con ruta personalizada:
```powershell
dotnet run --project "DnsX\DnsX.csproj" -p:DefineConstants=DNSX_CONSOLE_TEST --no-launch-profile -- "C:\custom\path\resolvers.txt"
```

---

## Manejo de Errores

| Error | Causa | Solución |
|-------|-------|----------|
| `ERROR: No se encontro el archivo de resolvers` | Archivo no existe en ruta configurada | Verificar `ResolversFilePath` en `appsettings.json` |
| `ERROR: 'dnsx' no esta instalado` | `dnsx` no está en PATH | Instalar dnsx o agregar a PATH |
| `ERROR: dnsx agoto el timeout` | Ejecución tardó más que `TimeoutSeconds` | Aumentar `TimeoutSeconds` en `appsettings.json` |
| `ERROR: La IP proporcionada no es valida` | IP con formato incorrecto | Validar IP (ej: 8.8.8.8) |

---

## Resumen

1. **Editar** `appsettings.json` o `appsettings.Development.json`
2. **Cambiar** `ResolversFilePath` a la ruta deseada
3. **Cambiar** `TimeoutSeconds` si es necesario
4. **Ejecutar** API o consola
5. **Verificar** con endpoint `/api/ptr/health` (solo API)


