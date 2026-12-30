$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "GameBarWidget\GameBarWidget.csproj"
$artifacts = Join-Path $PSScriptRoot "artifacts"
$subject = "CN=YouTubeMusicGameBarWidget"
$temporaryBuildDirectory = Join-Path $env:TEMP ("YouTubeMusicGameBar-build-" + [Guid]::NewGuid().ToString("N"))
$temporaryPayload = Join-Path $env:TEMP ("YouTubeMusicGameBar-" + [Guid]::NewGuid().ToString("N") + ".zip")
$temporaryPayloadDirectory = Join-Path $temporaryBuildDirectory "payload"
$temporaryPackageDirectory = Join-Path $temporaryBuildDirectory "packages"
$certificatePath = Join-Path $temporaryBuildDirectory "YouTubeMusicGameBarWidget.cer"
$installerOutput = Join-Path $temporaryBuildDirectory "installer"
$installerProject = Join-Path $PSScriptRoot "GameBarWidgetInstaller\GameBarWidgetInstaller.csproj"
$certificate = $null

try {
    New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
    New-Item -ItemType Directory -Path $temporaryBuildDirectory -Force | Out-Null
    New-Item -ItemType Directory -Path $temporaryPackageDirectory -Force | Out-Null

    $vswhere = "C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe"
    $msbuild = $null
    if (Test-Path $vswhere) {
        $installation = & $vswhere -latest -products "*" -property installationPath
        if ($installation) {
            $candidate = Join-Path $installation "MSBuild\Current\Bin\MSBuild.exe"
            if (Test-Path $candidate) {
                $msbuild = $candidate
            }
        }
    }
    if (-not $msbuild) {
        $msbuild = Get-ChildItem "C:\Program Files*\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\MSBuild.exe" -ErrorAction SilentlyContinue |
            Where-Object { Test-Path (Join-Path $_.Directory.Parent.Parent.FullName "Microsoft\WindowsXaml") } |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (-not $msbuild) {
        throw "No se encontró MSBuild de Visual Studio. Instala Visual Studio 2022 con el workload 'Universal Windows Platform development'."
    }

    $certificate = Get-ChildItem Cert:\CurrentUser\My |
        Where-Object { $_.Subject -eq $subject -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1
    if (-not $certificate) {
        $certificate = New-SelfSignedCertificate `
            -Type Custom `
            -Subject $subject `
            -KeyUsage DigitalSignature `
            -KeyExportPolicy NonExportable `
            -FriendlyName "YouTube Music Game Bar Widget (local test)" `
            -CertStoreLocation Cert:\CurrentUser\My `
            -NotAfter (Get-Date).AddYears(5) `
            -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3")
    }
    Export-Certificate -Cert $certificate -FilePath $certificatePath | Out-Null

    & $msbuild $project /restore /m `
        /p:Configuration=Release `
        /p:DebugSymbols=false `
        /p:DebugType=None `
        /p:Platform=x64 `
        /p:AppxPackageSigningEnabled=true `
        "/p:AppxPackageDir=$temporaryPackageDirectory\" `
        "/p:PackageCertificateThumbprint=$($certificate.Thumbprint)"
    if ($LASTEXITCODE -ne 0) {
        throw "La compilación del widget falló (MSBuild exit code $LASTEXITCODE)."
    }

    $packageDirectory = Get-ChildItem -LiteralPath $temporaryPackageDirectory -Directory -Filter "GameBarWidget_*_x64_Test" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $packageDirectory) {
        throw "No se encontró la carpeta de distribución del paquete MSIX."
    }
    $msix = Get-ChildItem -LiteralPath $packageDirectory.FullName -Filter "*.msix" -File | Select-Object -First 1
    $x64Dependencies = Join-Path $packageDirectory.FullName "Dependencies\x64"
    if (-not $msix -or -not (Test-Path -LiteralPath $x64Dependencies)) {
        throw "Faltan el paquete MSIX o sus dependencias x64."
    }

    New-Item -ItemType Directory -Path $temporaryPayloadDirectory -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $temporaryPayloadDirectory "Dependencies\x64") -Force | Out-Null
    Copy-Item -LiteralPath $msix.FullName -Destination $temporaryPayloadDirectory
    Copy-Item -LiteralPath $msix.FullName -Destination (Join-Path $artifacts "YouTubeMusic.GameBarWidget.msix") -Force
    Copy-Item -LiteralPath $certificatePath -Destination $temporaryPayloadDirectory
    Copy-Item -LiteralPath $certificatePath -Destination (Join-Path $artifacts "YouTubeMusicGameBarWidget.cer") -Force
    Get-ChildItem -LiteralPath $x64Dependencies -Filter "*.appx" -File | Copy-Item -Destination (Join-Path $temporaryPayloadDirectory "Dependencies\x64")
    Compress-Archive -Path (Join-Path $temporaryPayloadDirectory "*") -DestinationPath $temporaryPayload -CompressionLevel Optimal

    & dotnet publish $installerProject `
        --configuration Release `
        "/p:DebugSymbols=false" `
        "/p:DebugType=None" `
        --runtime win-x64 `
        --self-contained true `
        --output $installerOutput `
        "/p:PublishSingleFile=true" `
        "/p:IncludeNativeLibrariesForSelfExtract=true" `
        "/p:EnableCompressionInSingleFile=true" `
        "/p:PayloadArchive=$temporaryPayload"
    if ($LASTEXITCODE -ne 0) {
        throw "La compilación del instalador EXE falló (dotnet exit code $LASTEXITCODE)."
    }
    $signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Filter "signtool.exe" -Recurse |
        Where-Object { $_.DirectoryName -match "\\x64$" } |
        Sort-Object { [version]$_.Directory.Parent.Name } -Descending |
        Select-Object -First 1
    if (-not $signtool) {
        throw "No se encontró SignTool del Windows SDK para firmar el instalador EXE."
    }

    $installerExe = Join-Path $installerOutput "GameBarWidgetInstaller.exe"
    & $signtool.FullName sign /fd SHA256 /sha1 $certificate.Thumbprint $installerExe
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudo firmar el instalador EXE (SignTool exit code $LASTEXITCODE)."
    }
    Copy-Item -LiteralPath $installerExe -Destination (Join-Path $artifacts "Instalar YouTube Music Game Bar.exe") -Force

    Write-Host "Paquete e instalador EXE firmados con '$($certificate.Thumbprint)'. Instalador único en '$artifacts'."
} finally {
    if (Test-Path $temporaryPayload) {
        Remove-Item -LiteralPath $temporaryPayload -Force
    }
    if (Test-Path $temporaryPayloadDirectory) {
        Remove-Item -LiteralPath $temporaryPayloadDirectory -Recurse -Force
    }
    if (Test-Path $temporaryBuildDirectory) {
        Remove-Item -LiteralPath $temporaryBuildDirectory -Recurse -Force
    }
}
