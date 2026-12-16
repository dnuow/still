[CmdletBinding()]
param([switch]$Test,[switch]$Stress,[string]$Picture,[int]$Trials=1)
$ErrorActionPreference='Stop'
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
Push-Location $PSScriptRoot
try {
    if($Test -or $Stress){
        $pattern=(Select-String -Path src\App.cs -Pattern 'const string Types="([^"]+)"').Matches[0].Groups[1].Value
        $extensions=$pattern.Replace('*','').Split(';')
        foreach($key in 'SupportedTypes','FileAssociations'){
            $registered=Select-String -Path Still.iss -Pattern ("\\$key" + '"; ValueType: string; ValueName: "([^"]+)"') |
                ForEach-Object { $_.Matches[0].Groups[1].Value }
            if(Compare-Object $extensions $registered){throw "Installer $key differs from Still's supported extensions"}
        }
    }
    $out=New-Item -ItemType Directory -Path bin -Force
    & "$fx\csc.exe" /nologo /target:exe /out:bin\Icon.exe /r:System.Drawing.dll tools\Icon.cs src\StripeIcon.cs
    if($LASTEXITCODE){throw 'Icon compile failed'}
    & .\bin\Icon.exe
    if($LASTEXITCODE){throw 'Icon generation failed'}
    Copy-Item vendor\libwebpdecoder.dll,vendor\libwebp-LICENSE.txt -Destination bin -Force
    if(Test-Path vendor\fonts){
        $fontOut=New-Item -ItemType Directory -Path bin\fonts -Force
        Copy-Item vendor\fonts\* -Destination $fontOut -Force
    }
    $flags=@('/nologo','/target:winexe','/platform:x64','/optimize+','/win32icon:Still.ico','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','src\*.cs')
    & "$fx\csc.exe" /out:bin\Still.exe @flags
    if($LASTEXITCODE){throw 'Release compile failed'}
    if($Test -or $Stress){
        & "$fx\csc.exe" /out:bin\Still.Check.exe /define:TEST @flags tests\Check.cs
        if($LASTEXITCODE){throw 'Test compile failed'}
        for($n=0;$n -lt $Trials;$n++){
            $run=Join-Path $out.FullName ('verify-'+[guid]::NewGuid().ToString('N'))
            New-Item -Type Directory -Path $run|Out-Null
            $arg='--check'
            if($Stress){$arg+=' --stress'}
            if($Picture){$arg+=' "'+(Resolve-Path -LiteralPath $Picture).Path+'"'}
            $p=Start-Process -FilePath "$out\Still.Check.exe" -ArgumentList $arg -WindowStyle Hidden -WorkingDirectory $run -PassThru -Wait
            Write-Host $run
            if(Test-Path "$run\log"){Get-Content "$run\log"}
            if($p.ExitCode -or !(Test-Path "$run\OK")){throw 'Test failed'}
        }
    }
} finally { Pop-Location }
