#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Script para probar DNSX y HttpX
.DESCRIPTION
    Inicia los servicios, espera a que estén listos, y prueba ambos
#>

Write-Host "╔════════════════════════════════════════════════════════════════╗" -ForegroundColor Cyan
Write-Host "║           🧪 TESTING DNSX y HTTPX                            ║" -ForegroundColor Cyan
Write-Host "╚════════════════════════════════════════════════════════════════╝" -ForegroundColor Cyan
Write-Host ""

# Colores
$success = "Green"
$error = "Red"
$warning = "Yellow"
$info = "Cyan"

# 1. Verificar puertos
Write-Host "1️⃣  Verificando puertos disponibles..." -ForegroundColor $info

$dnsxPort = Get-NetTCPConnection -LocalPort 5210 -ErrorAction SilentlyContinue
$httpxPort = Get-NetTCPConnection -LocalPort 5223 -ErrorAction SilentlyContinue

if ($dnsxPort) {
    Write-Host "   ✅ Puerto 5210 (DNSX) está EN USO" -ForegroundColor $success
} else {
    Write-Host "   ⚠️  Puerto 5210 (DNSX) disponible - necesita iniciarse" -ForegroundColor $warning
}

if ($httpxPort) {
    Write-Host "   ✅ Puerto 5223 (HttpX) está EN USO" -ForegroundColor $success
} else {
    Write-Host "   ⚠️  Puerto 5223 (HttpX) disponible - necesita iniciarse" -ForegroundColor $warning
}

Write-Host ""

# 2. Probar DNSX
Write-Host "2️⃣  Probando DNSX en http://localhost:5210..." -ForegroundColor $info

try {
    $response = Invoke-WebRequest -Uri "http://localhost:5210/api/dns/health" `
        -Method Get `
        -TimeoutSec 5 `
        -ErrorAction Stop
    
    if ($response.StatusCode -eq 200) {
        Write-Host "   ✅ DNSX respondiendo correctamente (HTTP 200)" -ForegroundColor $success
        $body = $response.Content | ConvertFrom-Json
        Write-Host "   Status: $($body.status)" -ForegroundColor $success
    }
} catch {
    Write-Host "   ❌ DNSX NO respondiendo" -ForegroundColor $error
    Write-Host "   Error: $($_.Exception.Message)" -ForegroundColor $error
}

Write-Host ""

# 3. Probar HttpX
Write-Host "3️⃣  Probando HttpX en http://localhost:5223..." -ForegroundColor $info

try {
    $response = Invoke-WebRequest -Uri "http://localhost:5223/api/httpx/health" `
        -Method Get `
        -TimeoutSec 5 `
        -ErrorAction Stop
    
    if ($response.StatusCode -eq 200) {
        Write-Host "   ✅ HttpX respondiendo correctamente (HTTP 200)" -ForegroundColor $success
    }
} catch {
    Write-Host "   ❌ HttpX NO respondiendo" -ForegroundColor $error
    Write-Host "   Error: $($_.Exception.Message)" -ForegroundColor $error
    
    # Sugerir cómo iniciar
    Write-Host ""
    Write-Host "   💡 Para iniciar HttpX:" -ForegroundColor $warning
    Write-Host "      cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\HttpXApi" -ForegroundColor $warning
    Write-Host "      dotnet run --configuration Development" -ForegroundColor $warning
}

Write-Host ""

# 4. Probar DNSX con endpoint batch
Write-Host "4️⃣  Probando endpoint batch de DNSX..." -ForegroundColor $info

try {
    $body = @{ips = @("8.8.8.8", "1.1.1.1")} | ConvertTo-Json
    
    $response = Invoke-WebRequest -Uri "http://localhost:5210/api/dns/batch" `
        -Method Post `
        -ContentType "application/json" `
        -Body $body `
        -TimeoutSec 10 `
        -ErrorAction Stop
    
    if ($response.StatusCode -eq 200) {
        Write-Host "   ✅ DNSX batch respondiendo correctamente" -ForegroundColor $success
        $result = $response.Content | ConvertFrom-Json
        Write-Host "   IPs resueltas: $($result.successCount)/$($result.results.Count)" -ForegroundColor $success
        Write-Host "   Tiempo: $($result.executionTimeSeconds)s" -ForegroundColor $success
    }
} catch {
    Write-Host "   ❌ Error en DNSX batch" -ForegroundColor $error
    Write-Host "   Error: $($_.Exception.Message)" -ForegroundColor $error
}

Write-Host ""

# 5. Probar endpoint BackEnd
Write-Host "5️⃣  Probando endpoint BackEnd /api/dns/test-dnsx..." -ForegroundColor $info

try {
    $body = @("8.8.8.8", "1.1.1.1") | ConvertTo-Json
    
    $response = Invoke-WebRequest -Uri "http://localhost:5000/api/dns/test-dnsx" `
        -Method Post `
        -ContentType "application/json" `
        -Body $body `
        -TimeoutSec 10 `
        -ErrorAction Stop
    
    if ($response.StatusCode -eq 200) {
        Write-Host "   ✅ BackEnd test-dnsx respondiendo correctamente" -ForegroundColor $success
        $result = $response.Content | ConvertFrom-Json
        Write-Host "   Éxito: $($result.success)" -ForegroundColor $success
        Write-Host "   Resultados: $($result.resultsCount)" -ForegroundColor $success
    }
} catch {
    Write-Host "   ❌ BackEnd NO respondiendo" -ForegroundColor $error
    Write-Host "   Error: $($_.Exception.Message)" -ForegroundColor $error
    
    Write-Host ""
    Write-Host "   💡 Para iniciar BackEnd:" -ForegroundColor $warning
    Write-Host "      cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd" -ForegroundColor $warning
    Write-Host "      dotnet run --configuration Development" -ForegroundColor $warning
}

Write-Host ""
Write-Host "╔════════════════════════════════════════════════════════════════╗" -ForegroundColor Cyan
Write-Host "║                    PRUEBAS COMPLETADAS                        ║" -ForegroundColor Cyan
Write-Host "╚════════════════════════════════════════════════════════════════╝" -ForegroundColor Cyan

