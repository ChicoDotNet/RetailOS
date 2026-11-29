$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    function Invoke-DotNet {
        & dotnet @args
        if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $args ($LASTEXITCODE)" }
    }
    $results = Join-Path $root 'artifacts/test-results'
    if (Test-Path $results) { Remove-Item $results -Recurse -Force }
    Invoke-DotNet --version
    Invoke-DotNet restore RetailOS.slnx
    Invoke-DotNet build RetailOS.slnx --configuration Release --no-restore
    Invoke-DotNet test RetailOS.slnx --configuration Release --no-build --logger 'trx' --collect 'XPlat Code Coverage' --results-directory $results
    $reports = @(Get-ChildItem $results -Recurse -Filter coverage.cobertura.xml)
    if ($reports.Count -eq 0) { throw 'Missing coverage evidence.' }
    $expected = @('RetailOS.Domain', 'RetailOS.Persistence.Local')
    foreach ($name in $expected) {
        $covered = 0; $total = 0
        foreach ($report in $reports) {
            [xml]$xml = Get-Content $report.FullName
            foreach ($package in @($xml.coverage.packages.package | Where-Object name -eq $name)) {
                foreach ($class in @($package.classes.class)) {
                    foreach ($line in @($class.lines.line)) {
                        if ($null -eq $line) { continue }
                        $total++
                        if ([int]$line.hits -gt 0) { $covered++ }
                    }
                }
            }
        }
        if ($total -eq 0) { throw "No measurable lines for $name" }
        $rate = 100.0 * $covered / $total
        Write-Host ("{0}: {1:N2}% ({2}/{3}); ideal >72.8%" -f $name,$rate,$covered,$total)
        if ($rate -lt 44) { throw "Coverage below 44%: $name" }
    }
} finally { Pop-Location }
