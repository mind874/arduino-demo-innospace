param(
    [string]$Version = "1.0.0",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solutionPath = Join-Path $repoRoot "PressureValveDashboard.sln"
$projectPath = Join-Path $repoRoot "src\PressureValveDashboard.App\PressureValveDashboard.App.csproj"
$releaseRoot = Join-Path $repoRoot "artifacts\release"
$publishDir = Join-Path $releaseRoot "PressureValveDashboard-$Version-$Runtime"
$zipPath = Join-Path $releaseRoot "PressureValveDashboard-$Version-$Runtime.zip"
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source

if (-not $dotnet) {
    $defaultDotnet = "C:\Program Files\dotnet\dotnet.exe"
    if (Test-Path $defaultDotnet) {
        $dotnet = $defaultDotnet
    }
}

if (-not $dotnet) {
    throw ".NET SDK was not found. Install .NET 8 SDK and rerun this script."
}

New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null

if (Test-Path $publishDir) {
    Remove-Item $publishDir -Recurse -Force
}

if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

& $dotnet restore $solutionPath
& $dotnet test (Join-Path $repoRoot "tests\PressureValveDashboard.Core.Tests\PressureValveDashboard.Core.Tests.csproj") -c Release --nologo
& $dotnet publish $projectPath `
    -c Release `
    -r $Runtime `
    --self-contained true `
    -o $publishDir `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -p:Version=$Version `
    -p:AssemblyVersion=$Version.0 `
    -p:FileVersion=$Version.0 `
    --nologo

Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zipPath -CompressionLevel Optimal

Write-Host "Release bundle created:"
Write-Host "  Publish folder: $publishDir"
Write-Host "  Zip file:       $zipPath"
