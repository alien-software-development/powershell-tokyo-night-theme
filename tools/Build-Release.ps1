<#
.SYNOPSIS
    Runs all unit tests and publishes 64-bit (win-x64) and 32-bit (win-x86) single-file offline installers.
#>

[CmdletBinding()]
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$repoRoot = Split-Path -Parent $scriptDir
Set-Location $repoRoot

$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) {
    $dotnet = "dotnet"
}

Write-Host "[1/4] Running unit tests..." -ForegroundColor Cyan
& $dotnet test "installer\TokyoNightInstaller.sln" -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE" }

$distDir = Join-Path $repoRoot "dist"
if (Test-Path $distDir) {
    Remove-Item "$distDir\*" -Recurse -Force -ErrorAction SilentlyContinue
} else {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

function Publish-Arch {
    param([string]$Rid, [string]$OutName)

    Write-Host "[+] Publishing $Rid -> $OutName..." -ForegroundColor Green
    $stageDir = Join-Path $distDir "stage-$Rid"
    if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }

    & $dotnet publish "installer\TokyoNightInstaller\TokyoNightInstaller.csproj" `
        -c $Configuration `
        -r $Rid `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $stageDir

    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $Rid" }

    $srcExe = Join-Path $stageDir "TokyoNightInstaller.exe"
    $dstExe = Join-Path $distDir $OutName
    Move-Item -Path $srcExe -Destination $dstExe -Force
    Remove-Item $stageDir -Recurse -Force
}

Write-Host "[2/4] Publishing 64-bit (win-x64) offline installer..." -ForegroundColor Cyan
Publish-Arch -Rid "win-x64" -OutName "TokyoNightSetup-x64.exe"

Write-Host "[3/4] Publishing 32-bit (win-x86) offline installer..." -ForegroundColor Cyan
Publish-Arch -Rid "win-x86" -OutName "TokyoNightSetup-x86.exe"

Write-Host "[4/4] Generating SHA256SUMS.txt..." -ForegroundColor Cyan
$checksums = foreach ($file in @("TokyoNightSetup-x64.exe", "TokyoNightSetup-x86.exe")) {
    $full = Join-Path $distDir $file
    $hash = (Get-FileHash -Path $full -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $file"
}
[System.IO.File]::WriteAllLines((Join-Path $distDir "SHA256SUMS.txt"), $checksums, [System.Text.UTF8Encoding]::new($false))

Write-Host ""
Get-ChildItem $distDir | Select-Object Name, Length | Format-Table -AutoSize
Write-Host "Build-Release complete." -ForegroundColor Green
