[CmdletBinding()]
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'Install .NET Framework 4.8 on 64-bit Windows.' }
Push-Location -LiteralPath $PSScriptRoot
try {
    $out = New-Item -ItemType Directory -Force -Path 'bin'
    $flags = @('/nologo','/target:winexe','/optimize+','/platform:x64','/win32icon:Still.ico',
        '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xaml.dll',
        "/r:$framework\WPF\WindowsBase.dll","/r:$framework\WPF\PresentationCore.dll",
        "/r:$framework\WPF\PresentationFramework.dll",'/resource:Frame.xaml,Frame.xaml',
        'Editor.cs','Viewer.cs','DesktopAccent.cs','Library.cs','Options.cs','Inspect.cs')
    & $csc /out:bin\Still.exe @flags
    if ($LASTEXITCODE) { throw 'Release build failed' }
    Write-Host "Built $out\Still.exe"
    if ($Test) {
        & $csc /define:TEST /out:bin\Still.Test.exe @flags tests\Verify.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        $run = Join-Path $out.FullName ('verify-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path "$run\sync-test" | Out-Null
        $p = Start-Process -FilePath "$out\Still.Test.exe" -ArgumentList '--verify' -WorkingDirectory $run -WindowStyle Hidden -PassThru -Wait
        if ($p.ExitCode -or !(Test-Path -LiteralPath "$run\OK")) {
            if (Test-Path "$run\verify-error.txt") {Get-Content "$run\verify-error.txt"}
            throw "Tests failed, see $run"
        }
        Write-Host "Verified viewer, editor and palette. Test renders are in $run"
    }
} finally { Pop-Location }