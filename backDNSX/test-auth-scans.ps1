#!/usr/bin/env pwsh
# Script para testear la autenticación y creación de escaneos

param(
    [string]$BackendUrl = "http://localhost:5000",
    [string]$Email = "test@example.com",
    [string]$Name = "Test User"
)

Write-Host "🧪 Script de Testing de Autenticación de Scans" -ForegroundColor Cyan
Write-Host "Backend URL: $BackendUrl" -ForegroundColor Yellow
Write-Host ""

# Colores para output
$success = "Green"
$error = "Red"
$info = "Cyan"

function Test-Endpoint {
    param(
        [string]$Method,
        [string]$Endpoint,
        [hashtable]$Headers = @{},
        [object]$Body = $null,
        [string]$Description = ""
    )

    Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Magenta
    Write-Host "📝 TEST: $Description" -ForegroundColor $info
    Write-Host "Method: $Method | Endpoint: $Endpoint" -ForegroundColor Gray
    Write-Host ""

    $url = "$BackendUrl$Endpoint"
    
    try {
        $params = @{
            Uri = $url
            Method = $Method
            Headers = $Headers
            ContentType = "application/json"
        }

        if ($Body) {
            $params["Body"] = $Body | ConvertTo-Json -Depth 10
            Write-Host "Request Body:" -ForegroundColor Gray
            Write-Host ($params["Body"] | ConvertFrom-Json | ConvertTo-Json -Depth 10) -ForegroundColor Gray
        }

        $response = Invoke-RestMethod @params -SkipHttpErrorCheck

        if ($response) {
            Write-Host "✅ Response:" -ForegroundColor $success
            Write-Host ($response | ConvertTo-Json -Depth 10) -ForegroundColor $success
            Write-Host ""
            return $response
        }
    }
    catch {
        Write-Host "❌ Error: $_" -ForegroundColor $error
        Write-Host ""
        return $null
    }
}

# PASO 1: Generar token de registro
Write-Host "PASO 1️⃣ : Obtener Token de Registro" -ForegroundColor Cyan
Write-Host ""

$registerBody = @{
    email = $Email
    name = $Name
}

$registerResponse = Test-Endpoint -Method "POST" `
    -Endpoint "/api/auth/register-token" `
    -Body $registerBody `
    -Description "Generar token de registro"

if (-not $registerResponse) {
    Write-Host "❌ Fallo al obtener token de registro" -ForegroundColor $error
    exit 1
}

$registrationToken = $registerResponse.token
if (-not $registrationToken) {
    Write-Host "❌ Token no encontrado en response" -ForegroundColor $error
    exit 1
}

Write-Host "✅ Token obtenido: $($registrationToken.Substring(0, 20))..." -ForegroundColor $success
Write-Host ""

# PASO 2: Verificar token y crear usuario
Write-Host "PASO 2️⃣ : Verificar Token y Crear Usuario" -ForegroundColor Cyan
Write-Host ""

$verifyBody = @{
    token = $registrationToken
    type = "registration"
}

$verifyResponse = Test-Endpoint -Method "POST" `
    -Endpoint "/api/auth/verify" `
    -Body $verifyBody `
    -Description "Verificar token de registro y crear usuario"

if (-not $verifyResponse) {
    Write-Host "❌ Fallo al verificar token" -ForegroundColor $error
    exit 1
}

$sessionToken = $verifyResponse.token
if (-not $sessionToken) {
    Write-Host "❌ Session token no encontrado en response" -ForegroundColor $error
    exit 1
}

Write-Host "✅ Session token obtenido: $($sessionToken.Substring(0, 20))..." -ForegroundColor $success
Write-Host ""

# Extraer userId del token (está en el primer payload JSON después de decodificar)
$tokenParts = $sessionToken.Split('.')
if ($tokenParts.Length -ge 2) {
    $payload = $tokenParts[1]
    # Agregar padding si es necesario
    $padding = 4 - ($payload.Length % 4)
    if ($padding -ne 4) {
        $payload += '=' * $padding
    }
    
    try {
        $decodedBytes = [Convert]::FromBase64String($payload)
        $decodedPayload = [System.Text.Encoding]::UTF8.GetString($decodedBytes)
        $payloadJson = $decodedPayload | ConvertFrom-Json
        $userId = $payloadJson.sub
        
        Write-Host "✅ UserId extraído del token: $userId" -ForegroundColor $success
        Write-Host ""
    }
    catch {
        Write-Host "⚠️ No se pudo decodificar el token, continuando..." -ForegroundColor Yellow
        $userId = "00000000-0000-0000-0000-000000000000"
    }
}

# PASO 3: Crear escaneo con autenticación
Write-Host "PASO 3️⃣ : Crear Escaneo con Token JWT" -ForegroundColor Cyan
Write-Host ""

$scanBody = @{
    nombre = "Escaneo Test $(Get-Date -Format 'yyyyMMdd_HHmmss')"
    periodo = 1
    targets = @(
        @{
            clave = "TEST-001"
            host = "example.com"
            ip = "192.168.1.1"
            discovery = $true
        },
        @{
            clave = "TEST-002"
            host = "test.example.com"
            ip = "192.168.1.2"
            discovery = $true
        }
    )
}

$scanHeaders = @{
    "Authorization" = "Bearer $sessionToken"
    "Accept" = "application/json"
}

$scanResponse = Test-Endpoint -Method "POST" `
    -Endpoint "/api/scans/$userId/full" `
    -Headers $scanHeaders `
    -Body $scanBody `
    -Description "Crear escaneo con autenticación JWT"

if ($scanResponse -and $scanResponse.success) {
    Write-Host "✅ ¡Escaneo creado exitosamente!" -ForegroundColor $success
    Write-Host "Scan ID: $($scanResponse.scan.id)" -ForegroundColor $success
    Write-Host "Estado: $($scanResponse.scan.estado)" -ForegroundColor $success
    Write-Host ""
    
    # PASO 4: Obtener estado del escaneo
    Write-Host "PASO 4️⃣ : Verificar Estado del Escaneo" -ForegroundColor Cyan
    Write-Host ""
    
    $scanId = $scanResponse.scan.id
    $statusResponse = Test-Endpoint -Method "GET" `
        -Endpoint "/api/scans/$scanId/status" `
        -Headers $scanHeaders `
        -Description "Obtener estado del escaneo"
    
    if ($statusResponse) {
        Write-Host "✅ Estado actual: $($statusResponse.estado)" -ForegroundColor $success
        Write-Host "Procesándose: $($statusResponse.procesandose)" -ForegroundColor $success
    }
}
else {
    Write-Host "❌ Fallo al crear escaneo" -ForegroundColor $error
    if ($scanResponse.error) {
        Write-Host "Error: $($scanResponse.error)" -ForegroundColor $error
    }
    exit 1
}

Write-Host ""
Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor Magenta
Write-Host "✅ ¡Todos los tests pasaron exitosamente!" -ForegroundColor $success
Write-Host ""
Write-Host "Próximos pasos:" -ForegroundColor Cyan
Write-Host "1. Revisar logs del backend para validar que los scans se están procesando"
Write-Host "2. Validar en la BD que se crearon los registros"
Write-Host "3. Testear desde Angular con el interceptor HTTP correcto"
Write-Host ""

