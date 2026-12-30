param(
    [string]$ArtifactsPath = (Join-Path $PSScriptRoot "artifacts")
)

$ErrorActionPreference = "Stop"
$package = Get-ChildItem -LiteralPath $ArtifactsPath -Filter "*.msix" -File -Recurse | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$certificate = Get-ChildItem -LiteralPath $ArtifactsPath -Filter "*.cer" -File | Select-Object -First 1

if (-not $package) {
    throw "No se encontró el paquete MSIX en '$ArtifactsPath'. Ejecuta primero build-widget.ps1."
}
if (-not $certificate) {
    throw "No se encontró el certificado de prueba en '$ArtifactsPath'. Ejecuta primero build-widget.ps1."
}

$dependenciesPath = Join-Path $package.DirectoryName "Dependencies\x64"
$dependencies = @()
if (Test-Path -LiteralPath $dependenciesPath) {
    $dependencies = @(Get-ChildItem -LiteralPath $dependenciesPath -Filter "*.appx" -File)
}

$trustedCertificate = Import-Certificate -FilePath $certificate.FullName -CertStoreLocation Cert:\CurrentUser\TrustedPeople
try {
    if ($dependencies.Count -gt 0) {
        Add-AppxPackage -Path $package.FullName -DependencyPath $dependencies.FullName
    } else {
        Add-AppxPackage -Path $package.FullName
    }
} catch {
    Remove-Item -LiteralPath $trustedCertificate.PSPath -Force -ErrorAction SilentlyContinue
    throw "No se pudo instalar el widget. Comprueba que Xbox Game Bar y el runtime WebView2 estén instalados. Detalle: $($_.Exception.Message)"
}

Write-Host "Widget instalado. Pulsa Win+G y abre 'YouTube Music' desde la galería de widgets."
