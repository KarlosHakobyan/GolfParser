$ErrorActionPreference = "Stop"

Write-Host "Golf Parser - private access setup" -ForegroundColor Green
Write-Host "Run this script from the GolfParser.Api project folder."

$project = Get-Location
if (-not (Test-Path (Join-Path $project "GolfParser.Api.csproj"))) {
    throw "GolfParser.Api.csproj was not found. Open PowerShell in backend/GolfParser.Api and run .\setup-auth.ps1"
}

$jwtKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(64))
dotnet user-secrets set "Auth:Jwt:SigningKey" $jwtKey
if ($LASTEXITCODE -ne 0) { throw "Could not save JWT signing key." }

$adminUsername = Read-Host "Choose the first administrator username"
$adminPassword = Read-Host "Choose the first administrator password (minimum 12 characters)"
if ([string]::IsNullOrWhiteSpace($adminUsername)) { throw "Username cannot be empty." }
if ($adminPassword.Length -lt 12) { throw "Password must contain at least 12 characters." }

dotnet user-secrets set "Auth:BootstrapAdmin:Username" $adminUsername
if ($LASTEXITCODE -ne 0) { throw "Could not save administrator username." }
dotnet user-secrets set "Auth:BootstrapAdmin:Password" $adminPassword
if ($LASTEXITCODE -ne 0) { throw "Could not save administrator password." }

Write-Host ""
Write-Host "Security settings saved. Start the API once to create the initial Admin user." -ForegroundColor Green
Write-Host "The Users table is created automatically without deleting existing tournament data."
