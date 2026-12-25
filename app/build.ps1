# AudioHub csc build
# Run:  powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1          (AudioHub_new.exe)
#       powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Deploy  (in-place AudioHub.exe)
#       ... -Sign -Thumbprint <cert thumbprint>   (Authenticode sign after compile)
param(
    [switch]$Deploy,
    [switch]$Sign,
    [switch]$SelfSigned,
    [string]$Thumbprint,
    [string]$Pfx,
    [string]$PfxPassword,
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc not found: $csc" }

$exe = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\AudioHub.exe'))
$bakDir = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\backup'))
$bak = [IO.Path]::GetFullPath((Join-Path $bakDir 'AudioHub_prev.exe'))

# -Deploy compiles straight to AudioHub.exe so the assembly identity stays "AudioHub".
# Without it, build AudioHub_new.exe for the 应用更新.bat flow.
if ($Deploy) {
    if (Test-Path $exe) {
        $p = Get-Process AudioHub -ErrorAction SilentlyContinue
        if ($p) {
            $p.CloseMainWindow() | Out-Null
            Start-Sleep -Seconds 2
            if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
            Start-Sleep -Milliseconds 500
        }
        New-Item -ItemType Directory -Path $bakDir -Force | Out-Null
        if (-not (Test-Path $bak)) { Copy-Item $exe $bak -Force }
    }
    $out = $exe
} else {
    $out = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\AudioHub_new.exe'))
}

$src = Get-ChildItem -Path $PSScriptRoot -Filter *.cs | ForEach-Object { $_.FullName }
$wv2Dir = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\ui\host\lib'))
if (-not (Test-Path (Join-Path $wv2Dir 'Microsoft.Web.WebView2.WinForms.dll'))) {
    throw "WebView2 SDK not found: $wv2Dir"
}
$refs = @(
    'System.dll',
    'System.Core.dll',
    'System.Windows.Forms.dll',
    'System.Drawing.dll',
    'System.Web.Extensions.dll',
    'System.IO.Compression.dll',
    'System.IO.Compression.FileSystem.dll',
    (Join-Path $wv2Dir 'Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $wv2Dir 'Microsoft.Web.WebView2.WinForms.dll')
) | ForEach-Object { '/r:' + $_ }

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/codepage:65001',
    ('/out:' + $out),
    ('/win32icon:' + (Join-Path $PSScriptRoot 'app.ico')),
    ('/win32manifest:' + (Join-Path $PSScriptRoot 'app.manifest')),
    ('/resource:' + (Join-Path $PSScriptRoot 'scrcpy.zip') + ',scrcpy.zip'),
    ('/resource:' + (Join-Path $PSScriptRoot 'logo.png') + ',logo.png')
) + $refs + $src

& $csc $cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
Write-Host "Build OK: $out" -ForegroundColor Green

# WebView2 runtime DLLs must sit next to AudioHub.exe.
$outDir = Split-Path $out -Parent
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll')) {
    Copy-Item (Join-Path $wv2Dir $dll) (Join-Path $outDir $dll) -Force
}

if ($Sign) {
    if (-not $SelfSigned -and -not $Thumbprint -and -not $Pfx) {
        throw "Sign requested but no -Thumbprint, -Pfx or -SelfSigned was provided."
    }
    $signArgs = @{ File = $out; TimestampUrl = $TimestampUrl }
    if ($SelfSigned) { $signArgs.SelfSigned = $true }
    if ($Thumbprint) { $signArgs.Thumbprint = $Thumbprint }
    if ($Pfx) {
        $signArgs.Pfx = $Pfx
        if ($PfxPassword) { $signArgs.PfxPassword = $PfxPassword }
    }
    & (Join-Path $PSScriptRoot 'sign.ps1') @signArgs
}

if ($Deploy) {
    Write-Host "Deployed: $exe (backup: $bak)" -ForegroundColor Green
}
