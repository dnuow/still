param([Parameter(Mandatory)][string]$Picture,[int]$Trials=3)
$ErrorActionPreference='Stop'
$photo=(Resolve-Path -LiteralPath $Picture).Path
$runtime = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
Push-Location "$PSScriptRoot\..\bin"
try {
    & "$runtime\csc.exe" /nologo /target:winexe /optimize+ /platform:x64 /out:Measure.exe "/r:$runtime\WPF\WindowsBase.dll" "/r:$runtime\WPF\PresentationFramework.dll" "/r:$runtime\WPF\PresentationCore.dll" /r:System.Xaml.dll ..\tests\Measure.cs
    if($LASTEXITCODE){throw 'Compile failed'}
    for($i=0;$i -lt $Trials;$i++){
        $run=Start-Process -FilePath "$PWD\Measure.exe" -ArgumentList ('"'+$photo+'"') -WorkingDirectory $PWD -WindowStyle Hidden -PassThru -Wait
        if($run.ExitCode){Get-Content measure.log -Tail 8;throw 'Measurement failed'}
        Get-Content measure.log -Tail 1
    }
} finally {Pop-Location}
