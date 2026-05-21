﻿# Importador NVD (CPE/CVE)

Este backend incluye una importacion masiva de catalogo NVD para poblar:

- `CPEs`
- `CVEs`
- relaciones `CVE_CPEs`

Tambien soporta un archivo JSON simple de mapeo `CPE -> [CVEs]`.

## Configuracion

En `appsettings.json` / `appsettings.Development.json`:

```json
"NvdImport": {
  "Enabled": true,
  "RunOnStartup": false,
  "Mode": "full",
  "IntervalHours": 24,
  "RequestDelayMs": 7000,
  "CveApiUrl": "https://services.nvd.nist.gov/rest/json/cves/2.0",
  "CpeApiUrl": "https://services.nvd.nist.gov/rest/json/cpes/2.0",
  "CveResultsPerPage": 2000,
  "CpeResultsPerPage": 10000,
  "LocalMappingFilePath": "",
  "CveSource": "",
  "ApiKey": ""
}
```

Notas:

- `RunOnStartup=true` lanza importacion al arrancar segun `Mode` (`full` o `cves`).
- `IntervalHours` define reimportacion periodica (si es `<= 0`, no programa ciclos).
- `ApiKey` se envia como header `apiKey` a NVD.
- Si `LocalMappingFilePath` existe, `ImportAll` prioriza ese archivo.
- Si `CveSource` tiene valor (ruta local o URL `http/https`), el import de CVE usa esa fuente en lugar de la API NVD.
- `CveSource` tambien puede pasarse por endpoint en cada ejecucion con `source=...`.

## Endpoints

- `GET /api/nvd-import/status`
- `POST /api/nvd-import/full`
- `POST /api/nvd-import/cves`
- `POST /api/nvd-import/cves?source=C:\\Users\\jorge.morgado\\Downloads\\cve.json`
- `POST /api/nvd-import/cves?source=https://example.com/cve.json`
- `POST /api/nvd-import/mapping-file?filePath=...`

## Formato mapping-file

Ejemplo:

```json
{
  "nginx:nginx:1.21.6": ["CVE-2021-41773", "CVE-2021-42013"],
  "apache:httpd:2.4.48": ["CVE-2021-41773"]
}
```

Cada clave se transforma a CPE 2.3: `cpe:2.3:a:vendor:product:version:*:*:*:*:*:*:*`.

## Flujo tecnico

1. Importa CPEs por paginas y hace upsert por `UrlCpe`.
2. Importa CVEs por API NVD o por archivo/URL y hace upsert por `Codigo`.
3. Resuelve relaciones CVE-CPE usando:
   - match exacto por `criteria` URI de NVD,
   - y fallback por `vendor/product/version` con rangos de version.
4. Sincroniza relaciones (agrega nuevas y limpia obsoletas por CVE procesado).

En modo mapping-file:

1. Carga CPEs desde claves `vendor:product:version`.
2. Carga CVEs por codigo con metadata minima (`N/A`, score `0`) si no existian.
3. Crea relaciones CVE-CPE faltantes.

## Verificacion rapida

```powershell
curl -X POST https://localhost:7094/api/nvd-import/cves?source=C:\Users\jorge.morgado\Downloads\cve.json
curl https://localhost:7094/api/nvd-import/status
curl -X POST https://localhost:7094/api/nvd-import/cves
```
