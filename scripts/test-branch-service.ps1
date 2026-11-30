$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$temp = Join-Path ([IO.Path]::GetTempPath()) ("RetailOS-branch-service-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$stdout = Join-Path $temp 'stdout.log'
$stderr = Join-Path $temp 'stderr.log'
$oldRoot = $env:RETAILOS_DATA_ROOT
$oldBind = $env:RETAILOS_BRANCH_BIND
$oldLan = $env:RETAILOS_BRANCH_ALLOW_LAN
$env:RETAILOS_DATA_ROOT = Join-Path $temp 'data'
$env:RETAILOS_BRANCH_BIND = 'http://127.0.0.1:5187'
$env:RETAILOS_BRANCH_ALLOW_LAN = 'false'
$process = $null
try {
    $project = Join-Path $root 'src/RetailOS.BranchService/RetailOS.BranchService.csproj'
    $process = Start-Process dotnet -ArgumentList @('run','--project',$project,'-c','Release','--no-build') -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    $healthy = $false
    for ($i = 0; $i -lt 40; $i++) {
        if ($process.HasExited) { break }
        try {
            $health = Invoke-RestMethod 'http://127.0.0.1:5187/health' -TimeoutSec 1
            if ($health.status -eq 'ok' -and $health.schema -eq 1) { $healthy = $true; break }
        } catch { Start-Sleep -Milliseconds 250 }
    }
    if (!$healthy) {
        $details = if (Test-Path $stderr) { Get-Content $stderr -Raw } else { '' }
        throw "Branch service failed health check. $details"
    }
    $unauthorized = Invoke-WebRequest 'http://127.0.0.1:5187/api/v1/catalog/search?q=test' -SkipHttpErrorCheck -TimeoutSec 3
    if ($unauthorized.StatusCode -ne 401) { throw "Expected unauthenticated business request to return 401; got $($unauthorized.StatusCode)." }
    $badPair = Invoke-WebRequest 'http://127.0.0.1:5187/api/v1/pair/redeem' -Method Post -ContentType 'application/json' -Body '{"code":"00000000000000000000"}' -SkipHttpErrorCheck -TimeoutSec 3
    if ($badPair.StatusCode -ne 401) { throw "Expected invalid pairing to return 401; got $($badPair.StatusCode)." }
    Write-Host 'Branch service loopback health and unauthenticated boundary verified.'
} finally {
    if ($process -and !$process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    $env:RETAILOS_DATA_ROOT = $oldRoot
    $env:RETAILOS_BRANCH_BIND = $oldBind
    $env:RETAILOS_BRANCH_ALLOW_LAN = $oldLan
    Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
}
