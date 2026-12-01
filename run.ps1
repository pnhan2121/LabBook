# Chạy toàn bộ LabBook trên máy dev (Windows PowerShell)
# Cách dùng: mở PowerShell trong thư mục LabBook rồi chạy
#   powershell -ExecutionPolicy Bypass -File .\run.ps1

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

# Lệnh ngoài (docker, dotnet) không tự dừng script khi lỗi -> kiểm tra mã thoát sau mỗi bước
function Assert-Success($step) {
    if ($LASTEXITCODE -ne 0) {
        Write-Host "XXX Loi o buoc: $step. Script dung lai." -ForegroundColor Red
        exit 1
    }
}

Write-Host "==> 1/5 Bat PostgreSQL + pgAdmin (Docker)..." -ForegroundColor Cyan
docker compose up -d --wait
Assert-Success "docker compose"

Write-Host "==> 2/5 Kiem tra cong cu dotnet-ef..." -ForegroundColor Cyan
$env:PATH += ";$env:USERPROFILE\.dotnet\tools"
if (-not (Get-Command dotnet-ef -ErrorAction SilentlyContinue)) {
    dotnet tool install --global dotnet-ef
    Assert-Success "cai dotnet-ef"
}

Set-Location "src/LabBook.Api"

Write-Host "==> 3/5 Tai package (dotnet restore)..." -ForegroundColor Cyan
dotnet restore
Assert-Success "dotnet restore"

Write-Host "==> 4/5 Tao migration (neu chua co)..." -ForegroundColor Cyan
if (-not (Test-Path "Data/Migrations")) {
    dotnet ef migrations add InitialCreate --output-dir Data/Migrations
    Assert-Success "tao migration"
}

Write-Host "==> 5/5 Chay API. Khi thay 'Now listening on' thi mo http://localhost:5209/swagger (Ctrl+C de dung)" -ForegroundColor Green
dotnet run --launch-profile http
