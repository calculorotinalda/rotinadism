# build_portable.ps1 - Fast portable build script for RotinaDISM
# Usage:
#   .\build_portable.ps1                     # Uses version from Directory.Build.props
#   .\build_portable.ps1 -Version 2.8.0      # Bumps version and builds portable EXE
#   .\build_portable.ps1 -CopyToDesktop      # Also copies RotinaDISM_Portable.exe to Desktop

param(
    [string]$Version = "",
    [switch]$CopyToDesktop
)

$ErrorActionPreference = "Stop"
$propsPath = Join-Path $PSScriptRoot "Directory.Build.props"
$issPath = Join-Path $PSScriptRoot "setup.iss"

if ($Version -ne "") {
    Write-Host "[INFO] Updating version to $Version in Directory.Build.props and setup.iss..."
    $propsContent = Get-Content $propsPath -Raw
    $propsContent = $propsContent -replace "<Version>[^<]+</Version>", "<Version>$Version</Version>"
    $propsContent = $propsContent -replace "<AssemblyVersion>[^<]+</AssemblyVersion>", "<AssemblyVersion>$Version.0</AssemblyVersion>"
    $propsContent = $propsContent -replace "<FileVersion>[^<]+</FileVersion>", "<FileVersion>$Version.0</FileVersion>"
    Set-Content -Path $propsPath -Value $propsContent -Encoding UTF8

    if (Test-Path $issPath) {
        $issContent = Get-Content $issPath -Raw
        $issContent = $issContent -replace '#define MyAppVersion "[^"]+"', "#define MyAppVersion `"$Version`""
        Set-Content -Path $issPath -Value $issContent -Encoding UTF8
    }
}

[xml]$propsXml = Get-Content $propsPath
$currentVersion = $propsXml.Project.PropertyGroup.Version
Write-Host "[INFO] Building RotinaDISM Portable v$currentVersion..."

$publishDir = Join-Path $PSScriptRoot "RotinaDISM.UI\publish_portable"
if (Test-Path $publishDir) {
    Remove-Item (Join-Path $publishDir "*") -Recurse -Force
}

dotnet publish (Join-Path $PSScriptRoot "RotinaDISM.UI\RotinaDISM.UI.csproj") `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $publishDir

if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] Portable publish failed." -ForegroundColor Red
    exit $LASTEXITCODE
}

$exePath = Join-Path $publishDir "RotinaDISM.UI.exe"
Write-Host "[OK] Built: $exePath"

if ($CopyToDesktop) {
    $desktop = [Environment]::GetFolderPath("Desktop")
    $destPath = Join-Path $desktop "RotinaDISM_Portable.exe"
    Copy-Item -Path $exePath -Destination $destPath -Force
    Write-Host "[OK] Copied to Desktop: $destPath"
}
