# Run from the repository root in PowerShell 7. The input directory is read-only to this test.
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
$folder = Get-Item -LiteralPath $Directory
if (!$folder.PSIsContainer -or $folder.FullName -notmatch '^[A-Za-z]:\\') { throw 'Expected a local directory' }
$Directory = $folder.FullName
$appId=(winapp run . -c Release --arch x64 --devtools off --detach --json | ConvertFrom-Json).ProcessId
if (!$appId) {throw 'Release launch failed'}
"PID: $appId"
$p=Get-Process -Id $appId
for($i=0;$i -lt 200 -and !$p.MainWindowHandle;$i++){Start-Sleep -Milliseconds 10;$p.Refresh()}
"HWND ms: $(([datetime]::Now - $p.StartTime).TotalMilliseconds)"
Start-Sleep -Seconds 2
$wnd=$p.MainWindowHandle
if (!$wnd) { throw 'No main window' }
if (!('MfeProbe' -as [type])) {
Add-Type -TypeDefinition @"
using System;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
public class MfeProbe {
 [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 public static Task<string> Probe(IntPtr hwnd) => Task.Run(()=>{
    var timer=Stopwatch.StartNew(); double max=0; int n=0,fail=0;
    while(timer.ElapsedMilliseconds<2500){
      var start=timer.Elapsed.TotalMilliseconds;
      if(SendMessageTimeout(hwnd,0,IntPtr.Zero,IntPtr.Zero,2,500,out _)==IntPtr.Zero)fail++;
      max=Math.Max(timer.Elapsed.TotalMilliseconds-start,max); n++;
      System.Threading.Thread.Sleep(8);
    }
    return $"Samples={n}, timeout={fail}, max={max:F2}ms";
 });
}
"@
}
winapp ui invoke 编辑地址 -w $wnd
winapp ui set-value Address $Directory -w $wnd
if ($LASTEXITCODE){throw 'address'}
$task=[MfeProbe]::Probe($wnd)
winapp ui send-keys enter --target Address -w $wnd
$task.Result
if ($LASTEXITCODE) {throw 'Navigation failed'}
$rows=winapp ui inspect -w $wnd -d 7
$rows | Select-String 'Status Text'
"UIA list items: $(($rows -match 'ListItem').Count)"
Get-Process -Id $appId | Format-Table Id,WorkingSet64,PeakWorkingSet64
