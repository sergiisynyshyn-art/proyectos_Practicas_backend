#!/usr/bin/env pwsh
# Script para ver el estado del escaneo en tiempo real

param(
    [Parameter(Mandatory=$true)]
    [string]$ScanId,
    
    [string]$BackendUrl = "http://localhost:5000",
    [string]$Token = ""
)

Write-Host "`n🔍 ESTADO DEL ESCANEO: $ScanId`n" -ForegroundColor Cyan

$headers = @{
    "Accept" = "application/json"
}

if ($Token) {
    $headers["Authorization"] = "Bearer $Token"
}

$url = "$BackendUrl/api/scans/$ScanId/progress"

try {
    $response = Invoke-RestMethod -Uri $url -Method Get -Headers $headers -SkipHttpErrorCheck

    if ($response) {
        Write-Host "╔════════════════════════════════════════════════════════════╗" -ForegroundColor Magenta
        Write-Host "║              INFORMACIÓN DEL ESCANEO                       ║" -ForegroundColor Magenta
        Write-Host "╚════════════════════════════════════════════════════════════╝" -ForegroundColor Magenta
        Write-Host ""
        
        Write-Host "Scan ID:" -ForegroundColor Yellow
        Write-Host "  $($response.scanId)" -ForegroundColor Green
        Write-Host ""
        
        Write-Host "Estado:" -ForegroundColor Yellow
        $estadoColor = switch ($response.estado) {
            "en_progreso" { "Yellow" }
            "completado" { "Green" }
            "error" { "Red" }
            "timeout" { "Red" }
            default { "White" }
        }
        Write-Host "  $($response.estado)" -ForegroundColor $estadoColor
        Write-Host ""
        
        Write-Host "Fase Actual:" -ForegroundColor Yellow
        Write-Host "  $($response.faseActual ?? 'Ninguna')" -ForegroundColor Cyan
        Write-Host ""
        
        Write-Host "Progreso:" -ForegroundColor Yellow
        $progreso = $response.progreso ?? 0
        $barra = "[" + ("█" * ($progreso / 5)) + ("░" * (20 - $progreso / 5)) + "]"
        Write-Host "  $barra $progreso%" -ForegroundColor Green
        Write-Host ""
        
        if ($response.mensajeError) {
            Write-Host "Error:" -ForegroundColor Yellow
            Write-Host "  $($response.mensajeError)" -ForegroundColor Red
            Write-Host ""
        }
        
        Write-Host "Tiempo:" -ForegroundColor Yellow
        Write-Host "  Inicio: $($response.fechaInicio)" -ForegroundColor Gray
        if ($response.fechaFin) {
            Write-Host "  Fin: $($response.fechaFin)" -ForegroundColor Gray
        }
        if ($response.duracion) {
            Write-Host "  Duración: $([Math]::Round($response.duracion, 2)) segundos" -ForegroundColor Gray
        }
        Write-Host ""
        
        Write-Host "Resultados:" -ForegroundColor Yellow
        Write-Host "  Nmap: $($response.detalles.resultadoNmap)" -ForegroundColor Cyan
        Write-Host "  HttpX: $($response.detalles.resultadoHttpx)" -ForegroundColor Cyan
        Write-Host "  OpenVAS: $($response.detalles.resultadoOpenvas)" -ForegroundColor Cyan
        Write-Host ""
        
        # Mostrar recomendación basada en el estado
        if ($response.estado -eq "error") {
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Red
            Write-Host "❌ EL ESCANEO FALLÓ" -ForegroundColor Red
            Write-Host ""
            Write-Host "Causas comunes:" -ForegroundColor Yellow
            Write-Host "1. Docker no está corriendo" -ForegroundColor White
            Write-Host "2. Los servicios (Subfinder, Nmap, etc) no están disponibles" -ForegroundColor White
            Write-Host ""
            Write-Host "Solución:" -ForegroundColor Yellow
            Write-Host "  docker-compose up -d" -ForegroundColor Cyan
            Write-Host ""
            Write-Host "Luego reintenta con:" -ForegroundColor Yellow
            Write-Host "  POST /api/scans/$ScanId/retry" -ForegroundColor Cyan
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Red
        }
        elseif ($response.estado -eq "timeout") {
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Red
            Write-Host "⏱️  ESCANEO AGOTÓ EL TIEMPO (30 minutos)" -ForegroundColor Yellow
            Write-Host ""
            Write-Host "El escaneo tardó demasiado." -ForegroundColor White
            Write-Host "Verifica:" -ForegroundColor Yellow
            Write-Host "  1. ¿Docker está corriendo rápido?" -ForegroundColor White
            Write-Host "  2. ¿Los targets no son muy grandes?" -ForegroundColor White
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Red
        }
        elseif ($response.estado -eq "completado") {
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Green
            Write-Host "✅ ESCANEO COMPLETADO" -ForegroundColor Green
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Green
        }
        elseif ($response.estado -eq "en_progreso") {
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Cyan
            Write-Host "⏳ PROCESÁNDOSE - Vuelve a revisar en unos momentos" -ForegroundColor Cyan
            Write-Host "═══════════════════════════════════════════════════════════" -ForegroundColor Cyan
        }
    }
}
catch {
    Write-Host "❌ Error al conectar: $_" -ForegroundColor Red
    Write-Host ""
    Write-Host "Verifica:" -ForegroundColor Yellow
    Write-Host "  1. Backend está corriendo: dotnet run" -ForegroundColor White
    Write-Host "  2. URL correcta: $BackendUrl" -ForegroundColor White
    Write-Host "  3. Token válido (si requerido)" -ForegroundColor White
}

Write-Host ""

