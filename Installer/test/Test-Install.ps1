# Test-Install.ps1 — Basic verification for VideoDownloader
# Run from the test folder or where the installer is located

$ErrorActionPreference = "Stop"
$Installer = "VideoDownloader-Setup-1.0.0.exe"
$AppDir = "C:\Program Files\VideoDownloader"
$Exe = "$AppDir\VideoDownloader.UI.exe"

Write-Host "=== VideoDownloader Pre-Install Check ===" -ForegroundColor Cyan

# 1. Check installer exists
if (!(Test-Path $Installer)) { Write-Host "✗ Installer not found: $Installer" -ForegroundColor Red; exit 1 }
Write-Host "✓ Installer found: $Installer" -ForegroundColor Green

# 2. Check file size > 40 MB (reasonable for self-contained app)
$size = (Get-Item $Installer).Length
if ($size -lt 40MB) { Write-Host "✗ Installer too small: $('{0:N2}' -f ($size/1MB)) MB" -ForegroundColor Red; exit 1 }
Write-Host "✓ Size: $('{0:N2}' -f ($size/1MB)) MB" -ForegroundColor Green

# 3. Check SHA-256
$hash = (Get-FileHash $Installer -Algorithm SHA256).Hash
Write-Host "✓ SHA-256: $hash" -ForegroundColor Green

# 4. Check VirusTotal (previous run: 0/68 clean)
Write-Host "`n› VirusTotal: https://www.virustotal.com/gui/file/$hash" -ForegroundColor Yellow

Write-Host "`n=== Run installer manually or silently ===" -ForegroundColor Cyan
Write-Host "Silent: .\$Installer /VERYSILENT /SUPPRESSMSGBOXES /NOCANCEL" -ForegroundColor Gray

Write-Host "`n=== Post-Install Checks ===" -ForegroundColor Cyan
if (Test-Path $Exe) {
    Write-Host "✓ App installed at: $Exe" -ForegroundColor Green
    
    # 5. Check app runs
    try {
        $proc = Start-Process $Exe -PassThru
        Start-Sleep -Seconds 2
        if (!$proc.HasExited) {
            Write-Host "✓ App started successfully" -ForegroundColor Green
            $proc.Kill()
        } else { Write-Host "✗ App exited immediately" -ForegroundColor Red }
    } catch { Write-Host "✗ Failed to start app: $_" -ForegroundColor Red }
    
    # 6. Check browser extension
    $extDir = "$AppDir\BrowserExtension"
    if (Test-Path $extDir) {
        Write-Host "✓ Browser extension folder: $extDir" -ForegroundColor Green
        Get-ChildItem $extDir | Select-Object Name
    }
} else {
    Write-Host "! App not yet installed. Run installer first." -ForegroundColor Yellow
}

Write-Host "`n=== Done ===" -ForegroundColor Cyan
