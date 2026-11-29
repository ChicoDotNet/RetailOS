$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'coverage.ps1')
$temp = Join-Path ([IO.Path]::GetTempPath()) ("RetailOS-coverage-" + [Guid]::NewGuid())
New-Item -Path $temp -ItemType Directory | Out-Null
try {
    $one = Join-Path $temp 'one.xml'
    $two = Join-Path $temp 'two.xml'
    '<coverage><packages><package name="Domain"><classes><class filename="Rule.cs"><lines><line number="1" hits="1"/><line number="2" hits="0"/></lines></class></classes></package></packages></coverage>' | Set-Content $one
    '<coverage><packages><package name="Domain"><classes><class filename="Rule.cs"><lines><line number="1" hits="0"/><line number="2" hits="1"/><line number="3" hits="0"/></lines></class></classes></package><package name="Other"><classes><class filename="Rule.cs"><lines><line number="3" hits="1"/></lines></class></classes></package></packages></coverage>' | Set-Content $two
    $result = Get-ComponentCoverage -Reports @($one,$two) -Name Domain
    if ($result.Covered -ne 2 -or $result.Total -ne 3 -or [Math]::Abs($result.Rate - 66.6666667) -gt .001) { throw 'Coverage union or isolation regression.' }
    $reverse = Get-ComponentCoverage -Reports @($two,$one) -Name Domain
    if ($reverse.Covered -ne 2 -or $reverse.Total -ne 3) { throw 'Coverage union depends on report order.' }
    $missingFailed = $false
    try { Get-ComponentCoverage -Reports @($one,$two) -Name Missing | Out-Null } catch { $missingFailed = $true }
    if (!$missingFailed) { throw 'Missing coverage incorrectly passed.' }
    Write-Host 'Coverage union contract passed.'
} finally { Remove-Item $temp -Recurse -Force }
