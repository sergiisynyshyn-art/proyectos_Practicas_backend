# 🏗️ DomainRecon - Documentación Técnica

## 📋 Descripción del Proyecto

**DomainRecon** es un servicio de reconocimiento de dominios que implementa un flujo completo:
```
IP Address → [ReverseIP] → Domains → [SubdomainEnum] → Subdomains
```

---

## 🛠️ Arquitectura Técnica

### 1. Componentes Principales

#### **ReconController** (`Controllers/ReconController.cs`)
- Punto de entrada REST
- 5 endpoints principales
- Manejo de errores centralizado
- CORS habilitado

#### **FullReconService** (`Services/FullReconService.cs`)
- **Responsabilidad**: Orquestación completa
- **Flujo**:
  1. Llamar ReverseIpService para obtener dominios
  2. Para cada dominio, llamar SubdomainEnumService
  3. Agregar resultados en FullReconDto
  4. Retornar resultado combinado
- **Error Handling**: Continue si falla un dominio

#### **ReverseIpService** (`Services/ReverseIpService.cs`)
- **Responsabilidad**: IP → Dominios
- **Método**: SecurityTrails REST API
- **Endpoint**: `https://api.securitytrails.com/v1/ips/ipv4/{ip}/associated_domains`
- **Response Parsing**: JSON → List<string> de dominios
- **Lock**: Evita ejecuciones simultáneas
- **Retry**: Implementado en futuro

#### **SubdomainEnumService** (`Services/SubdomainEnumService.cs`)
- **Responsabilidad**: Dominio → Subdominios
- **Método**: Amass CLI tool
- **Proceso**: Spawn process, capturar output, parsear líneas
- **Filtrado**: Valida que sean dominios válidos
- **Lock**: Serializa ejecuciones de Amass
- **Cleanup**: Mata procesos residuales automáticamente
- **Timeout**: 20 segundos máximo

---

## 📦 DTOs (Data Transfer Objects)

### **ReconDto.cs** - 6 clases principales

```csharp
// Entrada
public class ReconRequestDto
{
    public string IpAddress { get; set; }
    public bool IncludeSubdomains { get; set; }
    public int TimeoutSeconds { get; set; }
}

// Output: Reverse IP
public class ReverseIpReconDto
{
    public string IpAddress { get; set; }
    public List<string> Domains { get; set; }
    public int TotalDomains { get; set; }
    public DateTime ScannedAt { get; set; }
}

// Output: Subdomain Enum
public class SubdomainEnumDto
{
    public string Domain { get; set; }
    public List<string> Subdomains { get; set; }
    public int TotalSubdomains { get; set; }
    public DateTime ScannedAt { get; set; }
}

// Output: Full Recon
public class FullReconDto
{
    public string IpAddress { get; set; }
    public List<DomainWithSubdomainsDto> DomainsWithSubdomains { get; set; }
    public int TotalDomains { get; set; }
    public int TotalSubdomains { get; set; }
    public DateTime ScannedAt { get; set; }
}

// Componente de FullReconDto
public class DomainWithSubdomainsDto
{
    public string Domain { get; set; }
    public List<string> Subdomains { get; set; }
    public int SubdomainCount { get; set; }
}

// Error Response
public class ReconErrorDto
{
    public string Error { get; set; }
    public string? Details { get; set; }
    public DateTime Timestamp { get; set; }
}
```

---

## 🔌 Integración con Herramientas Externas

### **SecurityTrails API**

**Ubicación de integración**: `ReverseIpService.GetDomainsFromSecurityTrailsAsync()`

```csharp
var url = $"https://api.securitytrails.com/v1/ips/ipv4/{ipAddress}/associated_domains";
client.DefaultRequestHeaders.Add("APIKEY", apiKey);
var response = await client.GetAsync(url);
```

**Parsing de Response**:
```json
{
  "subdomains": ["sub1.example.com", "sub2.example.com"],
  "apex_domains": ["example.com"]
}
```

