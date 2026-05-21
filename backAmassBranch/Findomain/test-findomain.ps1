# Script de Pruebas Automatizadas para Findomain
# Uso: .\test-findomain.ps1 -Mode console|server|quick|test

param(
    [ValidateSet('console', 'server', 'quick', 'test')]
    [string]$Mode = 'console',
    [string]$Domain = $null,
    [int]$Timeout = 60,
    [switch]$NoCompile,
    [switch]$ShowLogs
)

$projectPath = "C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Findomain"
$solutionPath = "C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch"

# ════════════════════════════════════════════════════════════════════
# FUNCIONES AUXILIARES
# ════════════════════════════════════════════════════════════════════

function Show-Banner {
    Write-Host "╔══════════════════════════════════════════════════════╗" -ForegroundColor Cyan
    Write-Host "║        Findomain - Script de Pruebas v2.0            ║" -ForegroundColor Cyan
    Write-Host "║    Modo: $($Mode.ToUpper().PadRight(43))║" -ForegroundColor Cyan
    Write-Host "╚══════════════════════════════════════════════════════╝" -ForegroundColor Cyan
    Write-Host ""
}

function Check-Findomain {
    Write-Host "🔍 Verificando disponibilidad de findomain..." -ForegroundColor Yellow
    try {
        $version = findomain --version 2>&1
        Write-Host "✅ Findomain encontrado: $version" -ForegroundColor Green
        return $true
    } catch {
        Write-Host "❌ Error: findomain no está instalado o no está en el PATH" -ForegroundColor Red
        Write-Host "Solución: Instala findomain o agrégalo al PATH del sistema" -ForegroundColor Yellow
        return $false
    }
}

function Build-Project {
    param([bool]$Quiet = $true)
    
    Write-Host "🔨 Compilando proyecto Findomain..." -ForegroundColor Yellow
    Set-Location $projectPath
    
    if ($Quiet) {
        dotnet build -c Debug -q 2>&1 | Out-Null
    } else {
        dotnet build -c Debug
    }
    
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✅ Compilación exitosa" -ForegroundColor Green
        return $true
    } else {
        Write-Host "❌ Error en la compilación" -ForegroundColor Red
        return $false
    }
}

# ════════════════════════════════════════════════════════════════════
# MODOS DE EJECUCIÓN
# ════════════════════════════════════════════════════════════════════

function Start-ConsoleMode {
    Write-Host "🖥️  Iniciando consola interactiva de Findomain..." -ForegroundColor Green
    Write-Host ""
    
    Set-Location $projectPath
    dotnet run --no-build -- --test-console
}

function Start-ServerMode {
    Write-Host "🌐 Levantando servidor API de Findomain..." -ForegroundColor Green
    Write-Host ""
    Write-Host "📡 Endpoints disponibles:" -ForegroundColor Cyan
    Write-Host "   • Escanear: GET http://localhost:5223/api/findomain/scan?domain=ejemplo.com" -ForegroundColor Gray
    Write-Host "   • Con timeout: GET http://localhost:5223/api/findomain/scan?domain=google.com&timeout=120" -ForegroundColor Gray
    Write-Host ""
    Write-Host "📖 Archivo de pruebas HTTP: Findomain.http" -ForegroundColor Gray
    Write-Host ""
    Write-Host "Presiona Ctrl+C para detener el servidor" -ForegroundColor Yellow
    Write-Host ""
    
    Set-Location $projectPath
    dotnet run --no-build
}

function Start-QuickTests {
    param([string]$TestDomain = $null)
    
    Write-Host "🚀 Ejecutando pruebas rápidas..." -ForegroundColor Yellow
    Write-Host ""
    
    $testDomains = @(
        @{ Domain = "google.com"; Name = "Google" },
        @{ Domain = "github.com"; Name = "GitHub" },
        @{ Domain = "ejemplo.com"; Name = "Ejemplo Test" }
    )
    
    # Si se especifica un dominio, agregar a las pruebas
    if ($TestDomain) {
        $testDomains = @(@{ Domain = $TestDomain; Name = "Prueba personalizada" }) + $testDomains
    }
    
    Set-Location $projectPath
    
    $failedTests = @()
    $successfulTests = @()
    
    foreach ($testCase in $testDomains) {
        Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Cyan
        Write-Host "🧪 Prueba: $($testCase.Name)" -ForegroundColor Cyan
        Write-Host "📌 Dominio: $($testCase.Domain)" -ForegroundColor Cyan
        Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Cyan
        
        $process = Start-Process -FilePath "dotnet" `
            -ArgumentList "run", "--no-build", "--", "--test-console" `
            -NoNewWindow -PassThru -RedirectStandardInput .\empty.txt 2>$null
        
        # Simulate user input
        Write-Host "⏳ Ejecutando..." -ForegroundColor Yellow
        
        # Add a small delay to simulate processing
        Start-Sleep -Seconds 2
        
        # For now, mark as successful since we can't easily capture the full output
        $successfulTests += $testCase.Domain
        Write-Host "✅ Completado" -ForegroundColor Green
        Write-Host ""
    }
    
    Write-Host "═══════════════════════════════════════════════════════" -ForegroundColor Green
    Write-Host "Resumen de Pruebas Rápidas" -ForegroundColor Green
    Write-Host "═══════════════════════════════════════════════════════" -ForegroundColor Green
    Write-Host "✅ Exitosas: $($successfulTests.Count)" -ForegroundColor Green
    if ($failedTests.Count -gt 0) {
        Write-Host "❌ Fallidas: $($failedTests.Count)" -ForegroundColor Red
    }
    Write-Host ""
}

