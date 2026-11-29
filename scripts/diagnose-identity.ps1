# Read-only diagnostics. No passwords, hashes, tokens, names, or identifiers are printed.
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:LOCALAPPDATA 'RetailOS'
$db = Join-Path $root 'Data\identity.db'
$log = Join-Path $root 'Logs\winui-startup.log'
Write-Host 'RetailOS identity diagnostics (read-only)'
foreach ($file in @($db, "$db-wal", "$db-shm")) {
    if (Test-Path -LiteralPath $file -PathType Leaf) {
        $item = Get-Item -LiteralPath $file
        Write-Host ("{0}: {1} bytes; modified {2:o}" -f $item.Name, $item.Length, $item.LastWriteTime)
    } else { Write-Host ("{0}: not found" -f (Split-Path -Leaf $file)) }
}
if ((Test-Path -LiteralPath $db -PathType Leaf) -and (Get-Command python -ErrorAction SilentlyContinue)) {
    @'
import sqlite3, sys
from pathlib import Path
try:
    with sqlite3.connect(Path(sys.argv[1]).resolve().as_uri() + "?mode=ro", uri=True) as db:
        db.execute("PRAGMA query_only=ON")
        print("Schema version:", db.execute("PRAGMA user_version").fetchone()[0])
        for table in ("Installation", "LocalUsers", "IdentityAudit"):
            print(table + " rows:", db.execute("SELECT COUNT(*) FROM " + table).fetchone()[0])
        print("Enabled owners:", db.execute("SELECT COUNT(*) FROM LocalUsers WHERE Role=1 AND Enabled=1").fetchone()[0])
        print("Recent audit event types (no user IDs):")
        for row in db.execute("SELECT Event FROM IdentityAudit ORDER BY Sequence DESC LIMIT 10"):
            if row[0] in ("provision", "login", "login-rejected", "login-locked", "user-created", "user-disabled"):
                print(" ", row[0])
except (sqlite3.Error, OSError) as exc:
    print("Database inspection failed:", type(exc).__name__, getattr(exc, "sqlite_errorname", ""))
    sys.exit(1)
'@ | & python - $db
    if ($LASTEXITCODE -ne 0) { Write-Warning 'Read-only inspection could not confirm database state.' }
} elseif (Test-Path -LiteralPath $db) { Write-Warning 'Python unavailable; only file metadata inspected.' }
if (Test-Path -LiteralPath $log -PathType Leaf) {
    Write-Host 'Recent identity diagnostic events:'
    Get-Content -LiteralPath $log -Tail 300 | Where-Object { $_ -match '\] Identity (initialization|provision|login|initialize|refresh|logout|create-user|disable-user) (started|returned|failed|validation rejected|outcome:|LocalApplicationData/)' } | Select-Object -Last 25
}