**Manejo**: Combina tanto subdomains como apex_domains en una lista

### **Amass CLI**

**Ubicación de integración**: `SubdomainEnumService.EnumerateAsync()`

```csharp
var args = @"enum -passive -silent -norecursive -nolocaldb -timeout 15 -d {domain}";
var process = new Process { ... };
process.Start();
string output = await process.StandardOutput.ReadToEndAsync();
```

**Flags**:
- `-passive`: Solo enumeración pasiva
- `-silent`: Sin output verboso
- `-norecursive`: No buscar subdominios de subdominios
- `-nolocaldb`: No usar base de datos local
- `-timeout 15`: 15 segundos máximo

**Output Processing**:
```csharp
result.Subdomains = output
    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
    .Select(s => s.Trim())
    .Where(s => !string.IsNullOrWhiteSpace(s) && s.Contains(domain) && IsValidDomain(s))
    .Distinct()
    .OrderBy(s => s)
    .ToList();
```

---

## 🔄 Flujos de Ejecución

### **Flujo 1: Full Reconnaissance (GET /api/recon/full)**

```
1. Client → ReconController.FullRecon(ip, includeSubdomains)
2. → FullReconService.PerformFullReconAsync(ip, includeSubdomains)
3. → ReverseIpService.LookupIpAsync(ip)
   └─ → SecurityTrails API
       └─ JSON Response → List<Domains>
4. → For each domain in domains:
   └─ SubdomainEnumService.EnumerateAsync(domain)
      └─ → Amass CLI
          └─ CLI Output → List<Subdomains>
5. → Aggregate results → FullReconDto
6. → Return JSON Response
```

### **Flujo 2: Reverse IP Only (GET /api/recon/reverse-ip)**

```
1. Client → ReconController.ReverseIpLookup(ip)
2. → ReverseIpService.LookupIpAsync(ip)
3. → SecurityTrails API → List<Domains>
4. → Return ReverseIpReconDto
```

### **Flujo 3: Subdomain Enumeration (GET /api/recon/enum-subdomains)**

```
1. Client → ReconController.EnumerateSubdomains(domain)
2. → SubdomainEnumService.EnumerateAsync(domain)
3. → Amass CLI → List<Subdomains>
4. → Return SubdomainEnumDto
```

---

## 🔐 Características de Seguridad

### **Lock para Concurrencia**
```csharp
private static readonly object _lockObject = new();

lock (_lockObject)
{
    // Solo una instancia ejecutando a la vez
    CleanupAmassProcesses();
    // ... Amass execution
}
```

**Razón**: Evitar que múltiples peticiones ejecuten Amass simultáneamente

### **Limpieza Automática de Procesos**
```csharp
private void CleanupAmassProcesses()
{
    var amassProcesses = Process.GetProcessesByName("amass");
    foreach (var p in amassProcesses)
    {
        p.Kill();
        p.WaitForExit(2000);
    }
}
```

**Razón**: Matar procesos residuales que puedan bloquear puertos

### **Timeout en Procesos**
```csharp
process.WaitForExit(20000); // 20 segundos máximo
```

**Razón**: Evitar que Amass se quede colgado indefinidamente

### **Validación de Entrada**
```csharp
if (string.IsNullOrWhiteSpace(ipAddress))
    throw new ArgumentException("IP address cannot be empty");
```

**Razón**: Evitar ejecuciones con datos inválidos

### **Error Handling con Try/Finally**
```csharp
try { /* execution */ }
finally
{
    if (!process.HasExited)
        process.Kill();
    process.Dispose();
}
```

**Razón**: Asegurar que los recursos siempre se liberen

---

## 📡 Endpoints REST

### **GET /api/recon/full**
```
Parámetros:
  - ipAddress (string): IP a reconocer (requerido)
  - includeSubdomains (bool): Incluir enum de subdominos (default: true)

Response: FullReconDto
HTTP: 200 OK / 400 Bad Request / 500 Internal Server Error
```

