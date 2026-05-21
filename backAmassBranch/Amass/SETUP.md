# Configuración de Amass

## Requisitos Previos

### 1. Descargar e Instalar Amass

- Descargar desde: https://github.com/owasp-amass/amass/releases
- Extraer el archivo `amass_windows_amd64.zip` (o la versión correspondiente)

### 2. Agregar Amass al PATH del Sistema

#### Opción A: Agregar manualmente (Recomendado)
1. Copiar la carpeta extraída a una ubicación permanente, ej:
   ```
   C:\Program Files\Amass\
   ```

2. Agregar esa ruta al PATH del sistema:
   - Presionar `Win + X` → Sistema
   - Buscar "Variables de entorno"
   - Click en "Editar variables de entorno del sistema"
   - Click en "Variables de entorno..."
   - En "Variables del sistema", seleccionar `Path` y click "Editar"
   - Click "Nuevo" y agregar: `C:\Program Files\Amass\`
   - OK → OK → OK

3. Reiniciar PowerShell/CMD y verificar:
   ```powershell
   amass --help
   ```

#### Opción B: Usar Chocolatey
```powershell
choco install amass
```

#### Opción C: Usar scoop
```powershell
scoop install amass
```

### 3. Verificar que Amass está en el PATH

```powershell
# Debe devolver la ruta de amass.exe
where amass

# Debe mostrar ayuda
amass --help
```

## Prueba de la API

Una vez instalado Amass y agregado al PATH:

```bash
# Test básico
curl "http://localhost:5226/api/amass/enum?domain=google.com"

# Response esperada:
{
  "domain": "google.com",
  "subdomains": [
    "mail.google.com",
    "accounts.google.com",
    ...
  ]
}
```

## Parámetros de Amass Utilizados

- `-passive`: Modo pasivo (sin activamente conectarse)
- `-silent`: Sin salida verbosa
- `-norecursive`: No buscar subdominios de subdominios
- `-nolocaldb`: No usar base de datos local
- `-timeout 10`: Timeout de 10 segundos
- `-d <domain>`: Dominio a enumerar

## Solución de Problemas

### "amass no se reconoce"
- Amass no está en el PATH o no se reinició PowerShell/CMD

### Subdomios vacíos
- Esperar unos segundos (el timeout es de 10s)
- Verificar que el dominio es válido
- Revisar logs en la consola de la aplicación

### Timeout
- Aumentar el valor del `-timeout` en `AmassService.cs`

