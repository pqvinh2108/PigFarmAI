[CmdletBinding()]
param(
    [string]$Server = '.\SQLEXPRESS',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,127}$')]
    [string]$Database = 'PigFarmAI',
    [switch]$IfExists
)

$ErrorActionPreference = 'Stop'
$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder['Data Source'] = $Server
$builder['Initial Catalog'] = 'master'
$builder['Integrated Security'] = $true
$builder['Encrypt'] = $true
$builder['TrustServerCertificate'] = $true
$builder['Connect Timeout'] = 10
$connection = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
try {
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = 'SELECT DB_ID(@database)'
    [void]$command.Parameters.Add('@database', [System.Data.SqlDbType]::NVarChar, 128)
    $command.Parameters['@database'].Value = $Database
    $databaseId = $command.ExecuteScalar()
    if ($databaseId -is [System.DBNull] -or $null -eq $databaseId) {
        if ($IfExists) { Write-Host 'Database does not exist yet; no backup needed.'; return }
        throw "Database $Database does not exist on $Server."
    }
    $command.Parameters.Clear()
    $command.CommandText = "SELECT CONVERT(nvarchar(4000), SERVERPROPERTY('InstanceDefaultBackupPath'))"
    $backupRoot = [string]$command.ExecuteScalar()
    if ([string]::IsNullOrWhiteSpace($backupRoot)) { throw 'SQL Server did not report its default backup directory.' }
    $backupPath = Join-Path $backupRoot ($Database + '_before_upgrade_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '_' + [Guid]::NewGuid().ToString('N') + '.bak')
    # Database identifier is restricted by ValidatePattern; the path is parameterized.
    $command.CommandText = "BACKUP DATABASE [$Database] TO DISK = @path WITH COPY_ONLY, CHECKSUM"
    [void]$command.Parameters.Add('@path', [System.Data.SqlDbType]::NVarChar, 4000)
    $command.Parameters['@path'].Value = $backupPath
    $command.CommandTimeout = 300
    [void]$command.ExecuteNonQuery()
    $command.CommandText = 'RESTORE VERIFYONLY FROM DISK = @path WITH CHECKSUM'
    [void]$command.ExecuteNonQuery()
    Write-Host 'Backup created and verified. File is on the SQL Server machine:'
    Write-Output $backupPath
} finally {
    $connection.Dispose()
}
