param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+\.\d+$')][string]$Version,
    [string]$PublisherPublicKeyPath, [string]$PublisherCatalogUrl)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$IsWindows) { throw 'Windows x64 is required.' }
$parsed = [version]$Version
if ($parsed.ToString(4) -ne $Version -or @($parsed.Major,$parsed.Minor,$parsed.Build,$parsed.Revision).Where({ $_ -gt 65535 }).Count) { throw 'Invalid canonical four-part deployment version.' }
$destination = Join-Path $root "artifacts/clickonce-stage/$Version"
if (Test-Path $destination) { throw 'Version already staged; use a new version. No existing artifacts are overwritten.' }
& (Join-Path $PSScriptRoot 'run-hybrid.ps1') -NoLaunch -SelfContainedTools
$source = Join-Path $root 'artifacts/hybrid/shell'
$payload = Join-Path $destination 'payload'
New-Item -ItemType Directory -Path $payload -Force | Out-Null
Copy-Item (Join-Path $source '*') -Destination $payload -Recurse -Force
if ($PublisherCatalogUrl -and !$PublisherPublicKeyPath) { throw 'A publisher public key is required for online catalogs.' }
if ($PublisherPublicKeyPath) {
    # Use managed CLI: PowerShell cannot reliably invoke ReadOnlySpan-based PEM import overloads.
    & dotnet run --project (Join-Path $root 'tools/RetailOS.Tools.IndustryPackages') -c Release -- normalize-public-key (Resolve-Path $PublisherPublicKeyPath).Path (Join-Path $payload 'publisher-public.spki')
    if ($LASTEXITCODE -ne 0) { throw 'Publisher public key validation failed.' }
}
if ($PublisherCatalogUrl) {
    $uri = [uri]$PublisherCatalogUrl
    if (!$uri.IsAbsoluteUri -or $uri.Scheme -ne 'https' -or $uri.UserInfo -or $uri.Query -or $uri.Fragment -or !$uri.AbsolutePath.EndsWith('/')) {
        throw 'Publisher catalog URL must be an absolute HTTPS directory ending in slash.'
    }
    [IO.File]::WriteAllText((Join-Path $payload 'publisher-catalog-url.txt'), $uri.AbsoluteUri)
}
$files = @(Get-ChildItem $payload -File -Recurse -Force | Sort-Object FullName)
if ($files.Count -eq 0) { throw 'Empty payload.' }
if ($files | Where-Object { $_.Extension -in @('.db','.sqlite','.pfx','.pem','.key') -or $_.Name -match '\.db-(wal|shm)$' }) { throw 'Unexpected data or key in deployment payload; do not publish.' }
foreach ($relative in @('RetailOS.Desktop.WinUI.exe','tools/RetailOS.Desktop.WinForms.exe','tools/coreclr.dll')) {
    if (!(Test-Path (Join-Path $payload $relative) -PathType Leaf)) { throw "Missing self-contained asset: $relative" }
}
$inventory = @($files | ForEach-Object {
    [ordered]@{ path = [IO.Path]::GetRelativePath($payload,$_.FullName).Replace('\','/'); bytes = $_.Length; sha256 = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
})
[ordered]@{ version = $Version; entryPoint = 'RetailOS.Desktop.WinUI.exe'; architecture = 'win-x64'; files = $inventory } |
    ConvertTo-Json -Depth 5 | Set-Content (Join-Path $destination 'payload-inventory.json') -Encoding utf8
Write-Host "Staged $($files.Count) files at $destination. NOT a signed ClickOnce installer. Manifest generation, signing and clean-machine install/update remain required."
