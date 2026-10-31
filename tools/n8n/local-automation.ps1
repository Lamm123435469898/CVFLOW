#requires -Version 7.0
[CmdletBinding()]
param([ValidateSet('Start','Acceptance')][string]$Action='Acceptance')
$ErrorActionPreference='Stop'
if((Get-PSDrive C).Free -lt 1GB){throw 'Insufficient free space on C; no automatic cleanup'}
$start=[Diagnostics.ProcessStartInfo]::new()
$start.FileName='D:\CVFlow\.local\n8n-install\node-v24.22.2-win-x64\node.exe'
$start.WorkingDirectory='D:\CVFlow';$start.UseShellExecute=$false;$start.Environment.Clear()
foreach($name in @('SystemRoot','ComSpec','USERPROFILE')){if([Environment]::GetEnvironmentVariable($name)){$start.Environment[$name]=[Environment]::GetEnvironmentVariable($name)}}
foreach($name in @('SystemRoot','ComSpec','USERPROFILE')){if([Environment]::GetEnvironmentVariable($name)){$start.Environment[$name]=[Environment]::GetEnvironmentVariable($name)}}
$start.Environment['TEMP']='D:\CVFlow\.local\n8n-temp';$start.Environment['TMP']=$start.Environment['TEMP']
$start.Environment['PATH']='D:\CVFlow\.local\n8n-install\node-v24.22.2-win-x64;C:\Windows\System32;C:\Windows'
$file=if($Action -eq 'Start'){'run-runtime-demo.cjs'}else{'runtime-acceptance.cjs'}
$start.ArgumentList.Add((Join-Path 'D:\CVFlow\tools\n8n' $file))
$process=[Diagnostics.Process]::new();$process.StartInfo=$start
try{
 [void]$process.Start();Write-Output ('OWNED_SYNTHETIC_ADAPTER_PID='+$process.Id+'; action='+$Action)
 if($Action -eq 'Start'){$process.WaitForExit()}
 elseif(!$process.WaitForExit(180000)){$process.Kill($true);throw 'Acceptance deadline; inspect owned cleanup; no automatic retry'}
 if($process.ExitCode -ne 0){throw ('Synthetic automation command did not pass; exit='+$process.ExitCode)}
}finally{$start.Environment.Clear();$process.Dispose()}
