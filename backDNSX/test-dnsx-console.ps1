#!/usr/bin/env pwsh
# Script de prueba para DnsxConsoleTest

$projectPath = "C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX\DnsX.csproj"
$workingDir = "C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Prueba de DnsxConsoleTest" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

Write-Host "Compilando DnsX en modo DNSX_CONSOLE_TEST..." -ForegroundColor Yellow
dotnet build $projectPath -p:DefineConstants=DNSX_CONSOLE_TEST -q

Write-Host ""
Write-Host "Ejecutando prueba con IP 8.8.8.8..." -ForegroundColor Yellow
Write-Host ""

# Crear archivo temporal con input
$inputFile = "$workingDir\test_input.txt"
"8.8.8.8" | Set-Content $inputFile

# Ejecutar con stdin redirigido
Get-Content $inputFile | dotnet run --project $projectPath -p:DefineConstants=DNSX_CONSOLE_TEST --no-launch-profile

Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  Prueba completada" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green

# Limpiar
Remove-Item $inputFile -Force -ErrorAction SilentlyContinue

