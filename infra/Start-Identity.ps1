$ErrorActionPreference = 'Stop'
$envFile = Join-Path $PSScriptRoot '.env'
if (!(Test-Path -LiteralPath $envFile)) {
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $lines = foreach ($name in @('POSTGRES_PASSWORD','KEYCLOAK_DB_PASSWORD','PROFILE_DB_PASSWORD','KEYCLOAK_ADMIN_PASSWORD')) {
            $bytes = New-Object byte[] 32
            $rng.GetBytes($bytes)
            $name + '=' + ([BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant())
        }
        $lines += 'GOOGLE_CONFIGURED=false'
        $stream = [IO.File]::Open($envFile, [IO.FileMode]::CreateNew)
        try {
            $writer = [IO.StreamWriter]::new($stream)
            try { $writer.WriteLine(($lines -join "`n")) } finally { $writer.Dispose() }
        } finally { $stream.Dispose() }
        Write-Host 'Se generaron los secretos locales en infra/.env.'
    } finally { $rng.Dispose() }
}
docker compose --env-file $envFile -f (Join-Path $PSScriptRoot 'docker-compose.yml') up --build --detach --wait --wait-timeout 240
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host 'Keycloak http://localhost:8080 | FastAPI http://127.0.0.1:8000/health'
