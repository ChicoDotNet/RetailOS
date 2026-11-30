param(
    [Parameter(Mandatory)] [string] $Destination,
    [switch] $Verify
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../src/RetailOS.Tools.Backup/RetailOS.Tools.Backup.csproj'
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if ($Verify) {
    dotnet run --project $project -c Release -- verify $target
} else {
    if (Get-Process -Name 'RetailOS.Desktop.WinUI','RetailOS.Desktop.WinForms' -ErrorAction SilentlyContinue) {
        throw 'Cierra ambas aplicaciones RetailOS antes de respaldar.'
    }
    $data = Join-Path $env:LOCALAPPDATA 'RetailOS/Data'
    Write-Host 'Respaldo offline: no inicies RetailOS mientras se ejecuta. El destino debe estar protegido y no existir.'
    dotnet run --project $project -c Release -- create-offline $data $target
}
if ($LASTEXITCODE -ne 0) { throw "No se pudo confirmar el respaldo o su verificación (código $LASTEXITCODE)." }
