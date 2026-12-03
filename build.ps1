param(
    [switch]$NoPayload
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$launcher = Join-Path $root "src\Launcher"
$dist = Join-Path $root "dist"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$payload = Join-Path $root "build\payload.zip"
$icon = Join-Path $root "assets\flamingo64.ico"

if (-not (Test-Path $csc)) { throw "No encuentro csc.exe de .NET Framework 4.8 en $csc" }
New-Item -ItemType Directory -Force -Path $dist | Out-Null

if (-not (Test-Path $icon)) { & (Join-Path $root "tools\make-icon.ps1") }

$wpf = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\WPF"
$refs = @(
    "System.dll",
    "System.Core.dll",
    "System.Xml.dll",
    "System.Management.dll",
    "System.Windows.Forms.dll",
    "System.Drawing.dll",
    "System.IO.Compression.dll",
    "System.IO.Compression.FileSystem.dll",
    "System.Xaml.dll",
    "$wpf\PresentationFramework.dll",
    "$wpf\PresentationCore.dll",
    "$wpf\WindowsBase.dll"
)

$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/debug-",
    "/out:$dist\Flamingo64.exe",
    "/win32icon:$icon",
    "/win32manifest:$launcher\app.manifest",
    "/resource:$launcher\Ui.xaml,Ui.xaml"
)

foreach ($r in $refs) { $cscArgs += "/r:$r" }

if (-not $NoPayload) {
    if (-not (Test-Path $payload)) {
        throw "Falta build\payload.zip. Ejecuta tools\build-payload.ps1 -Source <carpeta Foxhound> o usa -NoPayload."
    }
    $cscArgs += "/resource:$payload,payload.zip"
    Write-Host ("Incluyendo paquete de {0:N1} MB" -f ((Get-Item $payload).Length / 1MB))
}

$cscArgs += (Get-ChildItem $launcher -Filter *.cs | ForEach-Object { $_.FullName })

Write-Host "Compilando Flamingo64.exe..."
& $csc $cscArgs
if ($LASTEXITCODE -ne 0) { throw "La compilación falló con código $LASTEXITCODE" }

$exe = Join-Path $dist "Flamingo64.exe"
Write-Host ("Listo: {0} ({1:N1} MB)" -f $exe, ((Get-Item $exe).Length / 1MB))

