param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$CertificateThumbprint,
    [Parameter(Mandatory)][uri]$DeploymentUrl,
    [uri]$TimestampUrl
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Windows and dotnet-mage are required.' }
if (([version]$Version).ToString(4) -ne $Version) { throw 'Expected canonical four-part version.' }
if (!$DeploymentUrl.IsAbsoluteUri -or $DeploymentUrl.Scheme -ne 'https' -or $DeploymentUrl.UserInfo -or $DeploymentUrl.Query -or $DeploymentUrl.Fragment -or !$DeploymentUrl.AbsolutePath.EndsWith('/RetailOS.application')) {
    throw 'Provide the exact HTTPS URL for RetailOS.application.'
}
if ($TimestampUrl -and (!$TimestampUrl.IsAbsoluteUri -or $TimestampUrl.Scheme -ne 'https')) { throw 'Expected HTTPS timestamp service.' }
$certificate = Get-Item "Cert:\CurrentUser\My\$CertificateThumbprint" -ErrorAction Stop
if (!$certificate.HasPrivateKey -or $certificate.NotBefore -gt (Get-Date) -or $certificate.NotAfter -le (Get-Date)) { throw 'Signing certificate is unavailable or expired.' }
$root = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $root "artifacts/clickonce-stage/$Version"
$payload = Join-Path $stage 'payload'
$inventory = Get-Content (Join-Path $stage 'payload-inventory.json') -Raw | ConvertFrom-Json
if ($inventory.version -ne $Version -or $inventory.entryPoint -ne 'RetailOS.Desktop.WinUI.exe' -or $inventory.architecture -ne 'win-x64') { throw 'Unexpected staged payload.' }
$actual = @(Get-ChildItem $payload -File -Recurse -Force)
if ($actual.Count -ne $inventory.files.Count) { throw 'Staged file count changed.' }
$expected = [System.Collections.Generic.Dictionary[string,object]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($row in $inventory.files) { $expected.Add([string]$row.path, $row) }
foreach ($file in $actual) {
    $relative = [IO.Path]::GetRelativePath($payload,$file.FullName).Replace('\','/')
    if (!$expected.ContainsKey($relative)) { throw "Unexpected file: $relative" }
    $row = $expected[$relative]
    if ($row.bytes -ne $file.Length -or $row.sha256 -ne (Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()) { throw "Staged file changed: $relative" }
}
$destination = Join-Path $root "artifacts/clickonce-signed/$Version"
if (Test-Path $destination) { throw 'Output exists; do not overwrite a prior signing attempt.' }
$versionDir = Join-Path $destination $Version
New-Item -ItemType Directory -Path $versionDir -Force | Out-Null
Copy-Item (Join-Path $payload '*') -Destination $versionDir -Recurse -Force
function Invoke-Mage {
    & dotnet mage @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet-mage failed ($LASTEXITCODE)." }
}
Push-Location $destination
try {
    # Modern .NET ClickOnce requires its launcher; explicitly target the WinUI executable, not WinForms.
    Invoke-Mage -AddLauncher RetailOS.Desktop.WinUI.exe -TargetDirectory $versionDir
    $appManifest = Join-Path $versionDir 'RetailOS.exe.manifest'
    Invoke-Mage -New Application -ToFile $appManifest -FromDirectory $versionDir -Name RetailOS -Version $Version -Processor amd64
    [xml]$manifest = Get-Content $appManifest -Raw
    $entry = $manifest.SelectSingleNode("//*[local-name()='entryPoint']/*[local-name()='commandLine']")
    if (!$entry -or $entry.GetAttribute('file') -ine 'Launcher.exe') { throw 'ClickOnce did not select its launcher. Inspect before signing.' }
    $signArgs = @('-CertHash', $CertificateThumbprint)
    if ($TimestampUrl) { $signArgs += @('-TimestampUri', $TimestampUrl.AbsoluteUri) }
    Invoke-Mage -Sign $appManifest @signArgs
    Invoke-Mage -Verify $appManifest
    $deployment = Join-Path $destination 'RetailOS.application'
    Invoke-Mage -New Deployment -ToFile $deployment -Name RetailOS -Publisher $Publisher -Version $Version -Processor amd64 -Install true -ProviderUrl $DeploymentUrl.AbsoluteUri -AppManifest $appManifest -AppCodeBase "$Version/RetailOS.exe.manifest"
    Invoke-Mage -Sign $deployment @signArgs
    Invoke-Mage -Verify $deployment
    Write-Host "Signed candidate at $destination. No hosting or installation performed. Validate clean Windows install, updates and offline behavior before publishing."
} finally { Pop-Location }