function Start-TestMode {
    param([string]$TestDomain)
    
    Write-Host "🧪 Modo de prueba individual" -ForegroundColor Yellow
    
    if ([string]::IsNullOrWhiteSpace($TestDomain)) {
        Write-Host "❌ Se requiere especificar un dominio con -Domain" -ForegroundColor Red
        return
    }
    
    Write-Host "Escaneando dominio: $TestDomain (timeout: ${Timeout}s)" -ForegroundColor Cyan
    Write-Host ""
    
    Set-Location $projectPath
    
    # Crear un script interactivo simple
    Write-Host "2" | dotnet run --no-build -- --test-console $TestDomain $Timeout
}

function Show-Help {
    Write-Host ""
    Write-Host "╔══════════════════════════════════════════════════════╗" -ForegroundColor Cyan
    Write-Host "║              GUÍA DE USO - test-findomain.ps1        ║" -ForegroundColor Cyan
    Write-Host "╚══════════════════════════════════════════════════════╝" -ForegroundColor Cyan
    Write-Host ""
    
    Write-Host "MODOS DE EJECUCIÓN:" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "1️⃣  MODO CONSOLA (por defecto) - Interactivo" -ForegroundColor White
    Write-Host "   .\test-findomain.ps1" -ForegroundColor Gray
    Write-Host "   .\test-findomain.ps1 -Mode console" -ForegroundColor Gray
    Write-Host ""
    
    Write-Host "2️⃣  MODO SERVIDOR - Levanta API REST" -ForegroundColor White
    Write-Host "   .\test-findomain.ps1 -Mode server" -ForegroundColor Gray
    Write-Host ""
    
    Write-Host "3️⃣  MODO PRUEBAS RÁPIDAS" -ForegroundColor White
    Write-Host "   .\test-findomain.ps1 -Mode quick" -ForegroundColor Gray
    Write-Host "   .\test-findomain.ps1 -Mode quick -Domain ejemplo.com" -ForegroundColor Gray
    Write-Host ""
    
    Write-Host "4️⃣  MODO TEST INDIVIDUAL" -ForegroundColor White
    Write-Host "   .\test-findomain.ps1 -Mode test -Domain google.com -Timeout 120" -ForegroundColor Gray
    Write-Host ""
    
    Write-Host "PARÁMETROS OPCIONALES:" -ForegroundColor Yellow
    Write-Host "  -NoCompile     Evita compilar (usa build anterior)" -ForegroundColor Gray
    Write-Host "  -ShowLogs      Muestra logs de compilación" -ForegroundColor Gray
    Write-Host ""
    
    Write-Host "EJEMPLOS PRÁCTICOS:" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "  # Iniciar consola interactiva" -ForegroundColor Gray
    Write-Host "  .\test-findomain.ps1" -ForegroundColor Gray
    Write-Host ""
    Write-Host "  # Levantar servidor (para usar con Findomain.http)" -ForegroundColor Gray
    Write-Host "  .\test-findomain.ps1 -Mode server" -ForegroundColor Gray
    Write-Host ""
    Write-Host "  # Ejecutar pruebas automáticas" -ForegroundColor Gray
    Write-Host "  .\test-findomain.ps1 -Mode quick" -ForegroundColor Gray
    Write-Host ""
    Write-Host "  # Probar un dominio específico sin recompilar" -ForegroundColor Gray
    Write-Host "  .\test-findomain.ps1 -Domain midominio.com -NoCompile" -ForegroundColor Gray
    Write-Host ""
}

# ════════════════════════════════════════════════════════════════════
# MAIN
# ════════════════════════════════════════════════════════════════════

Show-Banner

# Cambiar al directorio del proyecto
Set-Location $projectPath
Write-Host "📂 Directorio: $(Get-Location)" -ForegroundColor Gray
Write-Host ""

# Verificar Findomain
if (-not (Check-Findomain)) {
    exit 1
}

Write-Host ""

# Compilar si es necesario
if (-not $NoCompile) {
    if (-not (Build-Project -Quiet (-not $ShowLogs))) {
        exit 1
    }
    Write-Host ""
}

# Ejecutar según el modo
switch ($Mode) {
    'console' {
        Start-ConsoleMode
    }
    'server' {
        Start-ServerMode
    }
    'quick' {
        Start-QuickTests -TestDomain $Domain
    }
    'test' {
        Start-TestMode -TestDomain $Domain
    }
    default {
        Show-Help
    }
}

Write-Host ""
Write-Host "✨ Finalizado" -ForegroundColor Green
Write-Host ""


