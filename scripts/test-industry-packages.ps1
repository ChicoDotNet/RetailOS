$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$temp = Join-Path ([IO.Path]::GetTempPath()) ("RetailOS-package-smoke-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
$key = [Security.Cryptography.RSA]::Create(2048)
try {
    $private = Join-Path $temp 'private.pem'
    $public = Join-Path $temp 'public.pem'
    [IO.File]::WriteAllText($private, $key.ExportPkcs8PrivateKeyPem())
    [IO.File]::WriteAllText($public, $key.ExportSubjectPublicKeyInfoPem())
    $project = Join-Path $root 'tools/RetailOS.Tools.IndustryPackages'
    $packages = Join-Path $temp 'packages'
    $cache = Join-Path $temp 'cache'
    function Invoke-PackageTool {
        & dotnet run --project $project -c Release --no-build -- @args
        if ($LASTEXITCODE -ne 0) { throw "Package tool failed ($LASTEXITCODE)." }
    }
    $normalized = Join-Path $temp 'publisher-public.spki'
    Invoke-PackageTool normalize-public-key $public $normalized
    $public = $normalized
    Invoke-PackageTool build $private 1.0.0 0.1.0 $packages
    $files = @(Get-ChildItem $packages -Filter '*.retailplugin' -File)
    if ($files.Count -ne 70) { throw "Expected 70 packages; got $($files.Count)." }
    Invoke-PackageTool install-all $public 0.1.0 $packages $cache
    Invoke-PackageTool inspect $public 0.1.0 butchery $cache
    Invoke-PackageTool install $public 0.1.0 (Join-Path $packages 'butchery.retailplugin') $cache
    Write-Host 'Verified 70 synthetic packages, persistent read and repeat installation.'
} finally {
    $key.Dispose()
    Remove-Item $temp -Recurse -Force
}
