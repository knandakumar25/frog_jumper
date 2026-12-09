<#
.SYNOPSIS
    Restore a dump made by backup.ps1 into the local PostgreSQL database.
.DESCRIPTION
    Replaces the contents of the target database, so existing rows are lost.
    It refuses to run unless -File names an existing dump and -ConfirmOverwrite
    equals the target database name, which forces the caller to name what will
    be replaced. The restore is one transaction, so a failure leaves the target
    unchanged. Stop the game before restoring. Connection settings come from the
    standard PG* environment variables (PGHOST, PGPORT, PGUSER, PGPASSWORD,
    PGDATABASE); requires pg_restore on PATH.
.PARAMETER File
    Path to a .dump file.
.PARAMETER ConfirmOverwrite
    Must exactly match the target database name.
.PARAMETER TargetDatabase
    Database to restore into. Defaults to PGDATABASE, then accounts_db. It must
    already exist; passing a scratch database allows a safe trial restore.
#>
param(
    [Parameter(Mandatory)][string]$File,
    [Parameter(Mandatory)][string]$ConfirmOverwrite,
    [string]$TargetDatabase = ''
)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..\..')
if (-not (Get-Command pg_restore -ErrorAction SilentlyContinue)) { throw 'pg_restore was not found on PATH. Install PostgreSQL client tools.' }
if (-not (Test-Path -PathType Leaf $File)) { throw "Dump not found: $File" }
if (-not $TargetDatabase) { $TargetDatabase = if ($env:PGDATABASE) { $env:PGDATABASE } else { 'accounts_db' } }
if ($ConfirmOverwrite -cne $TargetDatabase) { throw "Refusing to restore: -ConfirmOverwrite must be '$TargetDatabase'." }
$dbHost = if ($env:PGHOST) { $env:PGHOST } else { 'localhost' }
$dbPort = if ($env:PGPORT) { $env:PGPORT } else { '5432' }
$dbUser = if ($env:PGUSER) { $env:PGUSER } else { 'postgres' }
pg_restore -h $dbHost -p $dbPort -U $dbUser -d $TargetDatabase --clean --if-exists --no-owner --exit-on-error --single-transaction $File
if ($LASTEXITCODE -ne 0) { throw 'pg_restore failed; the transaction was rolled back and the target is unchanged.' }
Write-Output "Restored $File into $TargetDatabase."
