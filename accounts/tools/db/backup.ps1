<#
.SYNOPSIS
    Save a compressed copy of the local Axiom Force PostgreSQL database.
.DESCRIPTION
    Runs the native pg_dump (custom format) against the database named by the
    standard PG* environment variables (PGHOST, PGPORT, PGUSER, PGPASSWORD,
    PGDATABASE) and writes the dump to the git-ignored backups/ folder.
    Defaults: localhost, 5432, user postgres, database accounts_db.
    Manual only: nothing schedules this script. Requires pg_dump on PATH.
.PARAMETER OutputDirectory
    Destination folder, relative to the accounts folder. Defaults to backups.
.OUTPUTS
    Prints the path of the finished dump.
#>
param([string]$OutputDirectory = 'backups')
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..\..')
if (-not (Get-Command pg_dump -ErrorAction SilentlyContinue)) { throw 'pg_dump was not found on PATH. Install PostgreSQL client tools.' }
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
$name = "axiom-force-$(Get-Date -Format 'yyyyMMdd-HHmmss').dump"
$path = Join-Path $OutputDirectory $name
$dbHost = if ($env:PGHOST) { $env:PGHOST } else { 'localhost' }
$dbPort = if ($env:PGPORT) { $env:PGPORT } else { '5432' }
$dbUser = if ($env:PGUSER) { $env:PGUSER } else { 'postgres' }
$dbName = if ($env:PGDATABASE) { $env:PGDATABASE } else { 'accounts_db' }
# -f writes the file directly, which avoids PowerShell altering binary output in a pipeline.
pg_dump -h $dbHost -p $dbPort -U $dbUser -d $dbName -Fc -f $path
if ($LASTEXITCODE -ne 0) { throw 'pg_dump failed; no backup was written.' }
Write-Output $path
