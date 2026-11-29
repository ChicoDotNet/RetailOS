param([switch]$NoLaunch)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $out = Join-Path $root 'artifacts/hybrid'
    $shell = Join-Path $out 'shell'
    $tools = Join-Path $shell 'tools'
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    & dotnet publish src/RetailOS.Desktop.WinUI -c Release -r win-x64 --self-contained false -o $shell
    if ($LASTEXITCODE -ne 0) { throw 'WinUI publish failed.' }
    & dotnet publish src/RetailOS.Desktop.WinForms -c Release -r win-x64 --self-contained false -o $tools
    if ($LASTEXITCODE -ne 0) { throw 'WinForms publish failed.' }
    foreach ($relative in @('RetailOS.Desktop.WinUI.exe', 'tokens.json', 'tools/RetailOS.Desktop.WinForms.exe', 'tools/design/tokens.json', 'tools/design/preview/index.html', 'tools/design/preview/preview.js', 'tools/design/preview/preview.css')) {
        if (!(Test-Path (Join-Path $shell $relative) -PathType Leaf)) { throw "Missing hybrid asset: $relative" }
    }
    if (!$NoLaunch) { Start-Process (Join-Path $shell 'RetailOS.Desktop.WinUI.exe') -WorkingDirectory $shell }
} finally { Pop-Location }
