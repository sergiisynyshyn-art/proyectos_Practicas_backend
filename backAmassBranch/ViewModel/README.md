# ViewModel - Shared DTOs

Este proyecto es una **librería de clases** (Class Library) que centraliza todos los DTOs utilizados para la comunicación entre los servicios de scanning:
- **Nmap** (Descubrimiento de hosts)
- **HttpX** (Enumeración web)
- **OpenVas** (Orquestador de escaneos)

## Estructura

```
ViewModel/
├── Nmap/
│   └── NmapDtos.cs
│       ├── NmapScanRequestDto
│       ├── NmapScanResponseDto
│       ├── DiscoveredHostDto
│       └── DiscoveredPortDto
│
├── HttpX/
│   └── HttpxDtos.cs
│       └── HttpxResponseDto
│
└── OpenVas/
    └── OpenVasDtos.cs
        ├── FullScanRequestDto
        ├── FullScanResponseDto
        ├── NmapPhaseResultDto
        ├── HttpxPhaseResultDto
        ├── OpenVasPhaseResultDto
        ├── NmapHostDto
        ├── NmapPortDto
        ├── HttpxResultDto
        └── DiscoveryResultDto
```

## Uso

### En Nmap
```csharp
using ViewModel.Nmap;

// Importa automáticamente NmapScanRequestDto, NmapScanResponseDto, etc.
```

### En HttpX
```csharp
using ViewModel.HttpX;

// Importa automáticamente HttpxResponseDto
```

### En OpenVas
```csharp
using ViewModel.OpenVas;

// Importa automáticamente todos los DTOs de OpenVas
```

## Referencias en .csproj

Los proyectos que usan ViewModel deben agregar:

```xml
<ItemGroup>
    <ProjectReference Include="../ViewModel/ViewModel.csproj" />
</ItemGroup>
```

### Proyectos que incluyen ViewModel:
- ✅ Nmap/Nmap.csproj
- ✅ HttpXApi/HttpXApi.csproj
- ✅ OpenVas/OpenVas.csproj

## Razones para centralizar DTOs

1. **Single Source of Truth** - Un único lugar para definir los contratos
2. **Evitar Duplicación** - No hay DTOs duplicados en múltiples proyectos
3. **Fácil Mantenimiento** - Cambios en un DTO se reflejan automáticamente
4. **Versionado** - Cambios en la API se gestionan centralizadamente
5. **Type Safety** - El compilador asegura que los tipos coincidan

## Notas Importantes

- **NO es un proyecto web** - Es una Class Library pura
- **Sin dependencias externas** - Solo .NET Framework
- **Sin controller** - Solo DTOs/ViewModels
- **Sin Program.cs** - Solo documentación en Program.cs

## Compilación

```bash
cd ViewModel
dotnet build
```

Será incluido automáticamente en el build de los proyectos que lo referencian.

