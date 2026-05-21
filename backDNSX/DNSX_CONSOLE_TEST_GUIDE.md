# 📋 Guía Rápida: DnsxConsoleTest

## Descripción
`DnsxConsoleTest` es una aplicación de consola para pruebas de resolución PTR usando `dnsx`. Permite consultar registros PTR (reverse DNS) para direcciones IP.

## Requisitos Previos
1. **dnsx instalado**: Descargar desde [projectdiscovery.io/dnsx](https://projectdiscovery.io/dnsx)
2. **Archivo resolvers.txt**: Debe existir en `DnsX/resolvers.txt` (ya incluido)
3. **.NET 6 o superior**: Para ejecutar la aplicación

## Cómo Probar

### Opción 1: Desde PowerShell (Recomendado)
```powershell
# Desde la raíz del proyecto backDNSX
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX

# Ejecutar la prueba con una IP
Write-Output "8.8.8.8" | dotnet run --project "DnsX\DnsX.csproj" -p:DefineConstants=DNSX_CONSOLE_TEST --no-launch-profile
```

### Opción 2: Desde el directorio de DnsX
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX

dotnet run -p:DefineConstants=DNSX_CONSOLE_TEST --no-launch-profile
# Luego escribir la IP en la consola cuando se pida
```

### Opción 3: Script de Prueba (test-dnsx-console.ps1)
```powershell
.\test-dnsx-console.ps1
```

## Salida Esperada

```
Ingresa una IP para resolver PTR: 
Resultado:
Ip: 8.8.8.8
PtrRecord: dns.google

RawOutput completo:
;; opcode: QUERY, status: NOERROR, id: 43584
;; flags: qr rd ra; QUERY: 1, ANSWER: 1, AUTHORITY: 0, ADDITIONAL: 1

;; OPT PSEUDOSECTION:
; EDNS: version 0; flags:; udp: 512

;; QUESTION SECTION:
;8.8.8.8.in-addr.arpa.  IN       PTR

;; ANSWER SECTION:
8.8.8.8.in-addr.arpa.   4402    IN      PTR     dns.google.
```

## Campos de Salida

- **Ip**: La dirección IP que se resolvió
- **PtrRecord**: El nombre de dominio (FQDN) asociado al PTR record (o `null` si no existe)
- **RawOutput**: La salida completa del comando dnsx en formato raw para debugging

## Ejemplos de Prueba

### Google DNS
```
IP: 8.8.8.8
Resultado esperado: dns.google
```

### Cloudflare DNS
```
IP: 1.1.1.1
Resultado esperado: one.one.one.one
```

### IP sin PTR
```
IP: 203.0.113.1
Resultado esperado: null
```

## Cómo Funciona Internamente

1. **DnsxConsoleTest.cs**: Lee la IP desde la consola y llama a `DnsxResolver`
2. **DnsxResolver.cs**: 
   - Valida la IP
   - Busca el archivo `resolvers.txt`
   - Encuentra y ejecuta el binario de `dnsx`
   - Pasa la IP por stdin
   - Captura y parsea la salida
   - Extrae el FQDN del PTR record
3. **DnsxResolveResult**: Devuelve un record con (Ip, PtrRecord, RawOutput)

## Archivos Clave

- `DnsX/DnsxConsoleTest.cs` - Punto de entrada de la prueba
- `DnsX/Services/DnsxResolver.cs` - Lógica principal de resolución
- `DnsX/resolvers.txt` - Lista de DNS resolvers a usar

## Compilación en Modo Prueba

```bash
# Solo compilar sin ejecutar
dotnet build "DnsX\DnsX.csproj" -p:DefineConstants=DNSX_CONSOLE_TEST
```

## Troubleshooting

### Error: "dnsx no esta instalado"
- Verificar que dnsx está en el PATH: `dnsx --version`
- Instalarlo desde: https://projectdiscovery.io/dnsx

### Error: "No se encontro el archivo de resolvers"
- Verificar que existe: `C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX\resolvers.txt`
- El archivo debe contener IPs de DNS resolvers (una por línea)

### Timeout
- Aumentar el timeout en `DnsxResolver` si la red es lenta
- Por defecto es 30 segundos

## Notas Técnicas

- **Sin dependencias externas**: Solo usa System.Diagnostics.Process
- **Compatible con .NET 6+**: Usa async/await moderno
- **Manejo de errores robusto**: Captura todos los casos de error comunes
- **Parsing inteligente**: Extrae el FQDN de la sección ANSWER de dnsx

