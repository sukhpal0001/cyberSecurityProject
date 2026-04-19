$env:DOTNET_CLI_HOME = "$PSScriptRoot\.dotnet-home"
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ASPNETCORE_URLS = "http://localhost:5079"

if (-not $env:Security__FileEncryptionKey) {
    Write-Error "Set Security__FileEncryptionKey before running. See SecureShareHubAspNet/.env.example for the expected format."
    exit 1
}

Set-Location "$PSScriptRoot"
dotnet run --project "SecureShareHubAspNet\SecureShareHubAspNet.csproj" --no-launch-profile
