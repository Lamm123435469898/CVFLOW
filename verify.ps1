$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Force -Path "D:\CVFlow\.tmp" | Out-Null
New-Item -ItemType Directory -Force -Path "D:\CVFlow\.nuget" | Out-Null
New-Item -ItemType Directory -Force -Path "D:\CVFlow\.nuget\packages" | Out-Null
New-Item -ItemType Directory -Force -Path "D:\CVFlow\.dotnet" | Out-Null

$ErrorActionPreference = "Continue"

$env:DOTNET_CLI_HOME="D:\CVFlow\.dotnet"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT="1"

$env:TEMP="D:\CVFlow\.tmp"
$env:TMP="D:\CVFlow\.tmp"
$env:NUGET_PACKAGES="D:\CVFlow\.dotnet\.nuget\packages"

# ── PostgreSQL integration test credentials ───────────────────────────────────
# CVFLOW_TEST_PASSWORD must be set before running PostgreSQL integration tests.
# If not already in the environment, prompt (interactive) or fail (CI).
if (-not $env:CVFLOW_TEST_PASSWORD -and -not $env:PGPASSWORD) {
    if ([Environment]::UserInteractive) {
        $secure = Read-Host -Prompt "Enter cvflow_test_user password (WSL PostgreSQL port 55432)" -AsSecureString
        $env:CVFLOW_TEST_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
            [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
    } else {
        Write-Error "CVFLOW_TEST_PASSWORD or PGPASSWORD must be set for PostgreSQL integration tests."
        exit 1
    }
}

# Forward to PGPASSWORD so psql/pgvector CLI tools also pick it up if needed
if (-not $env:PGPASSWORD -and $env:CVFLOW_TEST_PASSWORD) {
    $env:PGPASSWORD = $env:CVFLOW_TEST_PASSWORD
}

Write-Output "--- ENVIRONMENT REDIRECTION ---"
Write-Output "TEMP: $env:TEMP"
Write-Output "TMP: $env:TMP"
Write-Output "NUGET_PACKAGES: $env:NUGET_PACKAGES"
Write-Output "DOTNET_CLI_HOME: $env:DOTNET_CLI_HOME"
Write-Output "PostgreSQL: 127.0.0.1:55432 / cvflow_test / cvflow_test_user"

$tempPath = [System.IO.Path]::GetTempPath()
Write-Output "GetTempPath: $tempPath"

Write-Output "--- RESTORE ---"
dotnet restore D:\CVFlow\CVFlow.sln /nodeReuse:false /m:1

Write-Output "--- BUILD ---"
dotnet build D:\CVFlow\CVFlow.sln --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1
dotnet build D:\CVFlow\tests\CVFlow.Domain.Tests\CVFlow.Domain.Tests.csproj --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1
dotnet build D:\CVFlow\tests\CVFlow.Application.Tests\CVFlow.Application.Tests.csproj --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1
dotnet build D:\CVFlow\tests\CVFlow.Infrastructure.Tests\CVFlow.Infrastructure.Tests.csproj --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1
dotnet build D:\CVFlow\tests\CVFlow.Api.Tests\CVFlow.Api.Tests.csproj --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1

Write-Output "--- DOMAIN TESTS ---"
dotnet test D:\CVFlow\tests\CVFlow.Domain.Tests\CVFlow.Domain.Tests.csproj --no-build --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1

Write-Output "--- APPLICATION TESTS ---"
dotnet test D:\CVFlow\tests\CVFlow.Application.Tests\CVFlow.Application.Tests.csproj --no-build --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1

Write-Output "--- INFRASTRUCTURE TESTS ---"
dotnet test D:\CVFlow\tests\CVFlow.Infrastructure.Tests\CVFlow.Infrastructure.Tests.csproj --no-build --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1

Write-Output "--- API TESTS ---"
dotnet test D:\CVFlow\tests\CVFlow.Api.Tests\CVFlow.Api.Tests.csproj --no-build --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1

Write-Output "--- FULL SOLUTION TESTS ---"
dotnet test D:\CVFlow\CVFlow.sln --no-build --no-restore /nodeReuse:false /p:UseSharedCompilation=false /m:1
