@echo off
setlocal enabledelayedexpansion

echo ========================================
echo   Prueba de DnsxConsoleTest
echo ========================================
echo.

cd /d "C:\Users\serhii.synyshyn\RiderProjects\backDNSX"

echo Compilando DnsX...
dotnet build "DnsX\DnsX.csproj" -p:DefineConstants=DNSX_CONSOLE_TEST -q

echo.
echo Ejecutando prueba con IP 8.8.8.8...
echo.

REM Crear archivo temporal con input
(
echo 8.8.8.8
) > test_input.txt

REM Ejecutar con stdin redirigido
for /f %%A in (test_input.txt) do (
    echo %%A | dotnet run --project "DnsX\DnsX.csproj" -p:DefineConstants=DNSX_CONSOLE_TEST --no-launch-profile
)

echo.
echo ========================================
echo   Prueba completada
echo ========================================

REM Limpiar
del /f /q test_input.txt 2>nul

pause

