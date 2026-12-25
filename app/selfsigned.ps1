param(
    [string]$File = (Join-Path $PSScriptRoot '..\AudioHub.exe'),
    [string]$Subject = "CN=YakuYo, O=YakuYo"
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $File)) { throw "File not found: $File" }
$file = (Resolve-Path $File).Path

$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert -ErrorAction SilentlyContinue |
    Where-Object { $_.Subject -like '*CN=YakuYo*' } | Select-Object -First 1

if (-not $cert) {
    Write-Host "Creating self-signed code signing certificate: $Subject"
    $cert = New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $Subject `
        -FriendlyName "AudioHub self-signed (YakuYo)" `
        -KeyUsage DigitalSignature `
        -KeyAlgorithm RSA `
        -KeyLength 3072 `
        -HashAlgorithm SHA256 `
        -KeyExportPolicy NonExportable `
        -CertStoreLocation Cert:\CurrentUser\My `
        -NotAfter (Get-Date).AddYears(5)
}

$certDir = Join-Path $PSScriptRoot '..\certs'
New-Item -ItemType Directory -Path $certDir -Force | Out-Null
$cer = Join-Path $certDir 'YakuYo.cer'
Export-Certificate -Cert $cert -FilePath $cer -Type CERT | Out-Null

# Trust only for the current user, for local verification. This does NOT make
# other users trust the signature, and does NOT remove SmartScreen warnings.
certutil -user -addstore -f Root $cer | Out-Null
certutil -user -addstore -f TrustedPublisher $cer | Out-Null

Write-Host ("Subject : " + $cert.Subject)
Write-Host ("Thumbprint: " + $cert.Thumbprint)
Write-Host ("Public cert: " + $cer)

& (Join-Path $PSScriptRoot 'sign.ps1') -File $file -SelfSigned
