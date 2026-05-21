# Script de Pruebas Automatizado para DomainRecon
# Este script inicia el servidor y ejecuta pruebas automáticas

param(
    [string]$Domain = "google.com",
    [int]$Port = 5000,
    [string]$HostName = "localhost"
)

$Url = "http://$HostName`:$Port"
$ErrorActionPreference = "Continue"

Write-Host "╔════════════════════════════════════════════════╗" -ForegroundColor Cyan
Write-Host "║        🧪 PRUEBAS DomainRecon API             ║" -ForegroundColor Cyan
Write-Host "╚════════════════════════════════════════════════╝" -ForegroundColor Cyan

# Función para hacer requests
function Test-Endpoint {
    param(
        [string]$Name,
        [string]$Uri,
        [string]$Method = "GET",
        [object]$Body = $null
    )
    
    Write-Host "`n📡 Prueba: $Name" -ForegroundColor Yellow
    Write-Host "   URL: $Uri" -ForegroundColor Gray
    
    try {
        if ($Method -eq "GET") {
            $response = Invoke-RestMethod -Uri $Uri -Method Get -TimeoutSec 60
        } else {
            $response = Invoke-RestMethod -Uri $Uri -Method Post -Body ($Body | ConvertTo-Json) -ContentType "application/json" -TimeoutSec 60
        }
        
        Write-Host "   ✅ Exitosa" -ForegroundColor Green
        Write-Host "   Respuesta:" -ForegroundColor White
        Write-Host ($response | ConvertTo-Json -Depth 3) -ForegroundColor Green
        return $true
    } catch {
        Write-Host "   ❌ Error: $_" -ForegroundColor Red
        return $false
    }
}

# Detener procesos anteriores
Write-Host "`n🛑 Deteniendo procesos previos..." -ForegroundColor Yellow
Get-Process dotnet -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

# Compilar proyecto
Write-Host "`n🔨 Compilando proyecto..." -ForegroundColor Yellow
cd "C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon"
$buildResult = dotnet build -q 2>&1

if ($LASTEXITCODE -eq 0) {
    Write-Host "   ✅ Compilación exitosa" -ForegroundColor Green
} else {
    Write-Host "   ❌ Error en compilación" -ForegroundColor Red
    Write-Host $buildResult
    exit 1
}

# Iniciar servidor
Write-Host "`n🚀 Iniciando servidor en $Url..." -ForegroundColor Yellow
$serverProcess = Start-Process -FilePath "dotnet" -ArgumentList "run --urls=$Url" -PassThru -NoNewWindow -ErrorAction SilentlyContinue

Write-Host "   Esperando que el servidor inicie (10 segundos)..." -ForegroundColor Gray
Start-Sleep -Seconds 10

# Verificar que el servidor está corriendo
$serverRunning = $false
for ($i = 0; $i -lt 5; $i++) {
    try {
        $health = Invoke-RestMethod -Uri "$Url/api/recon/health" -TimeoutSec 5
        $serverRunning = $true
        Write-Host "   ✅ Servidor está corriendo" -ForegroundColor Green
        break
    } catch {
        Write-Host "   ⏳ Esperando... intento $($i+1)/5" -ForegroundColor Gray
        Start-Sleep -Seconds 2
    }
}

if (-not $serverRunning) {
    Write-Host "   ❌ El servidor no inició correctamente" -ForegroundColor Red
    $serverProcess | Stop-Process -Force -ErrorAction SilentlyContinue
    exit 1
}

# Ejecutar pruebas
Write-Host "`n╔════════════════════════════════════════════════╗" -ForegroundColor Cyan
Write-Host "║          Ejecutando Pruebas de API            ║" -ForegroundColor Cyan
Write-Host "╚════════════════════════════════════════════════╝" -ForegroundColor Cyan

$testsPassed = 0
$testsFailed = 0

# Test 1: Health Check
if (Test-Endpoint -Name "Health Check" -Uri "$Url/api/recon/health") {
    $testsPassed++
} else {
    $testsFailed++
}

# Test 2: Enumerar subdominios
if (Test-Endpoint -Name "Enumerar Subdominios - $Domain" -Uri "$Url/api/recon/enum-subdomains?domain=$Domain") {
    $testsPassed++
} else {
    $testsFailed++
}

# Test 3: Enumerar subdominios adicional
if (Test-Endpoint -Name "Enumerar Subdominios - microsoft.com" -Uri "$Url/api/recon/enum-subdomains?domain=microsoft.com") {
    $testsPassed++
} else {
    $testsFailed++
}

# Test 4: Reverse IP (deshabilitado pero prueba de endpoint)
if (Test-Endpoint -Name "Reverse IP Lookup - 8.8.8.8" -Uri "$Url/api/recon/reverse-ip?ipAddress=8.8.8.8") {
    $testsPassed++
} else {
    $testsFailed++
}

# Test 5: Full Recon GET
if (Test-Endpoint -Name "Full Recon (GET)" -Uri "$Url/api/recon/full?ipAddress=8.8.8.8&includeSubdomains=true") {
    $testsPassed++
} else {
    $testsFailed++
}

# Test 6: Full Recon POST
$body = @{
    ipAddress = "8.8.8.8"
    includeSubdomains = $true
    timeoutSeconds = 30
}
if (Test-Endpoint -Name "Full Recon (POST)" -Uri "$Url/api/recon/full" -Method "POST" -Body $body) {
    $testsPassed++
} else {
    $testsFailed++
}

# Resumen
Write-Host "`n╔════════════════════════════════════════════════╗" -ForegroundColor Cyan
Write-Host "║              📊 RESUMEN DE PRUEBAS             ║" -ForegroundColor Cyan
Write-Host "╚════════════════════════════════════════════════╝" -ForegroundColor Cyan
Write-Host "`n✅ Exitosas: $testsPassed" -ForegroundColor Green
Write-Host "❌ Fallidas: $testsFailed" -ForegroundColor Red

if ($testsFailed -eq 0) {
    Write-Host "`n🎉 ¡Todas las pruebas pasaron!" -ForegroundColor Green
} else {
    Write-Host "`n⚠️  Algunas pruebas fallaron" -ForegroundColor Yellow
}

# Detener servidor
Write-Host "`n🛑 Deteniendo servidor..." -ForegroundColor Yellow
$serverProcess | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

Write-Host "`n✅ Pruebas completadas`n" -ForegroundColor Green


