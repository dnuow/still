$ErrorActionPreference="Stop"
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $dir=New-Item -ItemType Directory ("bin/regression-"+[guid]::NewGuid().ToString("N"))
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /define:TEST /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /out:bin\Regression.exe src\*.cs tests\Regression.cs
    if($LASTEXITCODE){throw "Compile failed"}
    $p=Start-Process .\bin\Regression.exe -WindowStyle Hidden -WorkingDirectory $dir.FullName -PassThru -Wait
    if($p.ExitCode){throw (Get-Content "$dir/failure.txt" -Raw)}
    $dir.FullName
}finally{Pop-Location}
