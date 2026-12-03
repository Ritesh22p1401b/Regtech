<#
.SYNOPSIS
  Backs up ReguAudit: the database (full, CHECKSUM, verified), the evidence store and the library store, with a SHA-256 manifest.

.DESCRIPTION
  Phase 12 (decision H9). See docs/BACKUP_RESTORE_DR.md.

  Order matters: the database is backed up first, then the stores. Evidence originals and library sources are never changed or
  deleted once recorded, so every file the database backup refers to is already in the store when it is copied. Files added
  during the copy are harmless extras (reported as unrecorded by ReguAuditOps verify after a restore).

  The secret store is NOT copied: its DPAPI files decrypt only for the same account on the same machine. After a restore onto
  another server, re-enter the AI provider credentials and reset users' MFA (docs/BACKUP_RESTORE_DR.md).

  The backup is COPY_ONLY by default, so it does not disturb the DBA's own full/differential/log chain. Use -NotCopyOnly when this
  script IS the backup regime.

  Windows authentication only. The account running it needs BACKUP DATABASE permission (db_backupoperator) and read access to the
  stores; the SQL Server service account needs write access to -SqlBackupPath.

.EXAMPLE
  .\tools\ops\Backup-ReguAudit.ps1 -Server . -Database ReguAudit -Destination D:\Backups\ReguAudit `
      -EvidenceStore D:\ReguAuditData\evidence -LibraryStore D:\ReguAuditData\library -SitePath C:\inetpub\ReguAudit
#>
param(
    [Parameter(Mandatory = $true)][string]$Server,
    [Parameter(Mandatory = $true)][string]$Database,
    [Parameter(Mandatory = $true)][string]$Destination,
    [Parameter(Mandatory = $true)][string]$EvidenceStore,
    [string]$LibraryStore,
    # The web site folder: the destination must not be inside it.
    [string]$SitePath,
    # Folder the SQL Server service writes the .bak to (default: the instance's default backup folder). Must be reachable from here.
    [string]$SqlBackupPath,
    [switch]$NotCopyOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-FullPath([string]$path) { [System.IO.Path]::GetFullPath([Environment]::ExpandEnvironmentVariables($path)).TrimEnd('\') + '\' }

function Test-Inside([string]$child, [string]$parent) {
    (Get-FullPath $child).StartsWith((Get-FullPath $parent), [System.StringComparison]::OrdinalIgnoreCase)
}

function Invoke-Sql([string]$sql, [int]$timeout = 3600) {
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = $Server
    $builder['Initial Catalog'] = 'master'
    $builder['Integrated Security'] = $true
    $builder['Application Name'] = 'ReguAudit backup'
    $connection = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
    $connection.Open()
    try {
        $command = $connection.CreateCommand()
        $command.CommandText = $sql
        $command.CommandTimeout = $timeout
        $table = New-Object System.Data.DataTable
        $table.Load($command.ExecuteReader())
        return , $table
    }
    finally { $connection.Dispose() }
}

function Copy-Store([string]$source, [string]$target) {
    if (-not (Test-Path -LiteralPath $source)) { throw "Store folder not found: $source" }
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    # /E all subfolders, /COPY:DAT data+attributes+timestamps (no ACLs: the target's ACL applies), retry once.
    & robocopy $source $target /E /COPY:DAT /DCOPY:DAT /R:1 /W:1 /NP /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed copying $source (exit code $LASTEXITCODE)" }
}

if ($Database -notmatch '^[A-Za-z0-9_]+$') { throw "Database name must contain only letters, digits and underscores." }
if ($SitePath -and (Test-Inside $Destination $SitePath)) { throw "The backup destination must not be inside the web site folder." }
foreach ($store in @($EvidenceStore, $LibraryStore) | Where-Object { $_ }) {
    if (Test-Inside $Destination $store) { throw "The backup destination must not be inside a store it backs up: $store" }
}

$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd-HHmmss')
$folder = Join-Path (Get-FullPath $Destination) "$Database-$stamp"
New-Item -ItemType Directory -Path $folder | Out-Null
Write-Host "Backup folder: $folder"

# 1. Database
if (-not $SqlBackupPath) {
    $SqlBackupPath = (Invoke-Sql "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(4000)) AS p").Rows[0].p
}
$bakName = "$Database-$stamp.bak"
$bakPath = Join-Path $SqlBackupPath $bakName
$edition = [int](Invoke-Sql "SELECT CAST(SERVERPROPERTY('EngineEdition') AS int) AS e").Rows[0].e
$with = @('CHECKSUM', 'INIT', "NAME = N'ReguAudit $stamp'")
if (-not $NotCopyOnly) { $with += 'COPY_ONLY' }
if ($edition -ne 4) { $with += 'COMPRESSION' }   # 4 = Express, which cannot compress
$escaped = $bakPath.Replace("'", "''")
Write-Host "Backing up database $Database ..."
Invoke-Sql "BACKUP DATABASE [$Database] TO DISK = N'$escaped' WITH $($with -join ', ');" | Out-Null
Invoke-Sql "RESTORE VERIFYONLY FROM DISK = N'$escaped' WITH CHECKSUM;" | Out-Null
Write-Host "Database backup verified (RESTORE VERIFYONLY WITH CHECKSUM)."
$reachable = $false
try { $reachable = Test-Path -LiteralPath $bakPath -ErrorAction Stop } catch { $reachable = $false }
if ($reachable) {
    Copy-Item -LiteralPath $bakPath -Destination (Join-Path $folder 'database.bak')
}
else {
    Write-Warning "The .bak is not reachable from this machine ($bakPath). It stays on the SQL Server; copy it to the backup folder."
}

# 2. Stores (after the database; see the description)
Write-Host "Copying evidence store ..."
Copy-Store $EvidenceStore (Join-Path $folder 'evidence')
if ($LibraryStore) {
    Write-Host "Copying library store ..."
    Copy-Store $LibraryStore (Join-Path $folder 'library')
}

# 3. Manifest: SHA-256 of every file in the backup folder
$entries = Get-ChildItem -LiteralPath $folder -Recurse -File | Sort-Object FullName | ForEach-Object {
    [pscustomobject]@{
        path   = $_.FullName.Substring($folder.Length + 1)
        bytes  = $_.Length
        sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
}
$manifest = [pscustomobject]@{
    database     = $Database
    createdUtc   = (Get-Date).ToUniversalTime().ToString('o')
    copyOnly     = (-not $NotCopyOnly)
    databaseFile = $(if (Test-Path (Join-Path $folder 'database.bak')) { 'database.bak' } else { $bakPath })
    secretStore  = 'not included (DPAPI; re-enter credentials after restore elsewhere)'
    files        = @($entries)
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $folder 'manifest.json') -Encoding UTF8
Write-Host ("Manifest: {0} files, {1:N0} bytes." -f @($entries).Count, (@($entries) | Measure-Object -Property bytes -Sum).Sum)
Write-Host "Done: $folder"
exit 0
