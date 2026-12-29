# SPDX-License-Identifier: GPL-3.0-only
param([Parameter(Mandatory)][string]$Baseline,[ValidateRange(1,50)][int]$Pairs=4)
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ("NASVIew-measure-"+[guid]::NewGuid().ToString('N'))
$images=New-Item -ItemType Directory -Path "$root/images" -Force
$f="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /platform:x64 /lib:"$f\WPF" /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll "/out:$root\Probe.exe" "$PSScriptRoot\Measure.cs"
if($LASTEXITCODE){throw 'Probe compilation failed'}
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression.FileSystem
$bitmap=New-Object Drawing.Bitmap(1920,1080)
$g=[Drawing.Graphics]::FromImage($bitmap)
$r=New-Object Random(37)
foreach($i in 0..30){
 for($j=0;$j -lt 500;$j++){
  $brush=New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb($r.Next(16777216) -bor -16777216))
  $g.FillRectangle($brush,$r.Next(1920),$r.Next(1080),90,90)
  $brush.Dispose()
 }
 $bitmap.Save((Join-Path $images.FullName ("{0:D3}.jpg" -f $i)),[Drawing.Imaging.ImageFormat]::Jpeg)
}
$g.Dispose();$bitmap.Dispose()
[IO.Compression.ZipFile]::CreateFromDirectory($images.FullName,"$root\pages.zip")
$paths=@{base=$Baseline;candidate="$PSScriptRoot\..\NASVIew.exe"}
Write-Output $root
'format,round,version,page,us,bytes' | Set-Content "$root\results.csv"
foreach($format in 'images','pages.zip'){
 for($i=0;$i -le $Pairs;$i++){
  $order=if($i%2){'base','candidate'}else{'candidate','base'}
  foreach($name in $order){
   $d=New-Item -ItemType Directory -Path "$root\$format-$i-$name"
   Copy-Item $paths[$name] "$d\NASVIew.exe"
   Copy-Item "$root\Probe.exe" $d.FullName
   New-Item "$d\NASVIew.portable" -ItemType File | Out-Null
   $lines=& "$d\Probe.exe" "$root\$format"
   if($LASTEXITCODE -or $lines.Count -ne 31){throw "Measurement failed $format $name"}
   $lines | ForEach-Object {"$format,$i,$name,$_"} | Add-Content "$root\results.csv"
  }
 }
}
