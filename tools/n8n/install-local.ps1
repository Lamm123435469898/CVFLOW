#requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
if((Get-PSDrive C).Free -lt 1GB){throw 'BLOCKED: free at least 1 GB on C first; 3-5 GB recommended. No automatic cleanup.'}
$root='D:\CVFlow\.local'
$portable=Join-Path $root 'n8n-install\node-v24.22.2-win-x64'
$runtime=Join-Path $root 'n8n-runtime'
if(!(Test-Path -LiteralPath (Join-Path $portable 'node.exe'))){throw 'Verified portable Node prerequisite missing'}
if((Get-PSDrive D).Free -lt 3GB){throw 'Insufficient free space on D'}
foreach($directory in @($runtime,(Join-Path $root 'n8n-temp'),(Join-Path $root 'n8n-npm-cache'),(Join-Path $root 'n8n-install-appdata'))){[void][IO.Directory]::CreateDirectory($directory)}
$start=[Diagnostics.ProcessStartInfo]::new();$start.FileName=Join-Path $portable 'node.exe'
$start.UseShellExecute=$false;$start.WorkingDirectory=$runtime;$start.Environment.Clear()
foreach($name in @('SystemRoot','ComSpec','USERPROFILE')){if([Environment]::GetEnvironmentVariable($name)){$start.Environment[$name]=[Environment]::GetEnvironmentVariable($name)}}
$start.Environment['PATH']=$portable+';C:\Windows\System32;C:\Windows'
$start.Environment['TEMP']=Join-Path $root 'n8n-temp';$start.Environment['TMP']=$start.Environment['TEMP']
$start.Environment['APPDATA']=Join-Path $root 'n8n-install-appdata';$start.Environment['LOCALAPPDATA']=$start.Environment['APPDATA']
foreach($argument in @((Join-Path $portable 'node_modules\npm\bin\npm-cli.js'),'install','--prefix',$runtime,'--save-exact','n8n@2.45.6','--cache',(Join-Path $root 'n8n-npm-cache'),'--registry=https://registry.npmjs.org',('--userconfig='+$root+'\n8n-empty-user.npmrc'),('--globalconfig='+$root+'\n8n-empty-global.npmrc'),'--no-audit','--no-fund','--update-notifier=false','--prefer-offline','--maxsockets=5','--fetch-retries=0','--fetch-timeout=30000')){$start.ArgumentList.Add($argument)}
$process=[Diagnostics.Process]::new();$process.StartInfo=$start
try{
 [void]$process.Start()
 Write-Output ('OWNED_NPM_INSTALL_PID='+$process.Id+'; prefer-offline; sockets=5; overall-deadline=45m')
 if(!$process.WaitForExit(2700000)){
  $process.Kill($true)
  if(!$process.WaitForExit(10000)){throw 'Install timeout; owned process cleanup UNVERIFIED'}
  throw 'Install exceeded 45-minute deadline; owned install stopped; partial files retained'
 }
 Write-Output ('N8N_LOCAL_INSTALL_EXIT='+$process.ExitCode);exit $process.ExitCode
}
finally{$start.Environment.Clear();$process.Dispose()}
