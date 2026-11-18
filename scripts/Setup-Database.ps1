[CmdletBinding()]
param(
    [string]$Server = '.\SQLEXPRESS',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,127}$')]
    [string]$Database = 'PigFarmAI',
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Cần cài .NET 10 SDK rồi mở lại Terminal. Xem docs/SQL_SERVER.md.'
}
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src/PigFarmAI.Web'
$outputDirectory = Join-Path $repoRoot 'artifacts/sql'
$connectionBuilder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$connectionBuilder['Data Source'] = $Server
$connectionBuilder['Initial Catalog'] = $Database
$connectionBuilder['Integrated Security'] = $true
$connectionBuilder['Encrypt'] = $true
# Chỉ dùng chứng chỉ tự ký cho môi trường phát triển trên máy cá nhân.
$connectionBuilder['TrustServerCertificate'] = $true

Push-Location $repoRoot
try {
    dotnet restore
    if ($LASTEXITCODE -ne 0) { throw 'Không thể restore project.' }
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'Không thể restore công cụ EF Core.' }
    dotnet user-secrets set 'ConnectionStrings:DefaultConnection' $connectionBuilder.ConnectionString --project $project
    if ($LASTEXITCODE -ne 0) { throw 'Không thể lưu kết nối vào User Secrets.' }
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    $sqlFile = Join-Path $outputDirectory 'PigFarmAI.Migrations.sql'
    dotnet ef migrations script --idempotent --output $sqlFile --project $project
    if ($LASTEXITCODE -ne 0) { throw 'Không thể xuất SQL từ migrations.' }
    Write-Host "Đã xuất schema: $sqlFile"
    if ($Apply) {
        # Refuse to update an existing database unless its backup succeeds and verifies.
        $backupPath = & (Join-Path $PSScriptRoot 'Backup-Database.ps1') -Server $Server -Database $Database -IfExists
        if ($backupPath) { Write-Host "Backup: $backupPath" }
        dotnet ef database update --connection $connectionBuilder.ConnectionString --project $project
        if ($LASTEXITCODE -ne 0) { throw 'Không thể cập nhật database. Kiểm tra tên instance và quyền Windows Authentication.' }
        Write-Host "Đã cập nhật database $Database trên $Server. Mở cùng server trong SSMS để xem."
    } else {
        Write-Host 'Chưa áp dụng SQL. Mở script trong SSMS hoặc chạy lại với -Apply để tạo/cập nhật database.'
    }
} finally {
    Pop-Location
}
