# Levanta la API (http://localhost:5200) y la web (http://localhost:3000) en local.
# Requisitos: .NET 10 SDK, Node 20+, PostgreSQL corriendo en localhost:5432.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Write-Host 'Iniciando API en http://localhost:5200 (Swagger: /swagger)' -ForegroundColor Cyan
$api = Start-Process dotnet -ArgumentList 'run', '--project', "$root/src/Arraigo.Api", '--launch-profile', 'http' -PassThru -NoNewWindow

if (-not (Test-Path "$root/web/node_modules")) { npm --prefix "$root/web" install }
Write-Host 'Iniciando web en http://localhost:3000' -ForegroundColor Cyan
$web = Start-Process npm -ArgumentList '--prefix', "$root/web", 'run', 'dev' -PassThru -NoNewWindow

try { Wait-Process -Id $api.Id, $web.Id }
finally {
    Stop-Process -Id $api.Id, $web.Id -ErrorAction SilentlyContinue
}
