#!/usr/bin/env pwsh

<#
.SYNOPSIS
Script para testear el fix de escaneos que se autocompletaban

.DESCRIPTION
Crea un escaneo de prueba y monitorea su progreso para verificar que:
1. El escaneo no se completa instantáneamente
2. Se muestra el estado correcto ("error" sin Docker)
3. Los logs muestran los errores apropiadamente

.EXAMPLE
.\test-scan-fix.ps1 -UserId "00000000-0000-0000-0000-000000000001" -Token "tu.jwt.token"
#>

param(
    [Parameter(Mandatory=$true)]
    [string]$UserId,
    
    [Parameter(Mandatory=$true)]
    [string]$Token,
    
    [string]$BackendUrl = "http://localhost:5000",
    [string]$ScanName = "Test Autocomplete Fix $(Get-Date -Format 'yyyy-MM-dd HHmmss')"
)

$ErrorActionPreference = "Continue"

# Colores para output
$colors = @{
    Success = "Green"
    Error = "Red"
    Info = "Cyan"
    Warning = "Yellow"
}

function Write-Info {
    param([string]$Message)
    Write-Host "ℹ️ $Message" -ForegroundColor $colors.Info
}

function Write-Success {
    param([string]$Message)
    Write-Host "✅ $Message" -ForegroundColor $colors.Success
}

function Write-Error {
    param([string]$Message)
    Write-Host "❌ $Message" -ForegroundColor $colors.Error
}

function Write-Warning {
    param([string]$Message)
    Write-Host "⚠️  $Message" -ForegroundColor $colors.Warning
}

# Headers
$headers = @{
    "Authorization" = "Bearer $Token"
    "Content-Type" = "application/json"
}

Write-Info "═══════════════════════════════════════════════════════"
Write-Info "Test: Escaneo Autocomplete Fix"
Write-Info "═══════════════════════════════════════════════════════"
Write-Info "UserId: $UserId"
Write-Info "Backend: $BackendUrl"
Write-Info "Nombre escaneo: $ScanName"
Write-Info ""

# 1. Crear escaneo
Write-Info "1️⃣  Creando nuevo escaneo..."

$scanBody = @{
    nombre = $ScanName
    periodo = 1
    targets = @(
        @{
            clave = "TEST-001"
            host = "example.com"
            ip = ""
            discovery = $true
        }
    )
} | ConvertTo-Json

try {
    $response = Invoke-WebRequest -Uri "$BackendUrl/api/scans/$UserId/full" `
        -Method POST `
        -Headers $headers `
        -Body $scanBody `
        -ContentType "application/json" `
        -ErrorAction Stop

    $scanData = $response.Content | ConvertFrom-Json
    $scanId = $scanData.scan.id
    
    Write-Success "Escaneo creado: $scanId"
    Write-Info "  Nombre: $($scanData.scan.nombre)"
    Write-Info "  Estado: $($scanData.scan.estado)"
    Write-Info "  Targets: $($scanData.scan.totalTargets)"
}
catch {
    Write-Error "Error creando escaneo: $_"
    exit 1
}

Write-Info ""

# 2. Monitorear progreso
Write-Info "2️⃣  Monitoreando progreso del escaneo..."
Write-Info "Polling cada 2 segundos durante 30 segundos..."
Write-Info ""

$startTime = Get-Date
$maxDuration = 30  # segundos
$pollInterval = 2

$statusHistory = @()

while ((Get-Date) -lt $startTime.AddSeconds($maxDuration)) {
    try {
        $progressResponse = Invoke-WebRequest -Uri "$BackendUrl/api/scans/$scanId/progress" `
            -Method GET `
            -Headers $headers `
            -ContentType "application/json" `
            -ErrorAction Stop

        $progress = $progressResponse.Content | ConvertFrom-Json
        $timestamp = Get-Date -Format "HH:mm:ss"
        
        $statusEntry = @{
            Timestamp = $timestamp
            Estado = $progress.estado
            Fase = $progress.faseActual
            Progreso = $progress.progreso
            Error = $progress.mensajeError
        }
        $statusHistory += $statusEntry
        
        Write-Host "[$timestamp] Estado: $($progress.estado) | Fase: $($progress.faseActual) | Progreso: $($progress.progreso)%"
        
        if ($progress.mensajeError) {
            Write-Warning "  Error: $($progress.mensajeError)"
        }
        
        # Si está completado o en error, terminar
        if ($progress.estado -eq "completado" -or $progress.estado -eq "error") {
            Write-Info ""
            if ($progress.estado -eq "error") {
                Write-Warning "Escaneo terminó en ERROR (comportamiento esperado sin Docker)"
                Write-Info "Razón: $($progress.mensajeError)"
            } else {
                Write-Success "Escaneo completado"
            }
            break
        }
        
        Start-Sleep -Seconds $pollInterval
    }
    catch {
        Write-Error "Error consultando progreso: $_"
        Start-Sleep -Seconds $pollInterval
    }
}

Write-Info ""

# 3. Resumen
Write-Info "3️⃣  RESUMEN DEL TEST"
Write-Info "═══════════════════════════════════════════════════════"

$elapsed = (Get-Date) - $startTime
Write-Info "Tiempo total: $([Math]::Round($elapsed.TotalSeconds, 1)) segundos"
Write-Info "Número de polls: $($statusHistory.Count)"

if ($statusHistory.Count -gt 0) {
    $firstStatus = $statusHistory[0]
    $lastStatus = $statusHistory[-1]
    
    Write-Info ""
    Write-Info "Estado Inicial:"
    Write-Info "  Estado: $($firstStatus.Estado)"
    Write-Info "  Fase: $($firstStatus.Fase)"
    Write-Info "  Progreso: $($firstStatus.Progreso)%"
    
    Write-Info ""
    Write-Info "Estado Final:"
    Write-Info "  Estado: $($lastStatus.Estado)"
    Write-Info "  Fase: $($lastStatus.Fase)"
    Write-Info "  Progreso: $($lastStatus.Progreso)%"
    
    # Verificaciones
    Write-Info ""
    Write-Info "✓ Verificaciones:"
    
    # 1. No se completó instantáneamente
    if ($statusHistory.Count -gt 1) {
        Write-Success "El escaneo no se completó instantáneamente (hubo $($statusHistory.Count) actualizaciones)"
    } else {
        Write-Warning "Solo una actualización - podría haber completado demasiado rápido"
    }
    
    # 2. Estado es correcto
    if ($lastStatus.Estado -eq "error") {
        Write-Success "Estado final es 'error' (correcto sin Docker)"
    } elseif ($lastStatus.Estado -eq "completado") {
        Write-Success "Estado final es 'completado' (Docker está disponible)"
    } else {
        Write-Warning "Estado final inesperado: $($lastStatus.Estado)"
    }
    
    # 3. Hay mensaje de error si es necesario
    if ($lastStatus.Estado -eq "error") {
        if ($lastStatus.Error) {
            Write-Success "Hay mensaje de error: '$($lastStatus.Error)'"
        } else {
            Write-Warning "Estado es 'error' pero no hay mensaje"
        }
    }
}

Write-Info ""
Write-Info "═══════════════════════════════════════════════════════"
Write-Info "Test completado. ScanId: $scanId"
Write-Info "Verifica los logs del BackEnd para más detalles"
Write-Info ""

