# SPDX-License-Identifier: GPL-3.0-or-later
# Run in Windows PowerShell -STA with the path to a trusted local drawing.
param(
    [Parameter(Mandatory=$true)][string]$Drawing,
    [string]$Package,
    [switch]$CheckGitHub
)
$ErrorActionPreference='Stop'
if(!$Package){$Package=Join-Path $PSScriptRoot '..\dist\QuickLook.Plugin.DWGQL_v0.7.3.qlplugin'}
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Web.Extensions,System.IO.Compression.FileSystem
$out=[IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'out')).FullName
$qa=Join-Path $out ('workspace-'+[guid]::NewGuid().ToString('N'))
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $Package).Path,$qa)
$env:WEBVIEW2_USER_DATA_FOLDER=Join-Path $qa 'profile'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path (Join-Path $PSScriptRoot '..\lib\QuickLook.Common.dll')).Path)
foreach($dll in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','QuickLook.Plugin.DWGQL.dll')) {
    $asm=[Reflection.Assembly]::LoadFrom((Join-Path $qa $dll))
}
$type=$asm.GetType('QuickLook.Plugin.DWGQL.DwgPreview',$true)
function Get-PreviewField([string]$name) {
    $type.GetField($name,[Reflection.BindingFlags]'NonPublic,Instance').GetValue($preview)
}
function Invoke-PreviewPump {
    $frame=New-Object Windows.Threading.DispatcherFrame
    $tick=New-Object Windows.Threading.DispatcherTimer
    $tick.Interval=[TimeSpan]::FromMilliseconds(45)
    $tick.Add_Tick({$tick.Stop();$frame.Continue=$false})
    $tick.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
}
function Wait-Preview([scriptblock]$test,[string]$label,[int]$timeout=10) {
    $until=[DateTime]::UtcNow.AddSeconds($timeout)
    do {
        Invoke-PreviewPump
        if(& $test){return}
    }while([DateTime]::UtcNow -lt $until)
    throw "$label timed out. $((Get-PreviewField status).Text)"
}
function Wait-PreviewTask($task) {
    Wait-Preview {$task.IsCompleted} 'WebView operation'
    $task.GetAwaiter().GetResult()
}
function Invoke-PreviewJs([string]$script) {
    (Wait-PreviewTask $web.CoreWebView2.ExecuteScriptAsync($script)) | ConvertFrom-Json
}
function Invoke-PreviewClick([string]$name) {
    $button=Get-PreviewField $name
    if(!$button.IsEnabled -or !$button.IsVisible){throw "$name is inaccessible"}
    [void]$window.Dispatcher.BeginInvoke([Action]{
        $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    })
    Invoke-PreviewPump
}
function Save-PreviewCapture([string]$name) {
    $stream=[IO.File]::Create((Join-Path $out "$name-check.png"))
    try {
        [void](Wait-PreviewTask $web.CoreWebView2.CapturePreviewAsync([Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat]::Png,$stream))
    }finally{$stream.Dispose()}
}
$path=(Resolve-Path -LiteralPath $Drawing).Path
$preview=[Activator]::CreateInstance($type,@($path.PSObject.BaseObject))
$window=New-Object Windows.Window
$window.Width=1150;$window.Height=790;$window.Left=-5000;$window.Top=0
$window.ShowInTaskbar=$false;$window.ShowActivated=$false;$window.Content=$preview
try {
    $window.Show()
    Wait-Preview {(Get-PreviewField ready)} 'Initial render' 70
    $web=Get-PreviewField web
    1..5 | ForEach-Object {Invoke-PreviewPump}
    $checks=$asm.GetType('QuickLook.Plugin.DWGQL.ReleaseCheck',$true)
    $flags=[Reflection.BindingFlags]'Static,NonPublic'
    $parse=$checks.GetMethod('Parse',$flags)
    $latest=$checks.GetMethod('Latest',$flags)
    $lookup=$latest.Invoke($null,@())
    Wait-Preview {$lookup.IsCompleted} 'Release lookup' 12
    if($CheckGitHub){
        if(!$lookup.Result){throw "No stable release metadata from GitHub. $((Get-PreviewField releaseButton).ToolTip)"}
        if(![object]::ReferenceEquals($lookup,$latest.Invoke($null,@()))){throw 'Automatic checks did not share a cached result'}
        Invoke-PreviewClick versionButton
        Wait-Preview {(Get-PreviewField versionButton).IsEnabled} 'Manual refresh' 20
        $fresh=$latest.Invoke($null,@())
        if([object]::ReferenceEquals($lookup,$fresh) -or !$fresh.IsCompleted -or !$fresh.Result){throw 'Manual check did not refresh the shared result'}
        $expected=if($fresh.Result -lt [version]$asm.GetName().Version.ToString(3)){'Local build is newer'}elseif($fresh.Result -eq [version]$asm.GetName().Version.ToString(3)){'Up to date'}else{''}
        if((Get-PreviewField checkResult).Text -ne $expected){throw 'Wrong manual check feedback'}
        Write-Output "PASS GitHub metadata v$($lookup.Result), version click fetched v$($fresh.Result), next preview reuses the new result"
    }
    Invoke-PreviewPump
    $show=$type.GetMethod('ShowRelease',[Reflection.BindingFlags]'Instance,NonPublic')
    $installed=$asm.GetName().Version.ToString(3)
    $label=Get-PreviewField releaseText
    $btn=Get-PreviewField releaseButton
    if((Get-PreviewField installedVersion).Text -ne "v$installed"){throw 'Installed version label incorrect'}
    foreach($bad in @('{"tag_name":"v9.0.0","draft":true,"prerelease":false}','{"tag_name":"v9.0.0","draft":false,"prerelease":true}','{"tag_name":"v9.0.0-rc.1","draft":false,"prerelease":false}','{"tag_name":"v2.0.0"}','invalid')){
        if($null -ne $parse.Invoke($null,@($bad))){throw 'Invalid or unpublished release accepted'}
    }
    $future='v'+([version]$installed).Major+'.'+(([version]$installed).Minor+10)+'.0'
    foreach($tag in @("v$installed",'v0.1.0','v0.10.0',$future)){
        $candidate=$parse.Invoke($null,@(('{"tag_name":"'+$tag+'","draft":false,"prerelease":false}')))
        if(!$candidate){throw "Release parsing failed for $tag"}
        [void]$show.Invoke($preview,@($candidate))
        Invoke-PreviewPump
        $want=if($candidate -gt [version]$installed){'Plugin update available'}else{'GitHub'}
        if($candidate -lt [version]$installed -and $btn.ToolTip.Contains($tag)){throw 'Stale version displayed'}
        if($label.Text -ne $want -or !$btn.IsVisible -or !$label.IsVisible){throw "Incorrect button for $tag"}
    }
    $display=$type.GetMethod('DisplayRelease',[Reflection.BindingFlags]'Instance,NonPublic')
    foreach($case in @(@($null,'Check failed'),@([version]'0.1.0','Local build is newer'),@([version]$installed,'Up to date'),@($candidate,''))){
        [void]$display.Invoke($preview,@($case[0],$true))
        Invoke-PreviewPump
        if((Get-PreviewField checkResult).Text -ne $case[1] -or !(Get-PreviewField versionButton).IsEnabled){throw "Manual result incorrect for $($case[1])"}
    }
    [void]$show.Invoke($preview,@($null))
    if($label.Text -ne 'GitHub' -or $btn.ToolTip -match 'No newer'){throw 'Offline state incorrect'}
    Write-Output "PASS installed v$installed, stale, equal, newer, malformed, draft, prerelease and offline states"
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$preview.ActualWidth,[int]$preview.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($preview)
    $stream=[IO.File]::Create((Join-Path $out 'ribbon-check.png'))
    try {
        $encoder=New-Object Windows.Media.Imaging.PngBitmapEncoder
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
        $encoder.Save($stream)
    }finally{$stream.Dispose()}
    foreach($tab in 1,2,3,0){
        (Get-PreviewField sections).SelectedIndex=$tab
        Invoke-PreviewPump
        if(!(Get-PreviewField ribbon).IsVisible){throw "Missing ribbon $tab"}
    }
    Invoke-PreviewClick minimize
    Wait-Preview {!(Get-PreviewField ribbon).IsVisible} 'Minimize ribbon'
    Invoke-PreviewClick minimize
    Wait-Preview {(Get-PreviewField ribbon).IsVisible} 'Expand ribbon'
    Invoke-PreviewClick gridSwitch
    Wait-Preview {(Get-PreviewField gridSwitch).Tag} 'Grid'
    if(!(Invoke-PreviewJs 'document.getElementById("draftGrid").width>0')){throw 'Grid did not paint'}
    Save-PreviewCapture grid
    Invoke-PreviewClick gridSwitch
    Invoke-PreviewClick commandKey
    Wait-Preview {!(Get-PreviewField commandKey).Tag} 'Hide command line'
    Invoke-PreviewClick commandKey
    Wait-Preview {(Get-PreviewField commandKey).Tag} 'Show command line'
    foreach($cmd in 'ZI','ZP','LA'){
        [void](Invoke-PreviewJs ("(()=>{const i=document.getElementById('cmdInput'); i.value='$cmd'; i.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}));return true})()"))
        1..3|ForEach-Object {Invoke-PreviewPump}
    }
    Wait-Preview {(Get-PreviewField layers).Tag} 'Layer alias'
    Invoke-PreviewClick layers
    Wait-Preview {!((Get-PreviewField layers).Tag)} 'Close command'
    Write-Output 'PASS tabs, minimize, grid, command line, zoom and layer alias'
    Invoke-PreviewClick layers
    Wait-Preview {(Get-PreviewField layers).Tag} 'Layer panel'
    $count=Invoke-PreviewJs 'document.querySelectorAll("#list button[aria-pressed]").length'
    if($count -lt 1){throw 'No layers'}
    Save-PreviewCapture layers
    $check=Invoke-PreviewJs @'
(()=>{
 const state=()=>Array.from(document.querySelectorAll('#list button[aria-pressed]'),b=>b.getAttribute('aria-pressed'));
 // Restore includes white masks deliberately hidden at first preview.
 document.getElementById('restore').click();
 const before=state(),index=before.indexOf('true');
 if(index<0)return false;
 document.querySelectorAll('#list button[aria-pressed]')[index].click();
 const hidden=state()[index]==='false';
 document.getElementById('restore').click();
 return hidden && JSON.stringify(before)===JSON.stringify(state());
})()
'@
    if(!$check){throw 'Hide or restore failed'}
    Write-Output "PASS layer panel, $count layers, visibility toggle and restore"
    Invoke-PreviewClick measure
    Wait-Preview {(Get-PreviewField measure).Tag} 'Distance mode'
    Wait-Preview {(Invoke-PreviewJs 'document.querySelector("#snapToggle").getAttribute("aria-pressed")') -eq 'true'} 'Snap enabled'
    [void](Invoke-PreviewJs 'document.querySelector("#picker").dispatchEvent(new KeyboardEvent("keydown",{key:"F3",code:"F3",bubbles:true}))')
    Wait-Preview {(Invoke-PreviewJs 'document.querySelector("#snapToggle").getAttribute("aria-pressed")') -eq 'false'} 'F3 disables snapping'
    [void](Invoke-PreviewJs 'document.querySelector("#snapToggle").click()')
    Wait-Preview {(Invoke-PreviewJs 'document.querySelector("#snapToggle").getAttribute("aria-pressed")') -eq 'true'} 'Re-enable snapping'
    Write-Output 'PASS Object Snap defaults, F3 and HUD toggle'
    [void](Invoke-PreviewJs '(()=>{for(const x of [260,510])document.getElementById("picker").dispatchEvent(new PointerEvent("pointerdown",{clientX:x,clientY:230,button:0}));return true})()')
    Wait-Preview {(Invoke-PreviewJs 'document.getElementById("distance").textContent') -match '[1-9][0-9.]* du'} 'Distance readout'
    $distance=Invoke-PreviewJs 'document.getElementById("distance").textContent'
    Write-Output "PASS $distance"
    Save-PreviewCapture distance
    Invoke-PreviewClick measure
    $before=[bool](Get-PreviewField weight).Tag
    Invoke-PreviewClick weight
    Wait-Preview {([bool](Get-PreviewField weight).Tag) -ne $before} 'Lineweight change'
    Invoke-PreviewClick weight
    Wait-Preview {([bool](Get-PreviewField weight).Tag) -eq $before} 'Lineweight restore'
    Write-Output 'PASS lineweight toggle and restore'
    1..6 | ForEach-Object {Invoke-PreviewPump}
    Save-PreviewCapture beforePan
    foreach($name in 'pan','windowZoom'){
        Invoke-PreviewClick $name
        Wait-Preview {(Get-PreviewField $name).Tag} $name
        $gesture=Invoke-PreviewJs @'
(()=>{
 const n=document.getElementById('navigation');
 const send=(type,x,y)=>n.dispatchEvent(new PointerEvent(type,{clientX:x,clientY:y,button:0,bubbles:true}));
 send('pointerdown',300,175);
 send('pointermove',550,370);
 send('pointerup',550,370);
 return n.style.cursor;
})()
'@
        if($name -eq 'pan'){Invoke-PreviewClick pan}
        Wait-Preview {!((Get-PreviewField $name).Tag)} "Exit $name"
        1..8 | ForEach-Object {Invoke-PreviewPump}
        Save-PreviewCapture $name
        Write-Output "PASS $name $gesture"
    }
    Invoke-PreviewClick focus
    Wait-Preview {!(Get-PreviewField ribbon).IsVisible} 'Clean screen'
    Invoke-PreviewClick focus
    Wait-Preview {(Get-PreviewField ribbon).IsVisible} 'Restore ribbon'
    Write-Output 'PASS clean screen and restore'
}finally{
    $preview.Dispose()
    $window.Close()
}
