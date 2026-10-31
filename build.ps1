$env:DOTNET_CLI_HOME="D:\CVFlow\.dotnet"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT="1"

dotnet build d:\CVFlow\tests\CVFlow.Infrastructure.Tests\CVFlow.Infrastructure.Tests.csproj
