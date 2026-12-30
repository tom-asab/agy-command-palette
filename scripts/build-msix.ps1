param(
    [ValidateSet("x64", "arm64")]
    [string]$Architecture = "x64",
    [string]$Configuration = "Release",
    [switch]$SelfSign,
    [string]$CertSubject = "CN=YourPublisher"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot "src\AgyCliCompanion\AgyCliCompanion.csproj"
$manifestPath = Join-Path $repoRoot "src\AgyCliCompanion\Package.appxmanifest"
$publishDir = Join-Path $repoRoot "publish\$Architecture"
$stageDir = Join-Path $repoRoot "msix-stage\$Architecture"
$outDir = Join-Path $repoRoot "out"

$platform = if ($Architecture -eq "arm64") { "ARM64" } else { "x64" }
$rid = "win-$Architecture"

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

Write-Host "Publishing $projectPath ($Configuration / $rid)..."
dotnet publish $projectPath -c $Configuration -r $rid -p:Platform=$platform -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stageDir, (Join-Path $stageDir "Public") | Out-Null

Get-ChildItem $publishDir | Where-Object { $_.Extension -ne ".pdb" -and $_.Name -ne "createdump.exe" } | ForEach-Object {
    Copy-Item $_.FullName -Destination $stageDir -Recurse -Force
}

# Adjust ProcessorArchitecture in staged manifest to match target architecture
$manifestXml = Get-Content $manifestPath -Raw
$manifestXml = $manifestXml -replace 'ProcessorArchitecture="(x64|arm64)"', "ProcessorArchitecture=`"$Architecture`""
Set-Content -Path (Join-Path $stageDir "AppxManifest.xml") -Value $manifestXml -Encoding UTF8
Copy-Item (Join-Path $repoRoot "src\AgyCliCompanion\Public\readme.txt") -Destination (Join-Path $stageDir "Public\readme.txt") -Force

# Locate makeappx.exe and signtool.exe from NuGet cache or Windows Kits
$nugetRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE ".nuget\packages" }
$makeappx = Get-ChildItem (Join-Path $nugetRoot "microsoft.windows.sdk.buildtools") -Recurse -Filter "makeappx.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "\\x64\\" } | Select-Object -First 1 -ExpandProperty FullName
$signtool = Get-ChildItem (Join-Path $nugetRoot "microsoft.windows.sdk.buildtools") -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "\\x64\\" } | Select-Object -First 1 -ExpandProperty FullName

if (-not $makeappx) {
    $makeappx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "makeappx.exe" -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "\\x64\\" } | Select-Object -Last 1 -ExpandProperty FullName
}
if (-not $signtool) {
    $signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "\\x64\\" } | Select-Object -Last 1 -ExpandProperty FullName
}

if (-not $makeappx) {
    throw "makeappx.exe not found in NuGet packages or Windows Kits."
}

$msixPath = Join-Path $outDir "AgyCliCompanion-$Architecture.msix"
& $makeappx pack /o /d $stageDir /p $msixPath

# Also create a portable prebuilt ZIP ready for Developer Mode registration (Add-AppxPackage -Register)
$portableStage = Join-Path $repoRoot "msix-stage\$Architecture-portable"
if (Test-Path $portableStage) { Remove-Item $portableStage -Recurse -Force }
Copy-Item $stageDir $portableStage -Recurse -Force

@'
$ErrorActionPreference = "Stop"
$manifest = Join-Path $PSScriptRoot "AppxManifest.xml"
Write-Host "Registering AGY CLI Companion from $PSScriptRoot ..."
Add-AppxPackage -Register $manifest -ForceApplicationShutdown
Write-Host "Done! Open PowerToys Command Palette and search for 'AGY' or 'AGY Quota'."
Write-Host "Keep this folder in place while the extension is installed."
'@ | Set-Content -Path (Join-Path $portableStage "install.ps1") -Encoding UTF8

@'
$ErrorActionPreference = "Stop"
Get-AppxPackage "*AgyCliCompanion*" | Remove-AppxPackage
Write-Host "AGY CLI Companion uninstalled."
'@ | Set-Content -Path (Join-Path $portableStage "uninstall.ps1") -Encoding UTF8

$zipPath = Join-Path $outDir "AgyCliCompanion-$Architecture-portable.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($portableStage, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Write-Host "Portable ZIP created: $zipPath"

if ($SelfSign) {
    if (-not $signtool) { throw "signtool.exe not found." }
    $certDir = Join-Path $repoRoot "cert"
    New-Item -ItemType Directory -Force -Path $certDir | Out-Null
    $cerPath = Join-Path $certDir "LocalDev.cer"
    $pfxPath = Join-Path $certDir "LocalDev.pfx"
    $pass = [Guid]::NewGuid().ToString("N")

    $rsa = [System.Security.Cryptography.RSA]::Create(2048)
    $req = New-Object System.Security.Cryptography.X509Certificates.CertificateRequest(
        $CertSubject,
        $rsa,
        [System.Security.Cryptography.HashAlgorithmName]::SHA256,
        [System.Security.Cryptography.RSASignaturePadding]::Pkcs1
    )
    $req.CertificateExtensions.Add((New-Object System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension($false, $false, 0, $true)))
    $req.CertificateExtensions.Add((New-Object System.Security.Cryptography.X509Certificates.X509KeyUsageExtension([System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature, $true)))
    $oids = New-Object System.Security.Cryptography.OidCollection
    [void]$oids.Add((New-Object System.Security.Cryptography.Oid("1.3.6.1.5.5.7.3.3")))
    $req.CertificateExtensions.Add((New-Object System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension($oids, $true)))

    $now = [DateTimeOffset]::UtcNow
    $cert = $req.CreateSelfSigned($now.AddMinutes(-5), $now.AddYears(3))
    [System.IO.File]::WriteAllBytes($cerPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
    [System.IO.File]::WriteAllBytes($pfxPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $pass))
    $cert.Dispose()
    $rsa.Dispose()

    & $signtool sign /fd SHA256 /f $pfxPath /p $pass $msixPath
    Write-Host "Self-signed MSIX created: $msixPath (trust $cerPath in LocalMachine\TrustedPeople before sideloading)"
} else {
    Write-Host "Unsigned Store-ready MSIX created: $msixPath"
}
