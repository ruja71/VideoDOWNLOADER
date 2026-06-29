# Build and package installer for VideoDownloader
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $PSScriptRoot "publish"

Write-Host "=== Publishing VideoDownloader ($Configuration, $Runtime) ==="

# Clean previous publish
if (Test-Path $publishDir) {
    Remove-Item -Recurse -Force $publishDir
}

# Publish self-contained
dotnet publish $root\VideoDownloader.UI\VideoDownloader.UI.csproj `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    --output $publishDir `
    -p:PublishSingleFile=false `
    -p:IncludeNativeLibrariesForSelfExtract=true

if ($LASTEXITCODE -ne 0) {
    Write-Host "Publish failed!" -ForegroundColor Red
    exit 1
}

# Copy BrowserExtension
$extDir = Join-Path $publishDir "BrowserExtension"
if (-not (Test-Path $extDir)) { New-Item -ItemType Directory -Path $extDir -Force | Out-Null }
Copy-Item "$root\BrowserExtension\*" $extDir -Recurse -Force

# Copy icon
Copy-Item "$root\Installer\app-icon.ico" "$publishDir\app-icon.ico" -Force

Write-Host "=== Publish complete! ==="
Write-Host "Published to: $publishDir"
Write-Host ""
Write-Host "Now run Inno Setup on $root\Installer\setup.iss to build the installer."
