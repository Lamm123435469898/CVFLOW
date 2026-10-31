#requires -Version 7.0
[CmdletBinding()]
param([ValidateSet('Version','Start','ImportFake','ImportDurableSynthetic','PublishDurableSynthetic','List','ExecuteInvitation')][string]$Action='Version')
$ErrorActionPreference='Stop'
if($Action -ne 'Version' -and (Get-PSDrive C).Free -lt 1GB){throw 'BLOCKED: free at least 1 GB on C before initializing/running n8n; 3-5 GB recommended. No automatic cleanup.'}
$root='D:\CVFlow\.local'
$portable=Join-Path $root 'n8n-install\node-v24.22.2-win-x64'
$runtime=Join-Path $root 'n8n-runtime'
$profile=Join-Path $root 'n8n-profile'
if(!(Test-Path -LiteralPath (Join-Path $runtime 'node_modules\n8n\bin\n8n'))){throw 'Pinned local n8n is not installed'}
$packageFile=Join-Path $runtime 'node_modules\n8n\package.json'
if(!(Test-Path -LiteralPath $packageFile)){throw 'Ban cai n8n chua day du: thieu package.json. Khong khoi chay profile.'}
$package=[IO.File]::ReadAllText($packageFile)|ConvertFrom-Json
if($package.name -cne 'n8n' -or $package.version -cne '2.45.6'){throw 'Pinned n8n package identity/version mismatch'}
foreach($directory in @($profile,(Join-Path $root 'n8n-temp'))){[void][IO.Directory]::CreateDirectory($directory)}
# Limit only this newly owned profile. DACL only; never touch the pre-existing D:\n8n-data.
$identity=[Security.Principal.WindowsIdentity]::GetCurrent().User
$acl=[Security.AccessControl.DirectorySecurity]::new()
$acl.SetOwner($identity);$acl.SetAccessRuleProtection($true,$false)
foreach($sid in @($identity,[Security.Principal.SecurityIdentifier]::new('S-1-5-21-1092538559-2466953273-3291896789-1002'),[Security.Principal.SecurityIdentifier]::new('S-1-5-18'),[Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))){
 $rule=[Security.AccessControl.FileSystemAccessRule]::new($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow');[void]$acl.AddAccessRule($rule)
}
[IO.FileSystemAclExtensions]::SetAccessControl([IO.DirectoryInfo]::new($profile),$acl)
$commands=[Collections.Generic.List[string[]]]::new()
switch($Action){
 'Version' {$commands.Add([string[]]@('--version'))}
 'Start' {$commands.Add([string[]]@('start'))}
 'List' {$commands.Add([string[]]@('list:workflow'))}
 'ExecuteInvitation' {$commands.Add([string[]]@('execute','--id=cvflowLocalFakeInvitation'))}
 'ImportDurableSynthetic' {$commands.Add([string[]]@('import:workflow','--input=D:\CVFlow\integrations\n8n\03-local-durable-synthetic.json'))}
 'PublishDurableSynthetic' {$commands.Add([string[]]@('publish:workflow','--id=cvflowLocalDurableSynthetic'))}
 'ImportFake' {
  $imports=Join-Path $root 'n8n-imports';[void][IO.Directory]::CreateDirectory($imports)
  foreach($definition in @(@('01-approved-invitation.fake.json','cvflowLocalFakeInvitation'),@('02-booking-confirmation.fake.json','cvflowLocalFakeBooking'))){
   $workflow=Get-Content -LiteralPath (Join-Path 'D:\CVFlow\integrations\n8n' $definition[0]) -Raw | ConvertFrom-Json -AsHashtable
   if($workflow.active -ne $false -or $workflow.nodes[0].type -cne 'n8n-nodes-base.manualTrigger'){throw 'Inactive manual fake workflow required'}
   $workflow.id=$definition[1];$destination=Join-Path $imports $definition[0]
   [IO.File]::WriteAllText($destination,($workflow|ConvertTo-Json -Depth 80))
   $commands.Add([string[]]@('import:workflow',('--input='+$destination)))
  }
 }
}
foreach($arguments in $commands){
 $start=[Diagnostics.ProcessStartInfo]::new();$start.FileName=Join-Path $portable 'node.exe';$start.UseShellExecute=$false;$start.WorkingDirectory=$runtime;$start.Environment.Clear()
 foreach($name in @('SystemRoot','ComSpec','USERPROFILE')){if([Environment]::GetEnvironmentVariable($name)){$start.Environment[$name]=[Environment]::GetEnvironmentVariable($name)}}
 $start.Environment['PATH']=$portable+';C:\Windows\System32;C:\Windows'
 $start.Environment['TEMP']=Join-Path $root 'n8n-temp';$start.Environment['TMP']=$start.Environment['TEMP']
 $start.Environment['APPDATA']=Join-Path $root 'n8n-install-appdata';$start.Environment['LOCALAPPDATA']=$start.Environment['APPDATA']
 $settings=@{N8N_USER_FOLDER=$profile;DB_TYPE='sqlite';N8N_HOST='127.0.0.1';N8N_LISTEN_ADDRESS='127.0.0.1';N8N_PORT='5678';N8N_PROTOCOL='http';N8N_DIAGNOSTICS_ENABLED='false';N8N_VERSION_NOTIFICATIONS_ENABLED='false';N8N_TEMPLATES_ENABLED='false';N8N_PERSONALIZATION_ENABLED='false';N8N_COMMUNITY_PACKAGES_ENABLED='false';N8N_PUBLIC_API_DISABLED='true';N8N_LOG_LEVEL='warn';N8N_BLOCK_ENV_ACCESS_IN_NODE='true';GENERIC_TIMEZONE='Asia/Bangkok';TZ='Asia/Bangkok';EXECUTIONS_DATA_SAVE_ON_ERROR='none';EXECUTIONS_DATA_SAVE_ON_SUCCESS='none';EXECUTIONS_DATA_SAVE_MANUAL_EXECUTIONS='false';N8N_METRICS='false'}
 foreach($entry in $settings.GetEnumerator()){$start.Environment[$entry.Key]=$entry.Value}
 $start.ArgumentList.Add((Join-Path $runtime 'node_modules\n8n\bin\n8n'));foreach($a in $arguments){$start.ArgumentList.Add($a)}
 $process=[Diagnostics.Process]::new();$process.StartInfo=$start
 try{
  [void]$process.Start();Write-Output ('OWNED_N8N_PID='+$process.Id+'; action='+$Action)
  if($Action -eq 'Start'){$process.WaitForExit()}
  elseif(!$process.WaitForExit(120000)){$process.Kill($true);throw 'Local n8n command timeout; no automatic retry; inspect owned process cleanup'}
  if($process.ExitCode -ne 0){throw ('Local n8n action failed; exit='+$process.ExitCode)}
 }
 finally{$start.Environment.Clear();$process.Dispose()}
}
