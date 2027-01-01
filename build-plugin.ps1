param([switch]$SkipBuild)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if (!$SkipBuild) {
 if(!(Test-Path -LiteralPath 'lib\QuickLook.Common.dll')){
  $url='https://raw.githubusercontent.com/Mostafa214/QuickLook.Plugin.StepViewer/8d2d8ec712b440dced15093644919a9468348960/lib/QuickLook.Common.dll'
  $reference=Join-Path $PSScriptRoot ('lib\'+[guid]::NewGuid().ToString('N')+'.tmp')
  Invoke-WebRequest -Uri $url -OutFile $reference
  if((Get-FileHash -LiteralPath $reference).Hash -ne 'A1971635913F89968E9B5A55EB05CA28B06881CAEFBDA9E3A0EEE8B33C979576'){
   throw 'Unexpected QuickLook.Common build reference. Check lib/README.md.'
  }
  Move-Item -LiteralPath $reference -Destination 'lib\QuickLook.Common.dll'
 }
 if((Get-FileHash -LiteralPath 'lib\QuickLook.Common.dll').Hash -ne 'A1971635913F89968E9B5A55EB05CA28B06881CAEFBDA9E3A0EEE8B33C979576'){
  throw 'Unexpected local build reference. See lib/README.md.'
 }
 if(!(Test-Path node_modules\esbuild)){ npm.cmd ci --ignore-scripts --no-audit --no-fund; if($LASTEXITCODE){throw 'npm ci failed'} }
 node build-web.cjs
 if($LASTEXITCODE){throw 'Asset build failed'}
 dotnet build QuickLook.Plugin.DWGQL.csproj -c Release -p:UseSharedCompilation=false -m:1
 if($LASTEXITCODE){throw 'Build failed'}
}
& "$PSScriptRoot\bridge\build.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$bin=(Resolve-Path bin\Release\net48).Path
$meta=([xml](Get-Content QuickLook.Plugin.Metadata.config -Raw)).Metadata
$plugin=$meta.Namespace
$version=$meta.Version
$dir=[IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'dist')).FullName
$target=Join-Path $dir ("${plugin}_v${version}.qlplugin")
$tmp=Join-Path $dir ([guid]::NewGuid().ToString('N')+'.tmp')
$archive=[IO.Compression.ZipFile]::Open($tmp,'Create')
try{
 foreach($name in @("$plugin.dll","DwgqlCadHost.exe","Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.Wpf.dll","QuickLook.Plugin.Metadata.config","Assets","runtimes","LICENSES","LICENSE")){
  $files=Get-ChildItem -LiteralPath (Join-Path $bin $name) -Recurse -File
  foreach($f in $files){
   $path=$f.FullName.Substring($bin.Length+1).Replace('\','/')
   [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$f.FullName,$path)
  }
 }
}finally{$archive.Dispose()}
$archive=[IO.Compression.ZipFile]::OpenRead($tmp)
try{
 foreach($n in @("$plugin.dll","DwgqlCadHost.exe",'Assets/viewer.html','Assets/viewer.js','Assets/fonts.json','Assets/libredwg-web.wasm','Assets/libredwg-parser-worker.js','Assets/memory-worker.js','Assets/mtext-renderer-worker.js','LICENSES/NOTICE.txt','runtimes/win-x64/native/WebView2Loader.dll','runtimes/win-x86/native/WebView2Loader.dll','runtimes/win-arm64/native/WebView2Loader.dll')){
  if(!$archive.GetEntry($n).Length){throw "Missing $n"}
 }
 $r=[IO.StreamReader]::new($archive.GetEntry('QuickLook.Plugin.Metadata.config').Open())
 try{$check=([xml]$r.ReadToEnd()).Metadata}finally{$r.Dispose()}
 if($check.Namespace -ne $plugin -or $check.Version -ne $version){throw 'Invalid metadata'}
 $asm=[Reflection.AssemblyName]::GetAssemblyName("$bin\$plugin.dll")
 # QuickLook can redirect System.Net.Http to an unavailable runtime assembly.
 $reflection=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$bin\$plugin.dll"))
 if($reflection.GetReferencedAssemblies().Name -contains 'System.Net.Http'){throw 'Incompatible QuickLook HTTP dependency'}
 if($asm.Name -ne $plugin -or $asm.Version.ToString(3) -ne $version){throw 'DLL version mismatch'}
 if([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$bin\$plugin.dll")) -match '(?i)[a-z]:\\Users\\'){throw 'Build contains a local profile path'}
 if($archive.Entries.FullName -match 'CADImport.*\.dll$|\.(dwg|png|pdb|ttf|shx)$'){throw 'Unexpected private file'}
}finally{$archive.Dispose()}
[IO.File]::Copy($tmp,$target,$true)
[IO.File]::Delete($tmp)
Get-Item -LiteralPath $target | Select-Object FullName,Length
