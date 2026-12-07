# Compila WebAgentManager.exe, ejecuta las pruebas unitarias y genera el instalador único con Inno Setup.
param(
    [switch]$IncludeVersions
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

& (Join-Path $root "build.ps1")
& (Join-Path $root "tests\run-tests.ps1")

$isccCandidates = @(
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
    (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
    (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
)

$iscc = $isccCandidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

if (-not $iscc) {
    throw "No se encontró Inno Setup 6 (ISCC.exe). Instálalo con: winget install -e --id JRSoftware.InnoSetup"
}

$issFile = Join-Path $root "installer.iss"
if (-not (Test-Path -LiteralPath $issFile)) {
    throw "No se encontró $issFile"
}

$args = @()
if ($IncludeVersions) {
    $args += "/DIncludeVersions"
}
$args += $issFile

& $iscc @args
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup falló con código $LASTEXITCODE"
}

$outName = if ($IncludeVersions) { "WebAgentManager-Full-Setup.exe" } else { "WebAgentManager-Setup.exe" }
$outPath = Join-Path $root ("dist\" + $outName)
if (Test-Path -LiteralPath $outPath) {
    $sizeMb = [Math]::Round((Get-Item -LiteralPath $outPath).Length / 1MB, 2)
    Write-Output "Instalador generado: $outPath ($sizeMb MB)"
}
