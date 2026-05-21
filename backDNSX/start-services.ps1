# Script para levantar DnsX y BackEnd automáticamente
# Uso: .\start-services.ps1

Write-Host "╔════════════════════════════════════════╗" -ForegroundColor Green
Write-Host "║   Iniciando DnsX y BackEnd              ║" -ForegroundColor Green
Write-Host "╚════════════════════════════════════════╝" -ForegroundColor Green
Write-Host ""

$rootPath = Split-Path -Parent $MyInvocation.MyCommand.Path
$dnsxPath = Join-Path $rootPath "DnsX"
$backendPath = Join-Path $rootPath "BackEnd"

# Verificar que los directorios existan
if (-not (Test-Path $dnsxPath)) {
    Write-Host "❌ Error: No se encontró la carpeta DnsX en $dnsxPath" -ForegroundColor Red
    exit 1
}

if (-not (Test-Path $backendPath)) {
    Write-Host "❌ Error: No se encontró la carpeta BackEnd en $backendPath" -ForegroundColor Red
    exit 1
}

Write-Host "📁 Ruta raíz: $rootPath" -ForegroundColor Cyan
Write-Host ""

# Lanzar DnsX en una nueva ventana
Write-Host "🚀 Iniciando DnsX en puerto 5210..." -ForegroundColor Yellow
$dnsxProcess = Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$dnsxPath'; dotnet run" -PassThru
Write-Host "✅ DnsX iniciado (PID: $($dnsxProcess.Id))" -ForegroundColor Green

# Esperar un poco para que DnsX se levante
Write-Host "⏳ Esperando 3 segundos para que DnsX se inicie..." -ForegroundColor Yellow
Start-Sleep -Seconds 3

# Lanzar BackEnd en una nueva ventana
Write-Host "🚀 Iniciando BackEnd en puerto 5000..." -ForegroundColor Yellow
$backendProcess = Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$backendPath'; dotnet run" -PassThru
Write-Host "✅ BackEnd iniciado (PID: $($backendProcess.Id))" -ForegroundColor Green

Write-Host ""
Write-Host "╔════════════════════════════════════════╗" -ForegroundColor Green
Write-Host "║   Servicios levantados exitosamente    ║" -ForegroundColor Green
Write-Host "╚════════════════════════════════════════╝" -ForegroundColor Green
Write-Host ""
Write-Host "📍 DnsX:    http://localhost:5210" -ForegroundColor Cyan
Write-Host "📍 BackEnd: http://localhost:5000" -ForegroundColor Cyan
Write-Host ""
Write-Host "💡 Presiona Ctrl+C para detener los servicios" -ForegroundColor Yellow
Write-Host ""

# Esperar a que los procesos terminen
$dnsxProcess | Wait-Process
$backendProcess | Wait-Process

Write-Host ""
Write-Host "🛑 Servicios detenidos" -ForegroundColor Red

