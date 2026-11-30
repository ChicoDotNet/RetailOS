param([switch]$NoLaunch, [switch]$SelfContainedTools, [ValidateRange(5,120)][int]$StartupTimeoutSeconds = 25)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $out = Join-Path $root 'artifacts/hybrid'
    $shell = Join-Path $out 'shell'
    $tools = Join-Path $shell 'tools'
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    & dotnet publish src/RetailOS.Desktop.WinUI -c Release -r win-x64 --self-contained true -o $shell
    if ($LASTEXITCODE -ne 0) { throw 'WinUI publish failed.' }
    $toolsSelfContained = if ($SelfContainedTools) { 'true' } else { 'false' }
    & dotnet publish src/RetailOS.Desktop.WinForms -c Release -r win-x64 --self-contained $toolsSelfContained -o $tools
    if ($LASTEXITCODE -ne 0) { throw 'WinForms publish failed.' }
    foreach ($relative in @('RetailOS.Desktop.WinUI.exe', 'tokens.json', 'tools/RetailOS.Desktop.WinForms.exe', 'tools/design/tokens.json', 'tools/design/preview/index.html', 'tools/design/preview/preview.js', 'tools/design/preview/preview.css')) {
        if (!(Test-Path (Join-Path $shell $relative) -PathType Leaf)) { throw "Missing hybrid asset: $relative" }
    }
    $pri = @('resources.pri', 'RetailOS.Desktop.WinUI.pri') | Where-Object {
        $file = Get-Item (Join-Path $shell $_) -ErrorAction SilentlyContinue
        $null -ne $file -and !$file.PSIsContainer -and $file.Length -gt 0
    }
    if (!$pri) { throw 'Missing WinUI application PRI (resources.pri or RetailOS.Desktop.WinUI.pri).' }
    Write-Host ("WinUI application PRI: " + ($pri -join ', '))
    if (!$NoLaunch) {
        $exe = Join-Path $shell 'RetailOS.Desktop.WinUI.exe'
        $process = Start-Process -FilePath $exe -WorkingDirectory $shell -PassThru
        $deadline = (Get-Date).AddSeconds($StartupTimeoutSeconds)
        do {
            Start-Sleep -Milliseconds 250
            $process.Refresh()
            if ($process.HasExited) {
                throw ("WinUI exited before showing a window: exit {0}, code 0x{0:X8}. Check %LOCALAPPDATA%\RetailOS\Logs\winui-startup.log and Windows Application events." -f $process.ExitCode)
            }
            if ($process.MainWindowHandle -ne [IntPtr]::Zero) {
                Write-Host ("WinUI window detected (PID {0})." -f $process.Id)
                break
            }
        } while ((Get-Date) -lt $deadline)
        if ($process.MainWindowHandle -eq [IntPtr]::Zero) {
            throw "WinUI process $($process.Id) has no main window after $StartupTimeoutSeconds seconds. Process retained for diagnosis."
        }
    }
} finally { Pop-Location }
