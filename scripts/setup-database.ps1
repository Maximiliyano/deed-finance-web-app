<#
.SYNOPSIS
Creates the Deed PostgreSQL role and database, enables citext and applies the EF migrations.

.DESCRIPTION
Idempotent: running it again changes nothing that already exists. With -ForTests only the role is
prepared (login, CREATEDB), because the integration tests drop, create and migrate their own database
(deed_integration_tests) on every run.

.EXAMPLE
./scripts/setup-database.ps1 -AdminPassword 'postgres-superuser-password'

.EXAMPLE
./scripts/setup-database.ps1 -Port 5432 -AdminPassword 'secret' -ForTests
#>
[CmdletBinding()]
param(
    [string]$DbHost = 'localhost',
    [int]$Port = 8003,
    [string]$Database = 'deed',
    [string]$User = 'deed',
    [string]$Password = 'deed',
    [string]$AdminUser = 'postgres',
    [string]$AdminPassword = '',
    [switch]$ForTests,
    [switch]$SkipMigrations
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Find-Psql {
    $command = Get-Command psql -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    $found = Get-ChildItem 'C:\Program Files\PostgreSQL\*\bin\psql.exe' -ErrorAction SilentlyContinue |
        Sort-Object { [int]($_.Directory.Parent.Name -replace '\D', '') } -Descending |
        Select-Object -First 1
    if ($found) { return $found.FullName }

    throw 'psql was not found. Install PostgreSQL (winget install PostgreSQL.PostgreSQL.17) or add its bin folder to PATH.'
}

function Invoke-Psql([string]$Db, [string]$Sql) {
    $output = & $script:psql -h $DbHost -p $Port -U $AdminUser -d $Db -v ON_ERROR_STOP=1 -tA -c $Sql
    if ($LASTEXITCODE -ne 0) { throw "psql failed for: $Sql" }
    return ($output -join "`n").Trim()
}

function Quote-Literal([string]$Value) { return "'" + $Value.Replace("'", "''") + "'" }
function Quote-Identifier([string]$Value) { return '"' + $Value.Replace('"', '""') + '"' }

$script:psql = Find-Psql
if ($AdminPassword) { $env:PGPASSWORD = $AdminPassword }

Write-Host "Using $script:psql on ${DbHost}:$Port as $AdminUser"

$roleExists = Invoke-Psql 'postgres' "SELECT 1 FROM pg_roles WHERE rolname = $(Quote-Literal $User)"
$createDb = if ($ForTests) { ' CREATEDB' } else { '' }

if ($roleExists -ne '1') {
    Invoke-Psql 'postgres' "CREATE ROLE $(Quote-Identifier $User) LOGIN$createDb PASSWORD $(Quote-Literal $Password)" | Out-Null
    Write-Host "Created role $User"
}
elseif ($ForTests) {
    Invoke-Psql 'postgres' "ALTER ROLE $(Quote-Identifier $User) CREATEDB" | Out-Null
    Write-Host "Role $User can create databases"
}
else {
    Write-Host "Role $User already exists"
}

$connection = "Host=$DbHost;Port=$Port;Database=$Database;Username=$User;Password=$Password"

if ($ForTests) {
    Write-Host 'Integration tests create their own database; nothing else to prepare.'
    Write-Host "Put this in tests/Deed.Tests.Integration/appsettings.Testing.json (DatabaseConnection):`n  $connection"
    return
}

$databaseExists = Invoke-Psql 'postgres' "SELECT 1 FROM pg_database WHERE datname = $(Quote-Literal $Database)"

if ($databaseExists -ne '1') {
    Invoke-Psql 'postgres' "CREATE DATABASE $(Quote-Identifier $Database) OWNER $(Quote-Identifier $User)" | Out-Null
    Write-Host "Created database $Database"
}
else {
    Write-Host "Database $Database already exists"
}

Invoke-Psql $Database 'CREATE EXTENSION IF NOT EXISTS citext' | Out-Null
Write-Host 'citext is enabled'

if (-not $SkipMigrations) {
    & dotnet ef --version *> $null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet-ef is missing. Install it with: dotnet tool install --global dotnet-ef' }

    $env:DEED_DESIGN_CONNECTION = $connection
    Push-Location $root
    try {
        & dotnet ef database update --project src/Deed/Deed.Infrastructure.Postgres --startup-project src/Deed/Deed.Infrastructure.Postgres
        if ($LASTEXITCODE -ne 0) { throw 'dotnet ef database update failed' }
    }
    finally {
        Pop-Location
        Remove-Item Env:DEED_DESIGN_CONNECTION -ErrorAction SilentlyContinue
    }
    Write-Host 'Migrations applied'
}

Write-Host "Connection string:`n  $connection"