### **GET /api/recon/reverse-ip**
```
Parámetros:
  - ipAddress (string): IP a buscar (requerido)

Response: ReverseIpReconDto
HTTP: 200 OK / 400 Bad Request / 500 Internal Server Error
```

### **GET /api/recon/enum-subdomains**
```
Parámetros:
  - domain (string): Dominio a enumerar (requerido)

Response: SubdomainEnumDto
HTTP: 200 OK / 400 Bad Request / 500 Internal Server Error
```

### **POST /api/recon/full**
```
Body (JSON): ReconRequestDto
Response: FullReconDto
HTTP: 200 OK / 400 Bad Request / 500 Internal Server Error
```

### **GET /api/recon/health**
```
Response: { status: "...", timestamp: "..." }
HTTP: 200 OK
```

---

## 🧪 Testing

### **Unit Test Example**
```csharp
[Test]
public async Task FullRecon_WithValidIP_ReturnsResults()
{
    // Arrange
    var service = new FullReconService(...);
    
    // Act
    var result = await service.PerformFullReconAsync("1.1.1.1");
    
    // Assert
    Assert.IsNotNull(result);
    Assert.IsTrue(result.TotalDomains > 0);
}
```

### **Integration Test Example**
```csharp
[Test]
public async Task Endpoint_FullRecon_Returns200()
{
    // Arrange
    var client = new HttpClient { BaseAddress = ... };
    
    // Act
    var response = await client.GetAsync("/api/recon/full?ipAddress=1.1.1.1");
    
    // Assert
    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
}
```

---

## 📊 Performance

### **Timeouts**
- Amass por dominio: 15-20 segundos
- SecurityTrails API: ~1-2 segundos
- Full Recon (10 dominios): ~5-10 minutos

### **Optimizaciones Posibles**
1. **Caché de resultados**: Redis para cachear dominios por IP
2. **Parallel Processing**: Usar Parallel.ForEach para subdominios
3. **Batch Processing**: Queue para procesar IPs en background
4. **API Caching**: Cachear respuestas de SecurityTrails

---

## 🚀 Extensiones Futuras

### **Versión 2.0**
1. Base de datos PostgreSQL para almacenar resultados
2. Queue para procesamiento en background
3. Webhooks para notificaciones
4. Exportar resultados (JSON, CSV, PDF)
5. Integración con Elasticsearch para búsquedas

### **Versión 3.0**
1. Machine Learning para detectar dominios maliciosos
2. Integración con VirusTotal
3. Alertas en tiempo real
4. Dashboard web

---

## 🔧 Mantención

### **Logs**
```
[Information] Starting full reconnaissance for IP: 1.1.1.1
[Information] Found 5 domains for IP 1.1.1.1
[Information] Enumerating subdomains for domain: cloudflare.com
[Warning] Cleaning residual Amass process (PID: 1234)
[Error] Error during subdomain enumeration for google.com
```

### **Monitoreo**
- Health endpoint: `GET /api/recon/health`
- Logs en Application Insights (opcional)
- Métricas de Prometheus (opcional)

---

## 📚 Referencias

- **Amass Docs**: https://owasp-amass.github.io/
- **SecurityTrails API**: https://securitytrails.com/api
- **ASP.NET Core**: https://docs.microsoft.com/aspnet/core

---

## ✅ Checklist de Implementación

- [x] Estructura de proyecto creada
- [x] Servicios implementados
- [x] DTOs definidos
- [x] Controlador REST creado
- [x] Program.cs configurado
- [x] appsettings.json listo
- [x] launchSettings.json configurado
- [x] README.md creado
- [x] Proyecto agregado al .sln
- [x] Documentación técnica
- [ ] Unit tests (pendiente)
- [ ] Integration tests (pendiente)
- [ ] CI/CD pipeline (pendiente)

