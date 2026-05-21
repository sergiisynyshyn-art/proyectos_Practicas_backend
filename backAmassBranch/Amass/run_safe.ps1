# Script seguro para ejecutar Amass sin conflictos de puerto

Write-Host "=====================================" -ForegroundColor Cyan
Write-Host "  EJECUCIÓN SEGURA DE AMASS" -ForegroundColor Cyan
Write-Host "=====================================" -ForegroundColor Cyan

# 1. LIMPIAR PROCESOS RESIDUALES
Write-Host "`n[1/4] Limpiando procesos residuales..." -ForegroundColor Yellow

# Matar todos los procesos Amass.exe
$amassProcesses = Get-Process -Name "amass" -ErrorAction SilentlyContinue
if ($amassProcesses) {
    Write-Host "  ⚠️  Encontrados $($amassProcesses.Count) proceso(s) Amass residual(es)" -ForegroundColor Red
    $amassProcesses | Stop-Process -Force -ErrorAction SilentlyContinue
    Write-Host "  ✅ Procesos Amass detenidos" -ForegroundColor Green
    Start-Sleep -Seconds 2
} else {
    Write-Host "  ✅ No hay procesos Amass residuales" -ForegroundColor Green
}

# 2. LIBERAR PUERTO 5229
Write-Host "`n[2/4] Verificando puerto 5229..." -ForegroundColor Yellow

$maxRetries = 5
$retryCount = 0

do {
    $portCheck = netstat -ano | findstr ":5229" | findstr "ESTABLISHED\|LISTENING"
    if ($portCheck) {
        Write-Host "  ⚠️  Puerto 5229 está en uso (intento $($retryCount + 1)/$maxRetries)" -ForegroundColor Red
        
        # Extraer PIDs y matarlos (ignorar TIME_WAIT)
        $pids = $portCheck | ForEach-Object {
            if ($_ -match '(\d+)$') {
                [int]$matches[1]
            }
        }
        
        $pids | Sort-Object -Unique | Where-Object { $_ -gt 0 } | ForEach-Object {
            try {
                Write-Host "    Deteniendo PID: $_" -ForegroundColor Yellow
                Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue
            } catch { }
        }
        
        $retryCount++
        if ($retryCount -lt $maxRetries) {
            Start-Sleep -Seconds 2
        }
    } else {
        break
    }
} while ($retryCount -lt $maxRetries)

$portCheck2 = netstat -ano | findstr ":5229" | findstr "ESTABLISHED\|LISTENING"
if ($portCheck2) {
    Write-Host "  ❌ Puerto 5229 aún está en uso:" -ForegroundColor Red
    $portCheck2
    Write-Host "  Usa: netstat -ano | findstr :5229" -ForegroundColor Yellow
    Write-Host "  Luego: tasklist | findstr [PID]" -ForegroundColor Yellow
    exit 1
} else {
    Write-Host "  ✅ Puerto 5229 está libre" -ForegroundColor Green
}

# 3. COMPILAR
Write-Host "`n[3/4] Compilando proyecto..." -ForegroundColor Yellow
cd "C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Amass"
dotnet build --configuration Release 2>&1 | Out-Null
if ($LASTEXITCODE -eq 0) {
    Write-Host "  ✅ Compilación exitosa" -ForegroundColor Green
} else {
    Write-Host "  ❌ Error en compilación" -ForegroundColor Red
    exit 1
}

# 4. EJECUTAR
Write-Host "`n[4/4] Iniciando aplicación..." -ForegroundColor Yellow
Write-Host "`n" -ForegroundColor Cyan
Write-Host "=====================================" -ForegroundColor Cyan
Write-Host "  Servidor corriendo en:" -ForegroundColor Green
Write-Host "  http://localhost:5229" -ForegroundColor Green
Write-Host "=====================================" -ForegroundColor Cyan
Write-Host "  Endpoint: /api/amass/enum?domain=DOMINIO" -ForegroundColor Green
Write-Host "=====================================" -ForegroundColor Cyan
Write-Host "`nPresiona Ctrl+C para detener el servidor`n" -ForegroundColor Yellow

dotnet run


