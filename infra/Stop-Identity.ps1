$ErrorActionPreference = 'Stop'
$envFile = Join-Path $PSScriptRoot '.env'
if (!(Test-Path -LiteralPath $envFile)) { return }
docker compose --env-file $envFile -f (Join-Path $PSScriptRoot 'docker-compose.yml') down
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
