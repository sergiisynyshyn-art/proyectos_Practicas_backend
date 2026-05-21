# Resumen de Cambios - Servicio Amass

## 🐛 Problema Identificado
El endpoint `/api/amass/enum?domain=google.com` devolvía lista vacía de subdominios.

## 🔍 Causas Raíz Encontradas

1. **AmassService defectuoso**: Leía línea por línea usando `ReadLineAsync()` en bucle while, lo que causaba deadlock cuando se intenta leer stderr simultáneamente
2. **Flags insuficientes**: El servicio original no usaba `-passive -silent -norecursive -nolocaldb` necesarios
3. **Configuración ignorada**: El appsettings.json definía una ruta que nunca se usaba
4. **Lógica en el controlador**: La lógica estaba duplicada en el controlador en lugar de usar el servicio

## ✅ Cambios Realizados

### 1. **AmassService.cs** (REFACTORIZADO)
**Cambios:**
- ✔️ Eliminar configuración de ruta, usar `amass` del PATH del sistema
- ✔️ Agregar flags correctos: `-passive -silent -norecursive -nolocaldb -timeout 10`
- ✔️ Cambiar lectura de output: usar `ReadToEndAsync()` en lugar de bucle `while`
- ✔️ Leer stderr completo antes de intentar leer stdout
- ✔️ Agregar validación del parámetro domain
- ✔️ Mejorar manejo de excepciones y logging

**Antes:**
```csharp
while (!process.StandardOutput.EndOfStream)
{
    var line = await process.StandardOutput.ReadLineAsync();
    result.Subdomains.Add(line.Trim());
}
var error = await process.StandardError.ReadToEndAsync();
```

**Después:**
```csharp
string output = await process.StandardOutput.ReadToEndAsync();
string error = await process.StandardError.ReadToEndAsync();
```

### 2. **AmassController.cs** (SIMPLIFICADO)
**Cambios:**
- ✔️ Eliminar lógica de Process duplicada
- ✔️ Usar `IAmassService` inyectado
- ✔️ Agregar validación del parámetro domain
- ✔️ Agregar manejo de excepciones con respuestas HTTP adecuadas
- ✔️ Agregar ILogger para debugging

### 3. **appsettings.json** (LIMPIADO)
**Cambios:**
- ✔️ Remover configuración de ruta Amass (no se usaba)
- ✔️ Reorganizar estructura para mejor legibilidad

### 4. **SETUP.md** (NUEVO)
**Creado:**
- ✔️ Guía completa para instalar Amass
- ✔️ Agregar al PATH del sistema (3 opciones)
- ✔️ Comandos de verificación
- ✔️ Ejemplos de uso de la API
- ✔️ Solución de problemas comunes

## 🚀 Próximos Pasos para Usar

### 1. Instalar Amass
```powershell
# Descargar desde: https://github.com/owasp-amass/amass/releases
# Y agregar al PATH del sistema (ver SETUP.md)
```

### 2. Verificar que está en PATH
```powershell
where amass
amass --help
```

### 3. Ejecutar la aplicación
```powershell
dotnet run
```

### 4. Probar el endpoint
```bash
curl "http://localhost:5226/api/amass/enum?domain=google.com"
```

### 5. Respuesta esperada
```json
{
  "domain": "google.com",
  "subdomains": [
    "mail.google.com",
    "accounts.google.com",
    "apis.google.com",
    ...
  ]
}
```

## 📋 Checklist de Verificación

- [ ] ¿Amass está descargado?
- [ ] ¿Amass está agregado al PATH?
- [ ] ¿Funciona `amass --help` en PowerShell?
- [ ] ¿Se compila sin errores?
- [ ] ¿El endpoint devuelve subdominios?

## ⚙️ Parámetros Ajustables

En `AmassService.cs`, línea con `args`:
- `-timeout 10`: Cambiar a 20, 30 para dominios complejos
- `-d {domain}`: El dominio es automático del parámetro
- Agregar `-ipv4 false` o `-ipv6 false` si no se necesitan esos registros

## 🔗 Referencias
- Documentación Amass: https://owasp-amass.github.io/
- GitHub: https://github.com/owasp-amass/amass

