#Requires -RunAsAdministrator
<#
.SYNOPSIS
  Build MagicKeyboard dengan manifest uiAccess="true", membuat sertifikat self-signed lokal,
  menandatangani MagicKeyboard.exe, dan menginstalnya ke C:\Program Files\MagicKeyboard.
  Syarat resmi Windows 11 agar InjectSyntheticPointerInput / Multi-Touch Pinch diizinkan oleh OS.
#>
$ErrorActionPreference = "Stop"

$ProjectDir = $PSScriptRoot
$PublishDir = Join-Path $ProjectDir "bin\Release\uiaccess"
$InstallDir = "C:\Program Files\MagicKeyboard"
$CertSubject = "CN=MagicKeyboard Local UIAccess"

Write-Host "1. Publish MagicKeyboard dengan uiAccess=true..." -ForegroundColor Cyan
dotnet publish (Join-Path $ProjectDir "MagicKeyboard.csproj") -c Release -r win-x64 --no-self-contained -p:EnableUiAccess=true -o $PublishDir

$ExePath = Join-Path $PublishDir "MagicKeyboard.exe"
if (-not (Test-Path $ExePath)) {
    throw "MagicKeyboard.exe tidak ditemukan di $PublishDir"
}

Write-Host "2. Menyiapkan sertifikat Code Signing lokal..." -ForegroundColor Cyan
$cert = Get-ChildItem Cert:\LocalMachine\My | Where-Object { $_.Subject -eq $CertSubject } | Select-Object -First 1
if (-not $cert) {
    $cert = New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $CertSubject `
        -CertStoreLocation "Cert:\LocalMachine\My" `
        -NotAfter (Get-Date).AddYears(5)
}

# Percayakan sertifikat di Root & TrustedPeople agar Windows mengizinkan uiAccess="true"
$tempCer = Join-Path $env:TEMP "magickeyboard_uiaccess.cer"
Export-Certificate -Cert $cert -FilePath $tempCer -Force | Out-Null
Import-Certificate -FilePath $tempCer -CertStoreLocation "Cert:\LocalMachine\Root" | Out-Null
Import-Certificate -FilePath $tempCer -CertStoreLocation "Cert:\LocalMachine\TrustedPeople" | Out-Null
Remove-Item $tempCer -ErrorAction SilentlyContinue

Write-Host "3. Menandatangani MagicKeyboard.exe..." -ForegroundColor Cyan
$sig = Set-AuthenticodeSignature -FilePath $ExePath -Certificate $cert
if ($sig.Status -ne "Valid") {
    throw "Penandatanganan gagal: $($sig.StatusMessage)"
}

Write-Host "4. Menyalin ke $InstallDir..." -ForegroundColor Cyan
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Copy-Item -Path (Join-Path $PublishDir "*") -Destination $InstallDir -Recurse -Force

Write-Host ""
Write-Host "Selesai! Jalankan dari PowerShell dengan perintah:" -ForegroundColor Green
Write-Host "  & `"$InstallDir\MagicKeyboard.exe`"" -ForegroundColor Yellow
