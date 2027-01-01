param([string]$Names='sample',[string]$Package='dist\QuickLook.Plugin.DWGQL_v0.7.3.qlplugin',[string]$DrawingRoot='tests\inputs',[switch]$Controls)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Web.Extensions,System.IO.Compression.FileSystem
$qa=Join-Path $PWD.Path ('tests\out\qa-'+[guid]::NewGuid().ToString('N').Substring(0,8))
[IO.Directory]::CreateDirectory($qa)|Out-Null
# Exercise fallback with a fresh extraction that omits the optional helper.
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $Package).Path)
try{
 foreach($entry in $zip.Entries){
  if($entry.Name -eq 'DwgqlCadHost.exe' -or !$entry.Name){continue}
  $dest=[IO.Path]::GetFullPath((Join-Path $qa $entry.FullName))
  if(!$dest.StartsWith($qa+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected package path'}
  [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
  [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$dest)
 }
}finally{$zip.Dispose()}
$env:WEBVIEW2_USER_DATA_FOLDER=Join-Path $PWD.Path 'tests\out\guard-profile'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path 'lib\QuickLook.Common.dll').Path)
foreach($dll in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','QuickLook.Plugin.DWGQL.dll')) {
 $asm=[Reflection.Assembly]::LoadFrom((Join-Path $qa $dll))
}
$type=$asm.GetType('QuickLook.Plugin.DWGQL.DwgPreview',$true)
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
function Field([string]$name){$type.GetField($name,$flags).GetValue($preview)}
function Pump {
 $frame=New-Object Windows.Threading.DispatcherFrame
 $tick=New-Object Windows.Threading.DispatcherTimer
 $tick.Interval=[TimeSpan]::FromMilliseconds(40)
 $tick.Add_Tick({$tick.Stop();$frame.Continue=$false})
 $tick.Start()
 [Windows.Threading.Dispatcher]::PushFrame($frame)
}
function Wait-AsyncOp($op){
 $until=[DateTime]::UtcNow.AddSeconds(10)
 while(!$op.IsCompleted -and [DateTime]::UtcNow -lt $until){Pump}
 if(!$op.IsCompleted){throw 'operation timeout'}
 $op.GetAwaiter().GetResult()
}
function Capture([string]$file){
 $stream=[IO.File]::Create((Join-Path $PWD.Path "tests\out\$file.png"))
 try{[void](Wait-AsyncOp $web.CoreWebView2.CapturePreviewAsync([Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat]::Png,$stream))}finally{$stream.Dispose()}
}
function Click-PreviewTool([string]$button){
 (Field $button).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
$window=New-Object Windows.Window
$window.Width=1150;$window.Height=790;$window.Left=-3200;$window.Top=0;$window.ShowInTaskbar=$false;$window.ShowActivated=$false
$window.Show()
try {
 $plugin=$asm.CreateInstance("QuickLook.Plugin.DWGQL.Plugin")
 if(!$plugin.CanHandle('A.DWG') -or $plugin.CanHandle('Z.3dm') -or $plugin.CanHandle('DWG.dxf') -or $plugin.CanHandle('')){throw 'Extension detection failed'}
 $file=Join-Path $qa 'invalid.dwg'
 [IO.File]::WriteAllBytes($file,[byte[]](1,2,3,4))
 $preview=[Activator]::CreateInstance($type,@($file.PSObject.BaseObject))
 $window.Content=$preview
 1..15|ForEach-Object {Pump}
 if((Field web) -or !(Field status).Text.Contains('header')){throw "Invalid drawing not rejected"}
 $preview.Dispose()
 $window.Content=$null
 Write-Output 'PASS extension filter and damaged file handling'
 $file=(Resolve-Path (Join-Path $DrawingRoot ($Names+'.dwg'))).Path
 # Exercise the host file boundary independently of the JavaScript resolver.
 $sourceType=$asm.GetType('QuickLook.Plugin.DWGQL.XrefSource',$true)
 $source=$sourceType.GetConstructors($flags)[0].Invoke(@((Join-Path $qa 'host.dwg').PSObject.BaseObject,$null))
 $open=$sourceType.GetMethod('Open',$flags)
 $child=Join-Path $qa 'child.dwg'
 [IO.File]::Copy($file,$child)
 [IO.File]::Copy($file,(Join-Path $qa 'host.dwg'))
 foreach($name in '../child.dwg','host.dwg','NUL.dwg','C:/child.dwg','//server/share/child.dwg','invalid.dwg','child.dwg:stream.dwg'){
  if($open.Invoke($source,@($name))){throw "Xref path accepted: $name"}
 }
 $stream=$open.Invoke($source,@('child.dwg'))
 if(!$stream -or $stream.CanWrite -or $stream.Position -ne 0){throw 'Local DWG Xref unavailable'}
 $stream.Dispose()
 if($open.Invoke($source,@('child.dwg'))){throw 'Exceeded request budget'}
 Write-Output 'PASS Xref path restrictions, header check, read-only open and request limit'
 $preview=[Activator]::CreateInstance($type,@($file.PSObject.BaseObject))
 $window.Content=$preview
 $end=[DateTime]::UtcNow.AddSeconds(15)
 do{Pump}while(!(Field web) -and [DateTime]::UtcNow -lt $end)
 if(!(Field web)){throw 'Browser not started'}
 if((Field engine).IsVisible){throw 'Engine selector appeared without the helper'}
 Write-Output 'PASS MLightCAD fallback without CADImport helper'
 [void]$window.Dispatcher.BeginInvoke([Action]{Click-PreviewTool action})
 Pump
 if((Field web) -or !(Field status).Text.Contains('stopped')){throw 'Stop failed'}
 [void]$window.Dispatcher.BeginInvoke([Action]{Click-PreviewTool action})
 Pump
 $end=[DateTime]::UtcNow.AddSeconds(15)
 do{Pump}while(!(Field ready) -and [DateTime]::UtcNow -lt $end)
 if(!(Field ready)){throw (Field status).Text}
 $web=Field web
 $try=Wait-AsyncOp $web.CoreWebView2.ExecuteScriptAsync('document.querySelector("#cover").hidden')
 if($try -ne 'true'){throw 'Cover remained up'}
 Click-PreviewTool alternate
 if(!(Field saved)){throw 'Saved view failed'}
 Click-PreviewTool alternate
 if(Field saved){throw 'Resume failed'}
 $preview.Dispose()
 $preview.Dispose()
 if(Field web){throw 'WebView not disposed'}
 Write-Output 'PASS load, stop, restart, saved toggle and repeat cleanup'
}finally{
 if($preview){$preview.Dispose()}
 $window.Close()
}
