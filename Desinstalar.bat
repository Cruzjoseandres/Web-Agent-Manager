@echo off
title Desinstalador - TOTVS WebAgent Manager
color 0E
cls
echo ============================================================================
echo               DESINSTALADOR DE TOTVS WEBAGENT MANAGER
echo ============================================================================
echo.
set "DEST_DIR=%LOCALAPPDATA%\Programs\WebAgentManager"

echo  [1/4] Deteniendo procesos activos...
taskkill /F /IM WebAgentManager.exe >nul 2>&1
taskkill /F /IM web-agent.exe >nul 2>&1

echo  [2/4] Eliminando protocolo URL web-agent: del registro de usuario...
reg delete "HKCU\Software\Classes\web-agent" /f >nul 2>&1

echo  [3/4] Eliminando accesos directos y archivos temporales...
del /F /Q "%TEMP%\wam_port_*.lock" >nul 2>&1
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$candidates = @(" ^
  "  [Environment]::GetFolderPath('Desktop')," ^
  "  \"$env:USERPROFILE\Desktop\"," ^
  "  \"$env:USERPROFILE\Escritorio\"," ^
  "  \"$env:USERPROFILE\OneDrive\Desktop\"," ^
  "  \"$env:USERPROFILE\OneDrive\Escritorio\"," ^
  "  (Join-Path ([Environment]::GetFolderPath('Programs')) 'WebAgent Manager')" ^
  ");" ^
  "foreach ($d in $candidates) { if ($d) { $lnk = Join-Path $d 'WebAgent Manager.lnk'; if (Test-Path $lnk) { Remove-Item $lnk -Force -ErrorAction SilentlyContinue } } }"

echo  [4/4] Limpiando carpeta instalada (%DEST_DIR%)...
if exist "%DEST_DIR%" (
    if exist "%DEST_DIR%\unins000.exe" (
        "%DEST_DIR%\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART >nul 2>&1
    )
    rmdir /S /Q "%DEST_DIR%" >nul 2>&1
)

echo.
echo ============================================================================
echo   DESINSTALACION COMPLETADA. Todos los archivos y registros fueron limpiados.
echo ============================================================================
echo.
pause
