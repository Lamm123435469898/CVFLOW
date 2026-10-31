#requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('Version', 'ImportFake', 'ImportFakeBookingOnly', 'ImportDurableSynthetic', 'PublishDurableSynthetic', 'List', 'ExportCheck', 'Start')]
    [string]$Action = 'Version'
)

$ErrorActionPreference = 'Stop'
$packageRoot = 'D:\npm-global\node_modules\n8n'
$packageFile = Join-Path $packageRoot 'package.json'
$node = 'D:\node.exe'
$root = 'D:\CVFlow\.local'
$profile = Join-Path $root 'n8n-profile-existing-2.22.6'
$temp = Join-Path $root 'n8n-existing-temp'

if (!(Test-Path -LiteralPath $packageFile) -or !(Test-Path -LiteralPath $node)) {
    throw 'Existing n8n runtime or Node executable is missing.'
}
$package = [IO.File]::ReadAllText($packageFile) | ConvertFrom-Json
if ($package.name -cne 'n8n' -or $package.version -cne '2.22.6' -or $package.engines.node -notmatch '22') {
    throw 'Existing n8n identity, version, or Node engine does not match the pinned local runtime.'
}

foreach ($directory in @($profile, $temp)) { [void][IO.Directory]::CreateDirectory($directory) }
$identity = [Security.Principal.WindowsIdentity]::GetCurrent().User
$acl = [Security.AccessControl.DirectorySecurity]::new()
$acl.SetOwner($identity)
$acl.SetAccessRuleProtection($true, $false)
foreach ($sid in @(
    $identity,
    [Security.Principal.SecurityIdentifier]::new('S-1-5-21-1092538559-2466953273-3291896789-1002'),
    [Security.Principal.SecurityIdentifier]::new('S-1-5-18'),
    [Security.Principal.SecurityIdentifier]::new('S-1-5-32-544')
)) {
    $rule = [Security.AccessControl.FileSystemAccessRule]::new($sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')
    [void]$acl.AddAccessRule($rule)
}
[IO.FileSystemAclExtensions]::SetAccessControl([IO.DirectoryInfo]::new($profile), $acl)

$commands = [Collections.Generic.List[string[]]]::new()
switch ($Action) {
    'Version' { $commands.Add([string[]]@('--version')) }
    'List' { $commands.Add([string[]]@('list:workflow')) }
    'ImportDurableSynthetic' {
        $commands.Add([string[]]@('import:workflow', '--input=D:\CVFlow\integrations\n8n\03-local-durable-synthetic.json'))
    }
    'PublishDurableSynthetic' {
        $commands.Add([string[]]@('publish:workflow', '--id=cvflowLocalDurableSynthetic'))
    }
    'ExportCheck' {
        $export = Join-Path $root 'n8n-existing-workflow-export-check.json'
        $commands.Add([string[]]@('export:workflow', '--all', ('--output=' + $export)))
    }
    'ImportFake' {
        $imports = Join-Path $root 'n8n-existing-imports'
        [void][IO.Directory]::CreateDirectory($imports)
        foreach ($definition in @(
            @('01-approved-invitation.fake.json', 'cvflowLocalFakeInvitation'),
            @('02-booking-confirmation.fake.json', 'cvflowLocalFakeBooking')
        )) {
            $source = Join-Path 'D:\CVFlow\integrations\n8n' $definition[0]
            $workflow = Get-Content -LiteralPath $source -Raw | ConvertFrom-Json -AsHashtable
            if ($workflow.active -ne $false -or $workflow.nodes[0].type -cne 'n8n-nodes-base.manualTrigger') {
                throw 'Only inactive manual fake workflows may be imported by this action.'
            }
            $workflow.id = $definition[1]
            $destination = Join-Path $imports $definition[0]
            [IO.File]::WriteAllText($destination, ($workflow | ConvertTo-Json -Depth 80))
            $commands.Add([string[]]@('import:workflow', ('--input=' + $destination)))
        }
    }
    'ImportFakeBookingOnly' {
        $source = 'D:\CVFlow\integrations\n8n\02-booking-confirmation.fake.json'
        $workflow = Get-Content -LiteralPath $source -Raw | ConvertFrom-Json -AsHashtable
        if ($workflow.active -ne $false -or $workflow.nodes[0].type -cne 'n8n-nodes-base.manualTrigger') {
            throw 'Only the inactive manual fake booking workflow may be imported by this action.'
        }
        $workflow.id = 'cvflowLocalFakeBooking'
        $destination = Join-Path (Join-Path $root 'n8n-existing-imports') '02-booking-confirmation.fake.json'
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        [IO.File]::WriteAllText($destination, ($workflow | ConvertTo-Json -Depth 80))
        $commands.Add([string[]]@('import:workflow', ('--input=' + $destination)))
    }
    'Start' { $commands.Add([string[]]@('start')) }
}

foreach ($arguments in $commands) {
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $node
    $start.WorkingDirectory = $packageRoot
    $start.UseShellExecute = $false
    $start.Environment.Clear()
    foreach ($name in @('SystemRoot', 'ComSpec', 'USERPROFILE')) {
        $value = [Environment]::GetEnvironmentVariable($name)
        if ($value) { $start.Environment[$name] = $value }
    }
    $start.Environment['PATH'] = 'D:\;C:\Windows\System32;C:\Windows'
    $start.Environment['TEMP'] = $temp
    $start.Environment['TMP'] = $temp
    $start.Environment['APPDATA'] = Join-Path $root 'n8n-existing-appdata'
    $start.Environment['LOCALAPPDATA'] = $start.Environment['APPDATA']
    $settings = @{
        N8N_USER_FOLDER = $profile
        DB_TYPE = 'sqlite'
        N8N_HOST = '127.0.0.1'
        N8N_LISTEN_ADDRESS = '127.0.0.1'
        N8N_PORT = '5678'
        N8N_PROTOCOL = 'http'
        N8N_DIAGNOSTICS_ENABLED = 'false'
        N8N_VERSION_NOTIFICATIONS_ENABLED = 'false'
        N8N_TEMPLATES_ENABLED = 'false'
        N8N_PERSONALIZATION_ENABLED = 'false'
        N8N_COMMUNITY_PACKAGES_ENABLED = 'false'
        N8N_PUBLIC_API_DISABLED = 'true'
        N8N_DISABLED_MODULES = 'mcp-registry'
        N8N_RUNNERS_GRANT_TOKEN_TTL = '120'
        N8N_LOG_LEVEL = 'warn'
        N8N_BLOCK_ENV_ACCESS_IN_NODE = 'true'
        GENERIC_TIMEZONE = 'Asia/Bangkok'
        TZ = 'Asia/Bangkok'
        EXECUTIONS_DATA_SAVE_ON_ERROR = 'none'
        EXECUTIONS_DATA_SAVE_ON_SUCCESS = 'none'
        EXECUTIONS_DATA_SAVE_MANUAL_EXECUTIONS = 'false'
        N8N_METRICS = 'false'
    }
    foreach ($entry in $settings.GetEnumerator()) { $start.Environment[$entry.Key] = $entry.Value }
    $start.ArgumentList.Add((Join-Path $packageRoot 'bin\n8n'))
    foreach ($argument in $arguments) { $start.ArgumentList.Add($argument) }

    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $start
    try {
        [void]$process.Start()
        Write-Output ('OWNED_EXISTING_N8N_PID=' + $process.Id + '; action=' + $Action + '; profile=isolated')
        if ($Action -eq 'Start') {
            $process.WaitForExit()
        }
        elseif (!$process.WaitForExit(120000)) {
            $process.Kill($true)
            if (!$process.WaitForExit(10000)) { throw 'CLI timeout; owned process cleanup UNVERIFIED.' }
            throw 'CLI timeout; owned process stopped; no retry was attempted.'
        }
        if ($process.ExitCode -ne 0) { throw ('Existing n8n CLI action failed; exit=' + $process.ExitCode) }
    }
    finally {
        $start.Environment.Clear()
        $process.Dispose()
    }
}
