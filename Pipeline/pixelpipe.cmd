@echo off
rem Run the texture pipeline tool. .NET telemetry is turned off for this run.
set DOTNET_CLI_TELEMETRY_OPTOUT=1
set DOTNET_NOLOGO=1
set DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
dotnet run -c Release --project "%~dp0PixelPipeline.csproj" -- %*
