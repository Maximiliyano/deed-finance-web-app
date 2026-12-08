<#
.SYNOPSIS
Copies every row from the SQL Server database to PostgreSQL with tools/Deed.DataMigrator.

.EXAMPLE
./scripts/migrate-mssql-to-postgres.ps1 `
    -Source "Server=localhost,8002; Database=DeedDB; User Id=sa; Password=Passw0rd.; TrustServerCertificate=True" `
    -Target "Host=localhost; Port=8003; Database=DeedDB; Username=postgres; Password=Passw0rd."
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Source,

    [Parameter(Mandatory)]
    [string] $Target,

    [switch] $TruncateTarget,

    [switch] $SkipMigrate,

    [switch] $Force,

    [int] $BatchSize = 1000
)

$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot '..\tools\Deed.DataMigrator\Deed.DataMigrator.csproj'

Write-Host 'Building the data migrator...'
dotnet build $project -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'The data migrator did not build.' }

$env:DEED_SOURCE_CONNECTION = $Source
$env:DEED_TARGET_CONNECTION = $Target

try {
    Write-Host ''
    Write-Host '=== Dry run ==='
    dotnet run --project $project -c Release --no-build -- --dry-run
    if ($LASTEXITCODE -ne 0) { throw "The dry run failed with exit code $LASTEXITCODE." }

    if (-not $Force) {
        $answer = Read-Host 'Copy the data now? Stop the API first so nothing changes in the source (y/N)'
        if ($answer -notmatch '^(y|yes)$') {
            Write-Host 'Cancelled.'
            exit 130
        }
    }

    $arguments = @('--batch-size', $BatchSize)
    if ($TruncateTarget) { $arguments += '--truncate-target' }
    if ($SkipMigrate) { $arguments += '--skip-migrate' }

    Write-Host ''
    Write-Host '=== Copy ==='
    dotnet run --project $project -c Release --no-build -- @arguments
    $exitCode = $LASTEXITCODE

    switch ($exitCode) {
        0 { Write-Host 'Done. Every table, id and total matches.' -ForegroundColor Green }
        1 { Write-Host 'The copy finished but the verification found differences (see MISMATCH rows).' -ForegroundColor Red }
        2 { Write-Host 'The target already has data. Re-run with -TruncateTarget to replace it.' -ForegroundColor Yellow }
        3 { Write-Host 'The data migrator stopped with an error (see the message above).' -ForegroundColor Red }
        64 { Write-Host 'The data migrator did not accept its arguments (see the usage above).' -ForegroundColor Red }
        130 { Write-Host 'The copy was cancelled; the target may hold partial data, re-run with -TruncateTarget.' -ForegroundColor Yellow }
        default { Write-Host "The data migrator failed with exit code $exitCode." -ForegroundColor Red }
    }

    exit $exitCode
}
finally {
    Remove-Item Env:\DEED_SOURCE_CONNECTION -ErrorAction SilentlyContinue
    Remove-Item Env:\DEED_TARGET_CONNECTION -ErrorAction SilentlyContinue
}
