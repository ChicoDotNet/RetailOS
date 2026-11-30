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
    $seedLines = @(& dotnet run --project (Join-Path $root 'tools/RetailOS.Tools.BranchSeed') -c Release --no-build -- $env:RETAILOS_DATA_ROOT)
    if ($LASTEXITCODE -ne 0 -or $seedLines.Count -eq 0) { throw 'Synthetic branch seed failed.' }
    $seed = $seedLines[-1] | ConvertFrom-Json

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
    $badPairBody = @{ code = '00000000000000000000' } | ConvertTo-Json -Compress
    $badPair = Invoke-WebRequest 'http://127.0.0.1:5187/api/v1/pair/redeem' -Method Post -ContentType 'application/json' -Body $badPairBody -SkipHttpErrorCheck -TimeoutSec 3
    if ($badPair.StatusCode -ne 401) { throw "Expected invalid pairing to return 401; got $($badPair.StatusCode)." }

    $pairBody = @{ code = $seed.Code } | ConvertTo-Json -Compress
    $credential = Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/pair/redeem' -Method Post -ContentType 'application/json' -Body $pairBody -TimeoutSec 3
    if (!$credential.terminalId -or !$credential.secret) { throw 'Pairing did not return terminal credentials.' }

    $terminalHeaders = @{
        'X-RetailOS-Terminal-Id' = [string]$credential.terminalId
        'X-RetailOS-Terminal-Secret' = [string]$credential.secret
    }
    $loginBody = @{ username = $seed.username; password = $seed.password } | ConvertTo-Json -Compress
    $login = Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/session/login' -Method Post -Headers $terminalHeaders -ContentType 'application/json' -Body $loginBody -TimeoutSec 3
    if (!$login.token) { throw 'Branch user login did not return a token.' }

    $authHeaders = @{}
    foreach ($key in $terminalHeaders.Keys) { $authHeaders[$key] = $terminalHeaders[$key] }
    $authHeaders['Authorization'] = "Bearer $($login.token)"

    $products = @(Invoke-RestMethod "http://127.0.0.1:5187/api/v1/catalog/search?q=$($seed.sku)" -Headers $authHeaders -TimeoutSec 3)
    if ($products.Count -ne 1 -or $products[0].sku -ne $seed.sku) { throw 'Authenticated catalog contract failed.' }
    $lists = @(Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/prices/lists' -Headers $authHeaders -TimeoutSec 3)
    if ($lists.Count -ne 1) { throw 'Expected one synthetic retail price list.' }

    $product = $products[0]
    $list = $lists[0]
    $quoteUrl = "http://127.0.0.1:5187/api/v1/prices/quote?productId=$($product.id)&listId=$($list.id)&quantity=1"
    $quote = Invoke-RestMethod $quoteUrl -Headers $authHeaders -TimeoutSec 3
    if ([decimal]$quote.unitPrice -ne 25) { throw 'Synthetic price quote changed unexpectedly.' }

    $shiftId = [guid]::NewGuid()
    $openBody = @{ id = $shiftId; opening = 100 } | ConvertTo-Json -Compress
    $open = Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/shifts/open' -Method Post -Headers $authHeaders -ContentType 'application/json' -Body $openBody -TimeoutSec 3
    if ([int]$open.status -ne 0) { throw "Opening shift failed with status $($open.status)." }

    $saleId = [guid]::NewGuid()
    $lineId = [guid]::NewGuid()
    $checkoutBody = @{
        saleId = $saleId
        listId = [guid]$list.id
        cashReceived = 50
        lines = @(@{
            id = $lineId
            discount = 0
            quote = @{
                productId = [guid]$product.id
                productVersion = [int]$product.version
                priceListId = [guid]$list.id
                ruleId = [guid]$quote.ruleId
                ruleVersion = [int]$quote.ruleVersion
                sku = [string]$product.sku
                name = [string]$product.name
                unit = [string]$product.saleUnit.symbol
                quantity = 1
                unitPrice = [decimal]$quote.unitPrice
                requiresApproval = [bool]$quote.requiresApproval
            }
        })
    } | ConvertTo-Json -Depth 8 -Compress

    $sale = Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/checkout' -Method Post -Headers $authHeaders -ContentType 'application/json' -Body $checkoutBody -TimeoutSec 3
    if ([int]$sale.status -ne 0 -or [decimal]$sale.receipt.total -ne 25) { throw 'Authenticated checkout failed.' }
    $replay = Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/checkout' -Method Post -Headers $authHeaders -ContentType 'application/json' -Body $checkoutBody -TimeoutSec 3
    if ([int]$replay.status -ne 1 -or [guid]$replay.receipt.saleId -ne $saleId) { throw 'Checkout replay was not idempotent.' }

    $recovered = Invoke-RestMethod "http://127.0.0.1:5187/api/v1/receipts/$saleId" -Headers $authHeaders -TimeoutSec 3
    if ([guid]$recovered.saleId -ne $saleId -or [decimal]$recovered.total -ne 25) {
        throw 'Receipt reconciliation did not return the exact persisted sale.'
    }
    $notFound = Invoke-WebRequest "http://127.0.0.1:5187/api/v1/receipts/$([guid]::NewGuid())" -Headers $authHeaders -SkipHttpErrorCheck -TimeoutSec 3
    if ($notFound.StatusCode -ne 404) { throw 'Unknown receipt ID did not return 404.' }

    $receipts = @(Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/receipts/pending' -Headers $authHeaders -TimeoutSec 3)
    if ($receipts.Count -ne 1 -or [decimal]$receipts[0].total -ne 25) { throw 'Receipt query did not preserve exactly one sale.' }
    $current = Invoke-RestMethod 'http://127.0.0.1:5187/api/v1/shifts/current' -Headers $authHeaders -TimeoutSec 3
    if ([decimal]$current.value.expected -ne 125) { throw 'Remote shift cash total did not include the sale exactly once.' }

    $logout = Invoke-WebRequest 'http://127.0.0.1:5187/api/v1/session/logout' -Method Post -Headers $authHeaders -SkipHttpErrorCheck -TimeoutSec 3
    if ($logout.StatusCode -ne 204) { throw "Logout failed with $($logout.StatusCode)." }
    $afterLogout = Invoke-WebRequest "http://127.0.0.1:5187/api/v1/catalog/search?q=$($seed.sku)" -Headers $authHeaders -SkipHttpErrorCheck -TimeoutSec 3
    if ($afterLogout.StatusCode -ne 401) { throw 'Revoked user session remained authorized.' }

    Write-Host 'Branch service end-to-end pairing, login, catalog, pricing, shift, idempotent checkout, receipt and logout verified.'
} finally {
    if ($process -and !$process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    $env:RETAILOS_DATA_ROOT = $oldRoot
    $env:RETAILOS_BRANCH_BIND = $oldBind
    $env:RETAILOS_BRANCH_ALLOW_LAN = $oldLan
    Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
}
