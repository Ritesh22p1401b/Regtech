<#
.SYNOPSIS
  Applies pending EF6 migrations (Regtech.Infrastructure) to the database named by the
  'ReguAudit' connection string in connectionStrings.config.

.DESCRIPTION
  Only moves the schema forward; it never drops or recreates the database. Use -Script to
  print the SQL for review instead of executing it. Build the solution first.

.EXAMPLE
  .\tools\Update-Database.ps1            # apply pending migrations
  .\tools\Update-Database.ps1 -Script    # print the SQL only
#>
param(
    [switch]$Script,
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$assembly = Join-Path $root "src\Regtech.Infrastructure\bin\$Configuration\net472\Regtech.Infrastructure.dll"
$config = Join-Path $root 'Web.config'
$ef6 = Join-Path $env:USERPROFILE '.nuget\packages\entityframework\6.5.2\tools\net45\any\ef6.exe'

foreach ($path in @($assembly, $config, $ef6, (Join-Path $root 'connectionStrings.config'))) {
    if (-not (Test-Path $path)) { throw "Required file not found: $path (build the solution and create connectionStrings.config first)" }
}

$arguments = @(
    'database', 'update',
    '--assembly', $assembly,
    '--migrations-config', 'Regtech.Infrastructure.Persistence.Migrations.Configuration',
    '--config', $config,
    '--verbose'
)
if ($Script) { $arguments += '--script' }

& $ef6 @arguments
if ($LASTEXITCODE -ne 0) { throw "ef6.exe exited with code $LASTEXITCODE" }
