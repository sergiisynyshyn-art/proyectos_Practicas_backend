#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Script para verificar y diagnosticar el problema de DNSX
.DESCRIPTION
    Verifica que DnsX esté configurado correctamente y respondiendo
.EXAMPLE
    .\verify-dnsx.ps1
#>

Write-Host "🔍 [DNSX Verification Script]" -ForegroundColor Cyan
Write-Host "================================" -ForegroundColor Cyan
Write-Host ""

# Colores
$success = "Green"
$error = "Red"
$warning = "Yellow"
$info = "Cyan"

# 1. Verificar appsettings.Development.json
Write-Host "1️⃣  Verificando configuración de appsettings.Development.json..." -ForegroundColor $info
$settingsPath = "C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd\appsettings.Development.json"

if (Test-Path $settingsPath) {
    $content = Get-Content $settingsPath -Raw | ConvertFrom-Json
    $dnsxUrl = $content.ServiceUrls.DnsX
    
    if ($dnsxUrl) {
        Write-Host "   ✅ DnsX configurado en: $dnsxUrl" -ForegroundColor $success
    } else {
        Write-Host "   ❌ DnsX NO está configurado en appsettings.Development.json" -ForegroundColor $error
        Write-Host "   💡 Debes agregar: `"DnsX`": `"http://localhost:5210`"" -ForegroundColor $warning
    }
} else {
    Write-Host "   ❌ No se encontró appsettings.Development.json" -ForegroundColor $error
}

Write-Host ""

# 2. Verificar que el puerto 5210 esté escuchando
Write-Host "2️⃣  Verificando si el puerto 5210 está escuchando..." -ForegroundColor $info

$netstatOutput = netstat -an 2>$null | Select-String "5210"
if ($netstatOutput) {
    Write-Host "   ✅ Puerto 5210 está ESCUCHANDO" -ForegroundColor $success
    Write-Host "   $netstatOutput" -ForegroundColor $success
} else {
    Write-Host "   ❌ Puerto 5210 NO está escuchando" -ForegroundColor $error
    Write-Host "   💡 Asegúrate de que DnsX esté corriendo en otra terminal" -ForegroundColor $warning
}

Write-Host ""

# 3. Probar conexión a DnsX
Write-Host "3️⃣  Intentando conectar a DnsX (http://localhost:5210)..." -ForegroundColor $info

try {
    $response = Invoke-WebRequest -Uri "http://localhost:5210/api/dns/health" `
        -Method Get `
        -TimeoutSec 5 `
        -ErrorAction Stop
    
    if ($response.StatusCode -eq 200) {
        Write-Host "   ✅ DnsX está RESPONDIENDO correctamente" -ForegroundColor $success
        $body = $response.Content | ConvertFrom-Json
        Write-Host "   Status: $($body.status)" -ForegroundColor $success
        Write-Host "   Message: $($body.message)" -ForegroundColor $success
    }
} catch {
    Write-Host "   ❌ No se puede conectar a DnsX" -ForegroundColor $error
    Write-Host "   Error: $($_.Exception.Message)" -ForegroundColor $error
    Write-Host "   💡 Inicia DnsX con: cd DnsX; dotnet run --configuration Development" -ForegroundColor $warning
}

Write-Host ""

# 4. Verificar que resolvers.txt existe
Write-Host "4️⃣  Verificando archivo resolvers.txt..." -ForegroundColor $info

$resolversPath = "C:\Users\serhii.synyshyn\resolvers.txt"
if (Test-Path $resolversPath) {
    $lineCount = (Get-Content $resolversPath | Measure-Object -Line).Lines
    Write-Host "   ✅ resolvers.txt existe con $lineCount líneas" -ForegroundColor $success
} else {
    Write-Host "   ❌ resolvers.txt NO existe en $resolversPath" -ForegroundColor $error
    Write-Host "   💡 Debes crear este archivo con servidores DNS" -ForegroundColor $warning
}

Write-Host ""

# 5. Resumen
Write-Host "📊 RESUMEN" -ForegroundColor $info
Write-Host "================================" -ForegroundColor $info
Write-Host ""
Write-Host "Próximos pasos:" -ForegroundColor $info
Write-Host "1. Si DnsX no está respondiendo:" -ForegroundColor $warning
Write-Host "   cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX" -ForegroundColor $warning
Write-Host "   dotnet run --configuration Development" -ForegroundColor $warning
Write-Host ""
Write-Host "2. Luego inicia BackEnd en otra terminal:" -ForegroundColor $warning
Write-Host "   cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd" -ForegroundColor $warning
Write-Host "   dotnet run --configuration Development" -ForegroundColor $warning
Write-Host ""
Write-Host "3. Para probar DNSX sin autenticación:" -ForegroundColor $warning
Write-Host "   curl -X POST http://localhost:5000/api/dns/test-dnsx \`` -ForegroundColor $warning
Write-Host "     -H `"Content-Type: application/json`" \`` -ForegroundColor $warning
Write-Host "     -d '[`"8.8.8.8`",`"1.1.1.1`"]'" -ForegroundColor $warning
Write-Host ""

