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
    . (Join-Path $PSScriptRoot 'coverage.ps1')
    & (Join-Path $PSScriptRoot 'test-coverage.ps1')
    Invoke-DotNet --version
    Invoke-DotNet run --project tools/RetailOS.Tools.XmlDocs -c Release -- $root
    Invoke-DotNet restore RetailOS.slnx
    Invoke-DotNet build RetailOS.slnx --configuration Release --no-restore
    $testProjects = @(Get-ChildItem (Join-Path $root 'tests') -Recurse -Filter '*.csproj' -File | Sort-Object FullName)
    if ($testProjects.Count -eq 0) { throw 'No test projects found.' }
    foreach ($project in $testProjects) {
        $projectResults = Join-Path $results $project.BaseName
        Invoke-DotNet test $project.FullName --configuration Release --no-build --no-restore --logger 'trx' --collect 'XPlat Code Coverage' --results-directory $projectResults
    }
    $reports = @(Get-ChildItem $results -Recurse -Filter coverage.cobertura.xml)
    if ($reports.Count -eq 0) { throw 'Missing coverage evidence.' }
    $expected = @('RetailOS.Domain', 'RetailOS.Application', 'RetailOS.Persistence.Local')
    foreach ($name in $expected) {
        $measurement = Get-ComponentCoverage -Reports $reports.FullName -Name $name
        Write-Host ("{0}: {1:N2}% ({2}/{3}); ideal >72.8%" -f $name,$measurement.Rate,$measurement.Covered,$measurement.Total)
        if ($measurement.Rate -lt 44) { throw "Coverage below 44%: $name" }
    }
} finally { Pop-Location }
