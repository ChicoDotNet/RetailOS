param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$IsWindows) { throw 'Windows x64 is required for the branch service candidate.' }
$parsed = [version]$Version
if ($parsed.ToString(4) -ne $Version) { throw 'Expected canonical four-part version.' }
$destination = Join-Path $root "artifacts/branch-service/$Version"
if (Test-Path $destination) { throw 'Version already staged; do not overwrite evidence.' }
$payload = Join-Path $destination 'payload'
& dotnet publish (Join-Path $root 'src/RetailOS.BranchService/RetailOS.BranchService.csproj') -c Release -r win-x64 --self-contained true -o $payload
if ($LASTEXITCODE -ne 0) { throw 'Branch service publish failed.' }
if (!(Test-Path (Join-Path $payload 'RetailOS.BranchService.exe') -PathType Leaf) -or !(Test-Path (Join-Path $payload 'coreclr.dll') -PathType Leaf)) {
    throw 'Expected self-contained branch service assets were not produced.'
}
$files = @(Get-ChildItem $payload -File -Recurse -Force | Sort-Object FullName)
if ($files | Where-Object { $_.Extension -in @('.db','.sqlite','.pfx','.pem','.key') -or $_.Name -match '\.db-(wal|shm)$' }) {
    throw 'Database or private key material must not be staged with the branch service.'
}
$inventory = @($files | ForEach-Object {
    [ordered]@{
        path = [IO.Path]::GetRelativePath($payload,$_.FullName).Replace('\','/')
        bytes = $_.Length
        sha256 = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
})
[ordered]@{
    version = $Version
    entryPoint = 'RetailOS.BranchService.exe'
    architecture = 'win-x64'
    dataRoot = '%LOCALAPPDATA%/RetailOS/Data by default'
    files = $inventory
} | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $destination 'payload-inventory.json') -Encoding utf8
Write-Host "Staged branch service candidate at $destination. HTTPS certificate, Windows service registration, firewall and LAN QA are not configured by this script."
