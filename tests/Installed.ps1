[CmdletBinding()]
param([string[]]$Pictures=@(),[string]$Exe=(Join-Path $env:LOCALAPPDATA 'Programs\Still\Still.exe'))
$ErrorActionPreference='Stop'
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$exe=(Resolve-Path -LiteralPath $Exe).Path
$dir=New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ("..\bin\installed-"+[guid]::NewGuid().ToString("N")))
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ "/out:$dir\Probe.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\Installed.cs"
if($LASTEXITCODE){throw 'Could not build verifier'}
foreach($photo in @('')+$Pictures){
    $a='"'+$exe+'"'
    if($photo){$a+=' "'+(Resolve-Path -LiteralPath $photo).Path+'"'}
    $p=Start-Process "$dir\Probe.exe" -ArgumentList $a -WorkingDirectory $dir -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode){Get-Content "$dir\installed.log" -Tail 8;throw 'Verification failed'}
    if($photo -and (Test-Path -LiteralPath $photo -PathType Container)){Get-Content "$dir\installed.log" -Tail 3}
    else{Get-Content "$dir\installed.log" -Tail 1}
}
