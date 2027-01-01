param([string]$Package='dist\QuickLook.Plugin.DWGQL_v0.6.0.qlplugin',[string]$DrawingRoot='tests\inputs',[string]$Only='*')
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..\..')
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Web.Extensions,System.IO.Compression.FileSystem
$dest=[IO.Directory]::CreateDirectory((Join-Path $PWD.Path 'tests\out\comparison')).FullName
$qa=[IO.Directory]::CreateDirectory((Join-Path $PWD.Path ('tests\out\qa-'+[guid]::NewGuid().ToString('N').Substring(0,8)))).FullName
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Package).Path,$qa)
$env:WEBVIEW2_USER_DATA_FOLDER=Join-Path $PWD.Path 'tests\out\profile'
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
$window=New-Object Windows.Window
$window.WindowStyle='None';$window.ResizeMode='NoResize';$window.Width=1500;$window.Height=1030;$window.Left=-5000;$window.Top=0;$window.ShowInTaskbar=$false;$window.ShowActivated=$false
$window.Show()
try{
 foreach($file in Get-ChildItem -LiteralPath $DrawingRoot -Filter '*.dwg' | Where-Object BaseName -like $Only | Sort-Object Length){
  $n=$file.BaseName
  $info=[ordered]@{name=$n;bytes=$file.Length;sha256=(Get-FileHash -LiteralPath $file.FullName).Hash;version=$asm.GetName().Version.ToString();layout='Model';ok=$false}
  $preview=[Activator]::CreateInstance($type,@($file.FullName))
  try{
   $clock=[Diagnostics.Stopwatch]::StartNew()
   $window.Content=$preview
   $requested=$false
   do{
    Pump
    $status=(Field status).Text
    if(!$requested -and $status.Contains("Load on demand")){
      $requested=$true
      [void]$window.Dispatcher.BeginInvoke([Action]{
       (Field action).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
      })
      continue
    }
    if((Field ready) -or ((Field started) -and !$status.StartsWith('Opening') -and !(Field elapsed).IsRunning)){break}
   }while($clock.Elapsed.TotalSeconds -lt 160)
   $info.ms=(Field elapsed).ElapsedMilliseconds
   $info.status=$status
   if(Field ready){
    $info.layout=(Field layouts).SelectedItem
    1..6|ForEach-Object {Pump}
    $stream=[IO.File]::Create((Join-Path $dest "$n.ml.png"))
    try{
     $op=(Field web).CoreWebView2.CapturePreviewAsync([Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat]::Png,$stream)
     $until=[DateTime]::UtcNow.AddSeconds(12)
     while(!$op.IsCompleted -and [DateTime]::UtcNow -lt $until){Pump}
     if(!$op.IsCompleted){throw 'capture timeout'}
     [void]$op.GetAwaiter().GetResult()
    }finally{$stream.Dispose()}
    $info.ok=$true
   }
  }catch{$info.status=$_.Exception.Message}
  finally{$preview.Dispose();$window.Content=$null;Pump}
  $info | ConvertTo-Json -Compress | Tee-Object -FilePath (Join-Path $dest "$n.ml.json")
 }
}finally{$window.Close()}
