$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$targetDir = Join-Path $repoRoot "tools\avrdude"
New-Item -ItemType Directory -Force -Path $targetDir | Out-Null

$knownRoots = @(
    "$env:LOCALAPPDATA\Arduino15\packages\arduino\tools\avrdude",
    "C:\Program Files (x86)\Arduino\hardware\tools\avr",
    "C:\Program Files\Arduino\hardware\tools\avr"
)

$sourceRoot = $null

foreach ($root in $knownRoots) {
    if (-not (Test-Path $root)) {
        continue
    }

    $candidate = Get-ChildItem -Path $root -Directory -Recurse -ErrorAction SilentlyContinue `
        | Where-Object { Test-Path (Join-Path $_.FullName "bin\avrdude.exe") } `
        | Select-Object -First 1

    if ($candidate) {
        $sourceRoot = $candidate
        break
    }
}

if (-not $sourceRoot) {
    throw "No avrdude installation was found in the common Arduino locations."
}

Copy-Item (Join-Path $sourceRoot.FullName "bin\*") $targetDir -Recurse -Force
Copy-Item (Join-Path $sourceRoot.FullName "etc\avrdude.conf") $targetDir -Force
Write-Host "Bundled avrdude files copied into $targetDir"
