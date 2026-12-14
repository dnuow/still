param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$sky=[Drawing.Image]::FromFile((Resolve-Path -LiteralPath $Source).Path)
try{
    $width=[Math]::Min(1920,$sky.Width)
    $height=[int][Math]::Round($sky.Height*$width/$sky.Width)
    $bitmap=[Drawing.Bitmap]::new($width,$height)
    $painter=[Drawing.Graphics]::FromImage($bitmap)
    try{
        $painter.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $painter.DrawImage($sky,0,0,$width,$height)
        $bitmap.Save((Join-Path $PSScriptRoot '..\bin\Still-sky.jpg'),[Drawing.Imaging.ImageFormat]::Jpeg)
    }finally{$painter.Dispose();$bitmap.Dispose()}
}finally{$sky.Dispose()}
