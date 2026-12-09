$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw ".NET 10 SDK is required. Install it from https://dotnet.microsoft.com/download/dotnet/10.0"
    }
    if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
        throw "Node.js 20 or newer is required. Install it from https://nodejs.org/"
    }

    $sdk = [version](dotnet --version)
    if ($sdk.Major -lt 10) { throw "The .NET 10 SDK is required; found $sdk." }
    $nodeVersionText = (node --version).TrimStart("v")
    $nodeVersion = [version]$nodeVersionText
    if ($nodeVersion.Major -lt 20) { throw "Node.js 20 or newer is required; found $nodeVersion." }

    Write-Host "Running .NET smoke tests..."
    dotnet run --project tests/RotationEngine.SmokeTests
    if ($LASTEXITCODE -ne 0) { throw ".NET smoke tests failed with exit code $LASTEXITCODE." }

    Write-Host "Running isolated BMR encounter replay (Release)..."
    dotnet run --project tests/BmrUwu.Replay --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Isolated BMR encounter replay failed with exit code $LASTEXITCODE." }

    Write-Host "Building Xaiver MCH Test Bench..."
    dotnet build tools/MchTestBench/MchTestBench.csproj --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "MCH Test Bench build failed with exit code $LASTEXITCODE." }

    Write-Host "Running timeline editor tests..."
    node --test web/tests/*.test.mjs
    if ($LASTEXITCODE -ne 0) { throw "Timeline tests failed with exit code $LASTEXITCODE." }

    Write-Host "All local verification checks passed."
}
finally {
    Pop-Location
}
