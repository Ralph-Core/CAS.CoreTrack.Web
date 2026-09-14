<#
.SYNOPSIS
    Creates the client/tenant application database and applies every db/seed/ script.

.DESCRIPTION
    Two halves, in order:

      1. db/000_create_database.sql against `master`, creating the database.
      2. every db/seed/*.sql against the new database, in filename order.

    Both halves are idempotent, so re-running against an already-provisioned database
    is a no-op. That makes this safe to use to apply newly added seed scripts to an
    existing database, not just to stand up a fresh one.

    Seed scripts are discovered by globbing db/seed/*.sql and sorting by name -- the
    numeric prefix IS the dependency order (002 reads tables 001 creates). A new
    script is picked up automatically; nothing here needs editing when one is added.

    This creates the CLIENT/TENANT database only. The super-application database that
    holds `database_connections` is out of scope -- see README.md.

.PARAMETER Server
    SQL Server instance, e.g. localhost, .\SQLEXPRESS, tcp:host,1433.

.PARAMETER Database
    Name of the database to create. Must match what the `System_Template` connection
    name resolves to, or the app will not find these tables.

.PARAMETER SeedOnly
    Skip database creation and apply seed scripts only, for a database that exists.

.EXAMPLE
    .\db\bootstrap.ps1 -Server localhost -Database System_Template_Dev

.EXAMPLE
    .\db\bootstrap.ps1 -Server localhost -Database System_Template_Dev -SeedOnly
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Server,
    [Parameter(Mandatory)][string] $Database,
    [switch] $SeedOnly
)

$ErrorActionPreference = 'Stop'
$dbDir = $PSScriptRoot

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw "sqlcmd not found on PATH. Install the SQL Server command-line tools (part of SQL Server, or 'winget install Microsoft.SQLServer.2022.CmdLineUtils')."
}

# -b makes sqlcmd exit non-zero on a SQL error; without it a failed script still
# reports success and the next one runs against a half-built database.
# -I turns QUOTED_IDENTIFIER ON -- sqlcmd defaults it OFF, and 002 creates a FILTERED
# index, which SQL Server refuses to create unless it is ON.
function Invoke-SqlFile {
    param(
        [Parameter(Mandatory)][string] $Path,
        [Parameter(Mandatory)][string] $TargetDb,
        [string[]] $SqlcmdVars = @()
    )

    $sqlcmdArgs = @('-S', $Server, '-d', $TargetDb, '-b', '-I', '-i', $Path) + $SqlcmdVars
    & sqlcmd @sqlcmdArgs
    if ($LASTEXITCODE -ne 0) {
        throw "sqlcmd failed on $(Split-Path $Path -Leaf) (exit $LASTEXITCODE). Nothing further was applied."
    }
}

if (-not $SeedOnly) {
    $createScript = Join-Path $dbDir '000_create_database.sql'
    if (-not (Test-Path $createScript)) { throw "Missing $createScript" }

    Write-Host "==> Creating database [$Database] on [$Server]" -ForegroundColor Cyan
    # Connects to master: the target database does not exist yet.
    Invoke-SqlFile -Path $createScript -TargetDb 'master' -SqlcmdVars @('-v', "DbName=$Database")
}

$seeds = Get-ChildItem -Path (Join-Path $dbDir 'seed') -Filter '*.sql' | Sort-Object Name
if (-not $seeds) { throw "No seed scripts found in $(Join-Path $dbDir 'seed')" }

Write-Host "==> Applying $($seeds.Count) seed script(s) to [$Database]" -ForegroundColor Cyan
foreach ($seed in $seeds) {
    Write-Host "    - $($seed.Name)"
    Invoke-SqlFile -Path $seed.FullName -TargetDb $Database
}

Write-Host ""
Write-Host "Done. [$Database] is provisioned." -ForegroundColor Green
Write-Host "Note: 001_template_tables.sql leaves the user->Administrator grant commented out;" -ForegroundColor Yellow
Write-Host "      edit and run that INSERT yourself, or no one can reach the system." -ForegroundColor Yellow
