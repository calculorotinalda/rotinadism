# build_all.ps1 - Full build script for RotinaDISM
# -----------------------------------------------------------
# Automates the entire build process:
#   1. Restore and build .NET projects
#   2. Publish the WPF UI as a single-file self-contained exe
#   3. Build the MSI Installer using WiX v4/v5 SDK (via dotnet build)
#   4. Open the generated MSI for a quick sanity check
# -----------------------------------------------------------

# Helper logging functions (pure ASCII)
function Write-Log {
    param([string]$msg)
    Write-Host "[INFO] $msg"
}
function Write-ErrorLog {
    param([string]$msg)
    Write-Host "[ERROR] $msg" -ForegroundColor Red
}

# ---------- 1. Restore NuGet packages ----------
Write-Log "Restoring NuGet packages for all projects..."
$projects = @(
    "RotinaDISM.Core\RotinaDISM.Core.csproj",
    "RotinaDISM.Infrastructure\RotinaDISM.Infrastructure.csproj",
    "RotinaDISM.UI\RotinaDISM.UI.csproj",
    "Installer\RotinaDISM.wixproj"
)
foreach ($proj in $projects) {
    Write-Log "dotnet restore $proj"
    dotnet restore $proj
    if ($LASTEXITCODE -ne 0) {
        Write-ErrorLog "Restore failed for $proj"
        exit 1
    }
}

# ---------- 2. Build library projects ----------
Write-Log "Building library projects in Release configuration..."
dotnet build "RotinaDISM.Core\RotinaDISM.Core.csproj" -c Release
if ($LASTEXITCODE -ne 0) {
    Write-ErrorLog "Build failed for RotinaDISM.Core"
    exit 1
}
dotnet build "RotinaDISM.Infrastructure\RotinaDISM.Infrastructure.csproj" -c Release
if ($LASTEXITCODE -ne 0) {
    Write-ErrorLog "Build failed for RotinaDISM.Infrastructure"
    exit 1
}

# ---------- 3. Publish UI as single-file exe ----------
$publishDir = "RotinaDISM.UI\publish_portable"
Write-Log "Publishing UI to $publishDir"
$publishArgs = @(
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:PublishReadyToRun=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-o", $publishDir
)

dotnet publish "RotinaDISM.UI\RotinaDISM.UI.csproj" @publishArgs
if ($LASTEXITCODE -ne 0) {
    Write-ErrorLog "UI publish failed"
    exit 1
}

$exePath = Join-Path $publishDir "RotinaDISM.UI.exe"
if (-not (Test-Path $exePath)) {
    Write-ErrorLog "Expected exe not found at $exePath"
    exit 1
}
Write-Log "Executable published successfully."

# ---------- 4. Build the MSI with WiX SDK (dotnet build) ----------
Write-Log "Building the installer project via dotnet build..."
dotnet build "Installer\RotinaDISM.wixproj" -c Release
if ($LASTEXITCODE -ne 0) {
    Write-ErrorLog "Installer build failed"
    exit 1
}

# Find the generated MSI file in the Installer's bin folder
$msiFile = Get-ChildItem -Path "Installer\bin" -Filter "*.msi" -Recurse | Select-Object -First 1

if ($msiFile) {
    $destMsi = "RotinaDISM.msi"
    Write-Log "MSI generated successfully: $($msiFile.FullName)"
    Write-Log "Copying MSI to root directory as $destMsi"
    Copy-Item -Path $msiFile.FullName -Destination $destMsi -Force
    
    Write-Log "Opening the installer for a quick sanity check..."
    Start-Process $destMsi
} else {
    Write-ErrorLog "MSI file was not found under Installer\bin folder."
    exit 1
}

Write-Log "Build script finished."
