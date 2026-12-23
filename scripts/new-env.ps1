# Writes .env for docker compose with random secrets. It never overwrites an existing file.
$ErrorActionPreference = 'Stop'
$path = Join-Path (Split-Path $PSScriptRoot -Parent) '.env'
if (Test-Path $path) { Write-Output ".env already exists; nothing changed."; return }

function New-Secret([int]$Bytes = 24) {
    $buffer = New-Object byte[] $Bytes
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($buffer)
    # Letters and digits only, so no value needs quoting. The prefix satisfies SQL Server's password policy.
    'Sf1-' + ([Convert]::ToBase64String($buffer) -replace '[^A-Za-z0-9]', '')
}

$seed = New-Secret 12
@(
    "MSSQL_SA_PASSWORD=$(New-Secret)"
    "APP_DB_PASSWORD=$(New-Secret)"
    "JWT_SIGNING_KEY=$(New-Secret 48)"
    "SPAFLOW_SEED_PASSWORD=$seed"
) | Set-Content -Path $path -Encoding ascii

Write-Output "Wrote $path"
Write-Output "Demo account password (also in .env): $seed"
