function Get-ComponentCoverage {
    param(
        [Parameter(Mandatory)][string[]]$Reports,
        [Parameter(Mandatory)][string]$Name
    )
    $seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $hit = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($path in $Reports) {
        [xml]$xml = Get-Content -Raw -LiteralPath $path
        foreach ($package in @($xml.coverage.packages.package | Where-Object name -eq $Name)) {
            foreach ($class in @($package.classes.class)) {
                foreach ($line in @($class.lines.line)) {
                    if ($null -eq $line) { continue }
                    if ([string]::IsNullOrWhiteSpace($class.filename) -or [int]$line.number -le 0 -or [int]$line.hits -lt 0) {
                        throw "Invalid coverage line for $Name in $path"
                    }
                    $key = $class.filename.Replace('\','/') + ':' + $line.number
                    [void]$seen.Add($key)
                    if ([int]$line.hits -gt 0) { [void]$hit.Add($key) }
                }
            }
        }
    }
    if ($seen.Count -eq 0) { throw "No measurable lines for $Name" }
    [pscustomobject]@{ Covered = $hit.Count; Total = $seen.Count; Rate = 100.0 * $hit.Count / $seen.Count }
}
