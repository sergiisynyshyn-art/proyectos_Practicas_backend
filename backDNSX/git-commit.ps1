#!/usr/bin/env pwsh
# Script para hacer git add y commit de los cambios

Write-Host "📦 Haciendo git add ..." -ForegroundColor Cyan
git add .

Write-Host "✅ git add completado" -ForegroundColor Green
Write-Host ""

Write-Host "💾 Haciendo git commit ..." -ForegroundColor Cyan

git commit -m "Fix: DNSX y HttpX configurados correctamente en appsettings.Development.json

Cambios:
- Agregada configuracion de DnsX en BackEnd/appsettings.Development.json
- Cambiada configuracion de HttpX de remoto a localhost:5223
- Agregada configuracion Kestrel en HttpXApi/appsettings.Development.json
- Restaurados metodos en DnsController (GetDnsResultsByScan, GetDnsResultsByTarget, GetDnsResultsByEjecucion)
- Agregado endpoint POST /api/dns/test-dnsx para testing
- Mejorado logging en ScanQueueProcessor y ScanOrchestratorService
- DnsXLauncherService se levanta automaticamente desde BackEnd
- Compilacion limpia: 0 errores, 0 advertencias"

Write-Host ""
Write-Host "✅ git commit completado" -ForegroundColor Green
Write-Host ""

Write-Host "📊 Ultimos 5 commits:" -ForegroundColor Cyan
git log --oneline -5

Write-Host ""
Write-Host "✨ ¡Cambios guardados en git!" -ForegroundColor Green

