# Backend - Vulnerability Scanner

## Descripción
Backend desarrollado en .NET 10 con C# y Entity Framework Core para gestionar escaneos de vulnerabilidades, incluyendo CVEs, CPEs, targets y hallazgos.

## Requisitos
- .NET 10 SDK
- SQL Server (LocalDB o versión completa)
- Visual Studio 2022 o Rider

## Configuración

### 1. Instalar dependencias
```bash
cd BackEnd
dotnet restore
```

### 2. Configurar la base de datos
En `appsettings.json`, actualiza la cadena de conexión según tu entorno:

```json
"ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=VulnerabilityScanner;Trusted_Connection=true;Encrypt=false;"
}
```

### 3. Crear la base de datos
Opción 1 - Con Entity Framework Migrations:
```bash
dotnet ef migrations add InitialCreate
dotnet ef database update
```

Opción 2 - Con el script SQL:
Ejecuta `create_database.sql` en SQL Server Management Studio

### 4. Ejecutar la aplicación
```bash
dotnet run
```

La API estará disponible en: `https://localhost:7000`

## Endpoints de la API

### Autenticación (Usuarios)
- `POST /api/usuarios/register` - Registrar nuevo usuario
- `POST /api/usuarios/login` - Login de usuario
- `GET /api/usuarios/{id}` - Obtener datos del usuario
- `PUT /api/usuarios/{id}` - Actualizar usuario
- `DELETE /api/usuarios/{id}` - Eliminar usuario

### Scans
- `GET /api/scans/usuario/{usuarioId}` - Obtener scans de un usuario
- `GET /api/scans/{id}` - Obtener detalles de un scan
- `POST /api/scans` - Crear nuevo scan (requiere usuarioId en query)
- `PUT /api/scans/{id}` - Actualizar scan
- `DELETE /api/scans/{id}` - Eliminar scan

### Target Usuario
- `GET /api/targetusuarios/scan/{scanId}` - Obtener targets de un scan
- `GET /api/targetusuarios/{id}` - Obtener detalles de un target usuario
- `POST /api/targetusuarios` - Crear target usuario (requiere scanId en query)
- `PUT /api/targetusuarios/{id}` - Actualizar target usuario
- `DELETE /api/targetusuarios/{id}` - Eliminar target usuario

### Ejecuciones
- `GET /api/ejecuciones/scan/{scanId}` - Obtener ejecuciones de un scan
- `GET /api/ejecuciones/{id}` - Obtener detalles de una ejecución
- `POST /api/ejecuciones` - Crear nueva ejecución
- `DELETE /api/ejecuciones/{id}` - Eliminar ejecución

### Targets (Resultados)
- `GET /api/targets/ejecucion/{ejecucionId}` - Obtener targets de una ejecución
- `GET /api/targets/{id}` - Obtener detalles de un target
- `POST /api/targets` - Crear nuevo target
- `PUT /api/targets/{id}` - Actualizar target
- `DELETE /api/targets/{id}` - Eliminar target

### Open Ports
- `GET /api/openports/target/{targetId}` - Obtener puertos abiertos de un target
- `GET /api/openports/{id}` - Obtener detalles de un puerto
- `POST /api/openports` - Crear puerto abierto (requiere targetId en query)
- `PUT /api/openports/{id}` - Actualizar puerto
- `DELETE /api/openports/{id}` - Eliminar puerto

### CPE (Common Platform Enumeration)
- `GET /api/cpes` - Obtener todos los CPEs
- `GET /api/cpes/{id}` - Obtener detalles de un CPE
- `POST /api/cpes` - Crear nuevo CPE
- `PUT /api/cpes/{id}` - Actualizar CPE
- `DELETE /api/cpes/{id}` - Eliminar CPE

### CVE (Common Vulnerabilities and Exposures)
- `GET /api/cves` - Obtener todos los CVEs
- `GET /api/cves/{id}` - Obtener detalles de un CVE
- `POST /api/cves` - Crear nuevo CVE
- `PUT /api/cves/{id}` - Actualizar CVE
- `DELETE /api/cves/{id}` - Eliminar CVE

