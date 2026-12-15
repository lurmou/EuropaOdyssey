param(
    [string]$Configuration = "Release",
    [string]$BarotraumaDir = "",
    [switch]$SkipTests,
    [switch]$AllowRunningGame
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

if (-not $AllowRunningGame) {
    $running = Get-Process -Name "Barotrauma" -ErrorAction SilentlyContinue
    if ($running) {
        throw "Barotrauma.exe is currently running (PID: $($running.Id -join ', ')). Please close the game before building so bin/ DLLs are not locked."
    }
}

$msbuildArgs = @("-c", $Configuration)
if (-not [string]::IsNullOrWhiteSpace($BarotraumaDir)) {
    $msbuildArgs += "-p:BarotraumaDir=$BarotraumaDir"
}

Write-Host "=== Building EuropaOdyssey.Client ($Configuration) ===" -ForegroundColor Cyan
dotnet build (Join-Path $root "ClientSource\EuropaOdyssey.Client.csproj") @msbuildArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== Building EuropaOdyssey.Server ($Configuration) ===" -ForegroundColor Cyan
dotnet build (Join-Path $root "ServerSource\EuropaOdyssey.Server.csproj") @msbuildArgs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not $SkipTests) {
    Write-Host "=== Running EuropaOdyssey.Tests ($Configuration) ===" -ForegroundColor Cyan
    dotnet test (Join-Path $root "Tests\EuropaOdyssey.Tests.csproj") @msbuildArgs
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$clientDll = Join-Path $root "bin\Client\EuropaOdyssey.Client.dll"
$serverDll = Join-Path $root "bin\Server\EuropaOdyssey.Server.dll"

if (-not (Test-Path $clientDll)) { throw "Missing output: $clientDll" }
if (-not (Test-Path $serverDll)) { throw "Missing output: $serverDll" }

Write-Host "=== Auditing Content & Localization ===" -ForegroundColor Cyan
$zhXml = [xml](Get-Content -Raw -Encoding UTF8 (Join-Path $root "Content\Texts\ChineseSimplified.xml"))
$enXml = [xml](Get-Content -Raw -Encoding UTF8 (Join-Path $root "Content\Texts\English.xml"))
$zhKeys = @($zhXml.infotexts.ChildNodes | Where-Object { $_.NodeType -eq 'Element' } | ForEach-Object { $_.Name }) | Sort-Object -Unique
$enKeys = @($enXml.infotexts.ChildNodes | Where-Object { $_.NodeType -eq 'Element' } | ForEach-Object { $_.Name }) | Sort-Object -Unique
$diff = Compare-Object -ReferenceObject $zhKeys -DifferenceObject $enKeys
if ($diff) {
    $diff | Format-Table | Out-String | Write-Host -ForegroundColor Red
    throw "Localization key mismatch between ChineseSimplified.xml and English.xml!"
}
Write-Host "Localization parity verified: $($zhKeys.Count) keys, KEY_DIFF = 0" -ForegroundColor Green

$overrideHits = Get-ChildItem -Path (Join-Path $root "Content"), (Join-Path $root "filelist.xml") -Recurse -File -Include *.xml |
    Select-String -Pattern '<\s*Override\b' -CaseSensitive:$false
if ($overrideHits) {
    throw "Forbidden <Override> tag found in XML content!"
}
Write-Host "Zero <Override> tags verified." -ForegroundColor Green

Write-Host "=== Auditing Server.dll TypeRefs ===" -ForegroundColor Cyan
dotnet test (Join-Path $root "Tests\EuropaOdyssey.Tests.csproj") -c $Configuration --no-build --filter "FullyQualifiedName~ServerAssembly_HasZeroClientUiOrGraphicsTypeRefs" | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Server.dll TypeRef audit failed!"
}
Write-Host "Server.dll TypeRef audit passed: 0 forbidden Client TypeRefs." -ForegroundColor Green

Write-Host "=== Build Succeeded ===" -ForegroundColor Green
Get-Item $clientDll, $serverDll | Select-Object FullName, Length, LastWriteTime
