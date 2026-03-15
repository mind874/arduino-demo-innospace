param(
    [string]$Fqbn = "arduino:avr:uno"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$sketchPath = Join-Path $repoRoot "firmware\PressureValveController\PressureValveController.ino"
$buildPath = Join-Path $repoRoot "artifacts\firmware"
$bundlePath = Join-Path $repoRoot "assets\firmware\uno\PressureValveController.hex"
$arduinoCli = (Get-Command arduino-cli -ErrorAction SilentlyContinue).Source

if (-not $arduinoCli) {
    $defaultArduinoCli = "C:\Program Files\Arduino CLI\arduino-cli.exe"
    if (Test-Path $defaultArduinoCli) {
        $arduinoCli = $defaultArduinoCli
    }
}

if (-not $arduinoCli) {
    throw "arduino-cli was not found. Install it first, then rerun this script."
}

New-Item -ItemType Directory -Force -Path $buildPath | Out-Null
& $arduinoCli compile --fqbn $Fqbn --output-dir $buildPath $sketchPath

$compiledHex = Get-ChildItem -Path $buildPath -Filter *.hex | Select-Object -First 1
if (-not $compiledHex) {
    throw "arduino-cli finished without producing a .hex file."
}

Copy-Item $compiledHex.FullName $bundlePath -Force
Write-Host "Bundled firmware updated at $bundlePath"
