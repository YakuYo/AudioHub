param(
    [Parameter(Mandatory = $true)][string]$File,
    [switch]$SelfSigned,
    [string]$Thumbprint,
    [string]$Pfx,
    [string]$PfxPassword,
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $File)) { throw "File not found: $File" }
$file = (Resolve-Path $File).Path

if ($SelfSigned) {
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert -ErrorAction SilentlyContinue |
        Where-Object { $_.Subject -like '*CN=YakuYo*' } | Select-Object -First 1
    if (-not $cert) {
        throw "YakuYo self-signed certificate not found. Run .\selfsigned.ps1 first (or create it in Cert:\CurrentUser\My)."
    }
    Write-Host "Signing (self-signed YakuYo): $file"
    try {
        $sig = Set-AuthenticodeSignature -FilePath $file -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $TimestampUrl
    }
    catch {
        Write-Warning ("Timestamp failed, signing without timestamp: " + $_.Exception.Message)
        $sig = Set-AuthenticodeSignature -FilePath $file -Certificate $cert -HashAlgorithm SHA256
    }
    $sig | Format-List Status, StatusMessage, SignerCertificate, TimeStamperCertificate
    if ($sig.Status -ne 'Valid') {
        Write-Warning "Self-signed signature status is $($sig.Status). Other machines will not trust YakuYo unless they install certs\YakuYo.cer; SmartScreen may still warn."
    }
    else {
        Write-Host "Self-signed signature OK (trusted on this machine): $file" -ForegroundColor Green
    }
    return
}

function Find-SignTool {
    $candidates = @()
    foreach ($root in @("${env:ProgramFiles(x86)}\Windows Kits\10\bin", "${env:ProgramFiles}\Windows Kits\10\bin")) {
        if (Test-Path $root) {
            $candidates += Get-ChildItem $root -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -match '\\x64\\' }
        }
    }
    $cmd = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += Get-Item $cmd.Source }
    $best = $candidates | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $best) {
        throw "signtool.exe not found. Install 'Windows SDK Signing Tools for Desktop Apps' from https://developer.microsoft.com/windows/downloads/windows-sdk/"
    }
    return $best.FullName
}

$signtool = Find-SignTool
$signArgs = @('sign', '/fd', 'SHA256', '/td', 'SHA256', '/tr', $TimestampUrl)

if ($Thumbprint) {
    $signArgs += @('/sha1', $Thumbprint)
}
elseif ($Pfx) {
    if (-not (Test-Path $Pfx)) { throw "PFX not found: $Pfx" }
    $signArgs += @('/f', (Resolve-Path $Pfx).Path)
    if ($PfxPassword) { $signArgs += @('/p', $PfxPassword) }
}
else {
    throw "Provide -Thumbprint (certificate store / hardware token) or -Pfx (legacy PFX)."
}

$signArgs += @('/v', $file)
Write-Host "Signing: $file"
Write-Host ("signtool: " + $signtool)
& $signtool @signArgs
if ($LASTEXITCODE -ne 0) { throw "signtool sign failed with exit code $LASTEXITCODE" }

& $signtool verify /pa /v $file
if ($LASTEXITCODE -ne 0) { throw "signtool verify failed with exit code $LASTEXITCODE" }

$sig = Get-AuthenticodeSignature $file
$sig | Format-List Status, StatusMessage, SignerCertificate, TimeStamperCertificate
if ($sig.Status -ne 'Valid') {
    throw "Signature status is $($sig.Status). For a public CA certificate it should be Valid; a self-signed certificate is not trusted and does not fix SmartScreen."
}
Write-Host "Signature OK: $file" -ForegroundColor Green
