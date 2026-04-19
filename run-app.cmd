@echo off
set "DOTNET_CLI_HOME=%~dp0.dotnet-home"
set "ASPNETCORE_ENVIRONMENT=Development"
set "ASPNETCORE_URLS=http://localhost:5079"
if "%Security__FileEncryptionKey%"=="" (
    echo Set Security__FileEncryptionKey before running. See SecureShareHubAspNet\.env.example for the expected format.
    exit /b 1
)
cd /d "%~dp0"
dotnet run --project "SecureShareHubAspNet\SecureShareHubAspNet.csproj" --no-launch-profile