### CVE-CPE Relations
- `GET /api/cvecpes/cpe/{cpeId}` - Obtener CVEs asociados a un CPE
- `GET /api/cvecpes/cve/{cveId}` - Obtener CPEs asociados a un CVE
- `POST /api/cvecpes` - Crear relación CVE-CPE (requiere cveId y cpeId en query)
- `DELETE /api/cvecpes` - Eliminar relación CVE-CPE (requiere cveId y cpeId en query)

### Hallazgos (Vulnerabilities Found)
- `GET /api/hallazgos/target/{targetId}` - Obtener hallazgos de un target
- `POST /api/hallazgos` - Crear nuevo hallazgo (requiere targetId en query)
- `PUT /api/hallazgos` - Actualizar hallazgo (requiere targetId y cpeId en query)
- `DELETE /api/hallazgos` - Eliminar hallazgo (requiere targetId y cpeId en query)

## Estructura del Proyecto

```
BackEnd/
├── Controllers/          # Controladores de la API
├── Models/              # Entidades de base de datos
├── DTOs/                # Data Transfer Objects
├── Services/            # Servicios de negocio
├── Data/                # Contexto de base de datos
├── Program.cs           # Configuración de la aplicación
├── appsettings.json     # Configuración de la aplicación
└── create_database.sql  # Script SQL de creación de BD
```

## Seguridad

- Las contraseñas se hash con BCrypt
- Los tokens son cadenas aleatorias de 32 caracteres generadas automáticamente
- CORS habilitado para permitir conexiones desde el frontend

## Modelos de Datos

### Usuario
- id (Guid)
- name (string)
- email (string, único)
- password (string, hasheado)
- token (string, aleatorio de 32 caracteres)

### Scan
- id (Guid)
- id_usuario (Guid, FK)
- periodo (int)

### TargetUsuario
- id (Guid)
- id_scan (Guid, FK)
- clave (string)
- host (string)
- ip (string)
- discovery (bool)

### Ejecucion
- id (Guid)
- id_scan (Guid, FK)
- fecha_scan (DateTime)

### Target
- id (Guid)
- id_ejecucion (Guid, FK)
- id_padre (Guid, FK nullable)
- discovery_targets_domains (string)
- discovery_targets_ip (string)

### OpenPort
- id (Guid)
- id_targets (Guid, FK)
- ip_ports (string)

### CPE
- id (Guid)
- vendor (string)
- nombre_producto (string)
- version (string)
- url_cpe (string)

### CVE
- id (Guid)
- codigo (string)
- score_cvss (decimal)
- severidad (string)
- fecha_publicacion (date)
- descripcion (string)

### CVE_CPE
- id_cve (Guid, FK)
- id_cpe (Guid, FK)

### Hallazgo
- id_targets (Guid, FK)
- id_cpe (Guid, FK)
- herramientas (string)

## Notas Importantes

1. El token no es JWT, son caracteres aleatorios de 32 caracteres
2. El token se regenera en cada login
3. Las contraseñas se hashean con BCrypt por seguridad
4. CORS está habilitado para permitir solicitudes desde cualquier origen
5. Las eliminaciones en cascada están configuradas para mantener la integridad referencial

## Troubleshooting

### Error de conexión a la base de datos
- Verifica que SQL Server esté ejecutándose
- Comprueba la cadena de conexión en appsettings.json
- Para LocalDB, la cadena podría ser: `Server=(localdb)\\mssqllocaldb;Database=VulnerabilityScanner;Trusted_Connection=true;`

### Error al crear migrations
```bash
dotnet ef migrations add InitialCreate --project BackEnd
dotnet ef database update --project BackEnd
```

### Puerto en uso
Si el puerto 7000 está en uso, modifica `launchSettings.json`:
```json
"applicationUrl": "https://localhost:7001;http://localhost:5001"
```

