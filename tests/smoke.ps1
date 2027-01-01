param([string]$Names='sample',[string]$Package='dist\QuickLook.Plugin.DWGQL_v0.7.3.qlplugin',[string]$DrawingRoot='tests\inputs',[switch]$Controls,[switch]$LoadLarge,[switch]$Compare,[switch]$Palette,[switch]$AllLayouts,[switch]$CadOnly,[string]$ProjectRoot,[int]$ExpectRefs=-1)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Web.Extensions,System.IO.Compression.FileSystem
$qa=Join-Path $PWD.Path ('tests\out\qa-'+[guid]::NewGuid().ToString('N').Substring(0,8))
[IO.Directory]::CreateDirectory($qa)|Out-Null
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Package).Path,$qa)
$env:WEBVIEW2_USER_DATA_FOLDER=Join-Path $PWD.Path 'tests\out\smoke-profile'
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
function CadField([string]$name){
 $pane=Field cad
 $pane.GetType().GetField($name,$flags).GetValue($pane)
}
function Select-Engine([int]$index){
 [void]$window.Dispatcher.BeginInvoke([Action]{$selector.SelectedIndex=$index})
 Pump
}
function Save-Canvas($bitmap,[string]$name){
 $stream=[IO.File]::Create((Join-Path $PWD.Path "tests\out\$name.png"))
 try{
  $codec=New-Object Windows.Media.Imaging.PngBitmapEncoder
  $codec.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
  $codec.Save($stream)
 }finally{$stream.Dispose()}
}
function Confirm-Cad([string]$layout){
 $until=[DateTime]::UtcNow.AddSeconds(95)
 do{Pump}while(((CadField pending) -or (Field status).Text.StartsWith('Changing')) -and [DateTime]::UtcNow -lt $until)
 if(!(CadField image).Source -or (CadField tabs).SelectedItem -ne $layout){throw "CADImport failed on $layout $((CadField status).Text)"}
 Write-Output "PASS $((CadField status).Text)"
}
$window=New-Object Windows.Window
$window.Width=1150;$window.Height=790;$window.Left=-3200;$window.Top=0;$window.ShowInTaskbar=$false;$window.ShowActivated=$false
$window.Show()
try{
 foreach($n in $Names.Split('|')){
  $file=(Resolve-Path (Join-Path $DrawingRoot ($n+'.dwg'))).Path
  $clock=[Diagnostics.Stopwatch]::StartNew()
  $preview=[Activator]::CreateInstance($type,@($file.PSObject.BaseObject))
  if($ProjectRoot){
   $root=(Resolve-Path -LiteralPath $ProjectRoot).Path
   $type.GetField('projectRoot',$flags).SetValue($preview,$root.PSObject.BaseObject)
  }
  $window.Content=$preview
  try{
   if($CadOnly){
    $timeout=[datetime]::UtcNow.AddSeconds(10)
    do{Pump}while(!(Field drawing) -and [datetime]::UtcNow -lt $timeout)
    $selector=Field engine
    if(!$selector.IsVisible){throw 'CADImport unavailable'}
    Select-Engine 1
    Confirm-Cad 'Model'
    Save-Canvas (CadField image).Source "snapshot-$n"
    continue
   }
   $prev='';$seen=$false;$snap=$false;$requested=$false;$peak=0;$sample=0
   $mem=$type.GetMethod('Memory',[Reflection.BindingFlags]'Static,NonPublic')
   do{
    Pump
    $status=(Field status).Text
    $web=Field web
    if($web -and $web.CoreWebView2 -and $clock.ElapsedMilliseconds -ge $sample){
     $used=$mem.Invoke($null,@($web.CoreWebView2))-(Field memoryBase)
     $peak=[math]::Max([long]$peak,[long]$used)
     $sample=$clock.ElapsedMilliseconds+400
    }
    if($status -ne $prev){Write-Output "$n $($clock.ElapsedMilliseconds)ms $status";$prev=$status}
    if(!$seen -and (Field drawing)){Write-Output "Header $($clock.ElapsedMilliseconds)ms PNG $([bool]((Field drawing).GetType().GetField('Bitmap',$flags).GetValue((Field drawing))))";$seen=$true}
    if($LoadLarge -and !$requested -and $status.Contains("Load on demand")){
      $requested=$true
      [void]$window.Dispatcher.BeginInvoke([Action]{Click-PreviewTool action})
      continue
    }
    if((Field ready) -or ((Field started) -and !$status.StartsWith('Opening') -and !(Field elapsed).IsRunning)){break}
    if($Controls -and $clock.Elapsed.TotalSeconds -gt 3 -and !$snap -and $web -and $web.CoreWebView2){
      $snap=$true;Wait-AsyncOp $web.CoreWebView2.ExecuteScriptAsync('document.body.innerText.slice(-220)');Capture "loading-$n"
    }
   }while($clock.Elapsed.TotalSeconds -lt 160)
   Write-Output ('Peak renderer growth {0:N0} MiB' -f ($peak/1MB))
   if(!(Field ready)){if($LoadLarge){throw "NO INTERACTIVE VIEW $status"};Write-Output "NO INTERACTIVE VIEW $status";continue}
   1..5 | ForEach-Object {Pump}
   if($ExpectRefs -ge 0){
    $text=(Field referenceLabel).Text
    if(!$text.StartsWith("$ExpectRefs/")){throw "Expected $ExpectRefs loaded Xrefs, got $text"}
    Write-Output "PASS $text"
   }
   Capture "native-$n"
   $box=Field layouts
   Write-Output ("Layouts "+($box.Items -join ', '))
   if($AllLayouts){
    $initial=$box.SelectedIndex
    for($i=0;$i -lt $box.Items.Count;$i++){
     $box.SelectedIndex=$i
     $deadline=[datetime]::UtcNow.AddSeconds(40)
     do{Pump}while((Field status).Text.StartsWith('Changing') -and [datetime]::UtcNow -lt $deadline)
     if(!(Field ready) -or (Field status).Text.StartsWith('Changing') -or $box.SelectedIndex -ne $i){throw "Layout $i did not load"}
     1..6|ForEach-Object {Pump}
     Write-Output "Tab $i $($box.SelectedItem) $((Field status).Text)"
     Capture "layout-$n-$i"
    }
    $box.SelectedIndex=$initial
    $deadline=[datetime]::UtcNow.AddSeconds(40)
    do{Pump}while((Field status).Text.StartsWith('Changing') -and [datetime]::UtcNow -lt $deadline)
   }
   if($Compare){
    $selector=Field engine
    if(!$selector.IsVisible){throw 'Engine selector unavailable'}
    Select-Engine 2
    Confirm-Cad $box.SelectedItem
    if(!$web.IsVisible -or !(Field cad).IsVisible -or [math]::Abs($web.ActualWidth-(Field cad).ActualWidth) -gt 2){throw 'Split layout failed'}
    Capture "compare-$n"
    if($Palette){
     if(!$box.IsVisible -or !(Field palette).IsVisible){throw 'Missing tabs or palette'}
     $ui=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$preview.ActualWidth,[int]$preview.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
     $ui.Render($preview)
     Save-Canvas $ui "ui-$n"
     foreach($index in @(0,1,3,4,2)){
      [void]$window.Dispatcher.BeginInvoke([Action]{(Field palette).SelectedIndex=$index})
      Pump
      Confirm-Cad $box.SelectedItem
      1..4|ForEach-Object {Pump}
      $expected=@('255,255,255','255,255,245','33,30,48','200,200,200','0,0,0')[$index]
      $values=Wait-AsyncOp $web.CoreWebView2.ExecuteScriptAsync('Array.from(document.querySelectorAll("canvas")).map(c=>{const g=c.getContext("webgl2");return g?[c.width,c.height,...Array.from(g.getParameter(g.COLOR_CLEAR_VALUE),v=>Math.round(v*255))]:null})')
      if(!$values.Contains(",$expected,255]")){throw "Unexpected WebGL clear color $values"}
      $px=New-Object byte[] 4
      (CadField image).Source.CopyPixels([Windows.Int32Rect]::new(0,0,1,1),$px,4,0)
      if(($px[2,1,0] -join ',') -ne $expected){throw 'Unexpected CADImport background'}
      Write-Output "PASS both backgrounds RGB $expected"
      Capture "ml-color-$index"
      Save-Canvas (CadField image).Source "cad-color-$index"
     }
    }
    if($box.Items.Count -gt 1){
      $previous=$box.SelectedIndex
      $available=@((CadField tabs).Items)
      $box.SelectedIndex=if($box.SelectedIndex -eq 0){1}else{0}
      if($available -notcontains $box.SelectedItem){
        $until=[DateTime]::UtcNow.AddSeconds(95)
        do{Pump}while(((CadField pending) -or (Field status).Text.StartsWith('Changing')) -and [DateTime]::UtcNow -lt $until)
        if((CadField image).Source -or !(CadField status).Text.Contains('Layout unavailable')){throw 'Mismatched layout shown'}
        Write-Output 'PASS unavailable layout has no stale image'
        $box.SelectedIndex=$previous
      }
      Confirm-Cad $box.SelectedItem
      if($Palette){Capture 'ml-after-tab';Save-Canvas (CadField image).Source 'cad-after-tab'}
    }
    Select-Engine 1
    if($web.IsVisible -or !(Field cad).IsVisible){throw 'CAD only failed'}
    if(!(CadField tabs).IsVisible -or $box.IsVisible){throw 'CAD layout strip missing or duplicated'}
    if($Palette -and (CadField tabs).Items.Count -gt 1){
      [void]$window.Dispatcher.BeginInvoke([Action]{(CadField tabs).SelectedIndex=1})
      Pump
      Confirm-Cad (CadField tabs).SelectedItem
    }
    Select-Engine 0
    if((CadField image).Source -or !$web.IsVisible){throw 'Return to MLightCAD failed'}
    Select-Engine 2
    Select-Engine 0
    if((CadField pending) -or (CadField image).Source){throw 'CAD cancellation failed'}
    Write-Output 'PASS compare, standalone, release and cancellation'
   }
   if($Controls){
    Click-PreviewTool fit
    if(((Field drawing).GetType().GetField('Bitmap',$flags).GetValue((Field drawing)))){Click-PreviewTool alternate;if(!(Field saved)){throw 'saved toggle'};Click-PreviewTool alternate;if(Field saved){throw 'return toggle'}}
    if($box.Items.Count -gt 1){
     $box.SelectedIndex=if($box.SelectedIndex -eq 0){$box.Items.Count-1}else{0}
     $deadline=[DateTime]::UtcNow.AddSeconds(20)
     do{Pump}while((Field status).Text.StartsWith('Changing') -and [DateTime]::UtcNow -lt $deadline)
     Write-Output "Layout selected $($box.SelectedItem) $((Field status).Text)"
     1..7|ForEach-Object {Pump};Capture "sheet-$n"
    }
   }
  }finally{$preview.Dispose();$window.Content=$null;Pump}
 }
}finally{$window.Close()}
