param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $RepoRoot

try {
    Write-Host "==> Instalando dependências do frontend (se necessário)..." -ForegroundColor Cyan
    if (-not (Test-Path (Join-Path $RepoRoot "frontend\node_modules"))) {
        npm --prefix frontend ci
        if ($LASTEXITCODE -ne 0) {
            throw "Falha ao instalar dependências do frontend."
        }
    }

    Write-Host "==> Executando typecheck do frontend..." -ForegroundColor Cyan
    npm --prefix frontend run typecheck
    if ($LASTEXITCODE -ne 0) {
        throw "Falha no typecheck do frontend."
    }

    Write-Host "==> Executando build de produção do frontend (wwwroot)..." -ForegroundColor Cyan
    npm --prefix frontend run build
    if ($LASTEXITCODE -ne 0) {
        throw "Falha no build do frontend."
    }

    Write-Host "==> Compilando solução .NET ($Configuration)..." -ForegroundColor Cyan
    dotnet build X32Mixer.sln -c $Configuration
    if ($LASTEXITCODE -ne 0) {
        throw "Falha no build .NET."
    }

    Write-Host ""
    Write-Host "Build Single-App concluído com sucesso!" -ForegroundColor Green
    Write-Host "Para iniciar o servidor em porta única (http://localhost:5000):" -ForegroundColor Yellow
    Write-Host "  dotnet run --project src/X32Mixer.Server -c $Configuration" -ForegroundColor White
}
finally {
    Pop-Location
}
