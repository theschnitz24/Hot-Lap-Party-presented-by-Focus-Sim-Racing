param([switch]$PortableFolder)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Install the .NET 10 SDK, then run build.ps1 again.'
}
$sdk = dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not ($sdk -match '^10\.')) {
    throw 'The .NET 10 SDK is required.'
}
dotnet run --project tests/HotLapParty.Tests.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Party engine tests failed.' }
$project = 'src/HotLapParty/HotLapParty.csproj'
$folder = if ($PortableFolder) { 'dist/portable' } else { 'dist/single-file' }
if (Test-Path $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
$publishArgs = @('publish', $project, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-o', $folder, '-p:PublishTrimmed=false', '-p:DebugType=None', '-p:DebugSymbols=false')
if (-not $PortableFolder) {
    $publishArgs += @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:IncludeAllContentForSelfExtract=true', '-p:EnableCompressionInSingleFile=true')
}
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }
$exe = Join-Path $folder 'HotLapParty.exe'
if (-not (Test-Path $exe)) { throw 'HotLapParty.exe was not produced.' }
if (-not $PortableFolder) {
    # Embedded Ui.html is served directly by Kestrel; no IIS or static assets are used.
    foreach ($metadata in @('HotLapParty.staticwebassets.endpoints.json', 'web.config')) {
        $path = Join-Path $folder $metadata
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
    $extra = @(Get-ChildItem -LiteralPath $folder -File -Recurse | Where-Object { $_.FullName -ne (Resolve-Path $exe).Path })
    if ($extra.Count -gt 0) { throw 'Single-file output has additional files; use -PortableFolder until packaging is corrected.' }
}
Get-FileHash -Algorithm SHA256 $exe | Format-List
Write-Host "Built: $((Resolve-Path $exe).Path)"
