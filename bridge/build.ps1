$ErrorActionPreference='Stop'
$net=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$out=[IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot '..\bin\Release\net48')).FullName
& "$net\csc.exe" /nologo /target:exe /platform:anycpu /optimize+ "/out:$out\DwgqlCadHost.exe" "/lib:$net\WPF" /reference:WindowsFormsIntegration.dll,PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,Microsoft.CSharp.dll "$PSScriptRoot\Program.cs"
if($LASTEXITCODE){throw 'CADImport helper build failed'}

