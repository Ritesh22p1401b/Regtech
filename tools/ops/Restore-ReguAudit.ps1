<#
.SYNOPSIS
  Restores a ReguAudit backup made by Backup-ReguAudit.ps1 into a NEW database and new store folders, after checking the manifest.

.DESCRIPTION
  Phase 12 (decision H9). See docs/BACKUP_RESTORE_DR.md.

  Never overwrites: it refuses an existing database name and non-empty target folders. To replace production after a disaster,
  restore under a new name, verify it, then repoint connectionStrings.config and the store appSettings (or rename during a
  maintenance window) as the DR runbook describes.

  Steps: verify every file against manifest.json; RESTORE DATABASE ... WITH CHECKSUM, MOVE to the instance's default data and log
  folders under the new name; copy the stores; then run
      ReguAuditOps verify --server <server> --database <new> --evidence <target> --library <target>
  which checks the audit hash chain and re-hashes every evidence original against the restored database.

.EXAMPLE
  .\tools\ops\Restore-ReguAudit.ps1 -BackupFolder D:\Backups\ReguAudit\ReguAudit-20261203-101500 -Server . `
      -NewDatabase ReguAudit_Restored -EvidenceTarget D:\ReguAuditRestore\evidence -LibraryTarget D:\ReguAuditRestore\library
#>
param(
    [Parameter(Mandatory = $true)][string]$BackupFolder,
    [Parameter(Mandatory = $true)][string]$Server,
    [Parameter(Mandatory = $true)][string]$NewDatabase,
    [Parameter(Mandatory = $true)][string]$EvidenceTarget,
    [string]$LibraryTarget,
    # Folder the SQL Server service reads the .bak from (default: the instance's default backup folder).
    [string]$SqlBackupPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Sql([string]$sql, [int]$timeout = 3600) {
    $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $builder['Data Source'] = $Server
    $builder['Initial Catalog'] = 'master'
    $builder['Integrated Security'] = $true
    $builder['Application Name'] = 'ReguAudit restore'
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

function Assert-EmptyTarget([string]$path) {
    if ((Test-Path -LiteralPath $path) -and (Get-ChildItem -LiteralPath $path -Force | Select-Object -First 1)) {
        throw "Target folder is not empty: $path (restore never overwrites)."
    }
}

if ($NewDatabase -notmatch '^[A-Za-z0-9_]+$') { throw "Database name must contain only letters, digits and underscores." }
$manifestPath = Join-Path $BackupFolder 'manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw "manifest.json not found in $BackupFolder" }
$exists = (Invoke-Sql "SELECT COUNT(*) AS n FROM sys.databases WHERE name = N'$NewDatabase'").Rows[0].n
if ($exists -ne 0) { throw "Database $NewDatabase already exists. Restore never overwrites; choose a new name." }
Assert-EmptyTarget $EvidenceTarget
if ($LibraryTarget) { Assert-EmptyTarget $LibraryTarget }

# 1. Manifest check
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$bad = 0
foreach ($entry in $manifest.files) {
    $path = Join-Path $BackupFolder $entry.path
    if (-not (Test-Path -LiteralPath $path)) { Write-Warning "Missing from backup: $($entry.path)"; $bad++; continue }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $entry.sha256) { Write-Warning "Hash mismatch: $($entry.path)"; $bad++ }
}
if ($bad -gt 0) { throw "$bad file(s) in the backup do not match the manifest. Nothing was restored." }
Write-Host "Manifest: $(@($manifest.files).Count) files match."

# 2. Database
$bak = Join-Path $BackupFolder 'database.bak'
if (-not (Test-Path -LiteralPath $bak)) { throw "database.bak not found in the backup folder." }
if (-not $SqlBackupPath) {
    $SqlBackupPath = (Invoke-Sql "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(4000)) AS p").Rows[0].p
}
$staged = Join-Path $SqlBackupPath ("restore-" + $NewDatabase + ".bak")
Copy-Item -LiteralPath $bak -Destination $staged -Force
try {
    $paths = Invoke-Sql "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(4000)) AS d, CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(4000)) AS l"
    $dataDir = $paths.Rows[0].d; $logDir = $paths.Rows[0].l
    $escaped = $staged.Replace("'", "''")
    $files = Invoke-Sql "RESTORE FILELISTONLY FROM DISK = N'$escaped';"
    $moves = @()
    $i = 0
    foreach ($row in $files.Rows) {
        $i++
        $dir = if ($row.Type -eq 'L') { $logDir } else { $dataDir }
        $ext = if ($row.Type -eq 'L') { '.ldf' } else { '.mdf' }
        $suffix = if ($i -gt 1 -and $row.Type -ne 'L') { "_$i" } else { '' }
        $target = (Join-Path $dir ($NewDatabase + $suffix + $(if ($row.Type -eq 'L') { '_log' } else { '' }) + $ext)).Replace("'", "''")
        $moves += "MOVE N'$($row.LogicalName.Replace("'", "''"))' TO N'$target'"
    }
    Write-Host "Restoring database as $NewDatabase ..."
    Invoke-Sql "RESTORE DATABASE [$NewDatabase] FROM DISK = N'$escaped' WITH CHECKSUM, RECOVERY, $($moves -join ', ');" | Out-Null
}
finally {
    Remove-Item -LiteralPath $staged -Force -ErrorAction SilentlyContinue
}
Write-Host "Database restored and page checksums verified."

# 3. Stores
function Copy-Store([string]$source, [string]$target) {
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    if (-not (Test-Path -LiteralPath $source)) { Write-Warning "No store folder in the backup: $source"; return }
    & robocopy $source $target /E /COPY:DAT /DCOPY:DAT /R:1 /W:1 /NP /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed copying $source (exit code $LASTEXITCODE)" }
}
Copy-Store (Join-Path $BackupFolder 'evidence') $EvidenceTarget
if ($LibraryTarget) { Copy-Store (Join-Path $BackupFolder 'library') $LibraryTarget }

Write-Host "Restored. Now verify:"
$verify = '  ReguAuditOps verify --server ' + $Server + ' --database ' + $NewDatabase + ' --evidence "' + $EvidenceTarget + '"'
if ($LibraryTarget) { $verify += ' --library "' + $LibraryTarget + '"' }
Write-Host $verify
Write-Host "Before users return on a NEW server: re-enter AI credentials and reset MFA for every user (docs/BACKUP_RESTORE_DR.md)."
exit 0
