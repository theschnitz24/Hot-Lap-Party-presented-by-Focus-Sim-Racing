param([string]$Payload, [string]$Version = '0.1.0', [switch]$InstallCompiler)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!$Payload) {
    $Payload = if (Test-Path './HotLapParty.exe') { './HotLapParty.exe' } else { './dist/single-file/HotLapParty.exe' }
}
$Payload = (Resolve-Path -LiteralPath $Payload).Path
function Find-Compiler {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    foreach ($root in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, "$env:LOCALAPPDATA\Programs")) {
        if ($root) {
            $candidate = Join-Path $root 'Inno Setup 6\ISCC.exe'
            if (Test-Path -LiteralPath $candidate) { return $candidate }
        }
    }
}
$compiler = Find-Compiler
if (!$compiler -and $InstallCompiler) {
    winget install --id JRSoftware.InnoSetup --exact --accept-package-agreements --accept-source-agreements
    $compiler = Find-Compiler
}
if (!$compiler) { throw 'Install Inno Setup 6 from https://jrsoftware.org/isinfo.php or rerun with -InstallCompiler.' }
& $compiler "/DPayload=$Payload" "/DVersion=$Version" (Join-Path $PSScriptRoot 'installer\HotLapParty.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compiler failed.' }
$setup = Join-Path $PSScriptRoot "dist\installer\HotLapParty-Setup-v$Version.exe"
if (!(Test-Path -LiteralPath $setup)) { throw 'Expected installer not found.' }
Get-FileHash -Algorithm SHA256 -LiteralPath $setup | Format-List
Write-Host "Installer: $setup"
