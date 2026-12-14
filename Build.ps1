$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$flags=@('/nologo','/target:winexe','/optimize+','/platform:x64','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xaml.dll',"/r:$framework\WPF\WindowsBase.dll","/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\PresentationFramework.dll",'/resource:Frame.xaml,Frame.xaml','Editor.cs','Viewer.cs')
& "$framework\csc.exe" /out:Still.exe /win32icon:Still.ico @flags
if($LASTEXITCODE){throw 'release compile failed'}
