param([switch]$FullScreenTest)
$ErrorActionPreference='Stop'
$dir=Join-Path ([IO.Path]::GetTempPath()) ('NASVIew-Test-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$exe=Join-Path $dir 'NASVIew.exe'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\NASVIew.exe') -Destination $exe
Set-Content -LiteralPath (Join-Path $dir 'NASVIew.portable') -Value 'test'
$f="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$test=Join-Path $dir 'ViewerValidation.exe'
& "$f\csc.exe" /nologo /platform:x64 /codepage:65001 /lib:"$f\WPF" /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll "/r:$exe" "/out:$test" (Join-Path $PSScriptRoot 'ViewerValidation.cs')
if($LASTEXITCODE){throw 'Test build failed'}
$original=$env:SHOW24
try {
 $env:SHOW24=if($FullScreenTest){'1'}else{'0'}
 & $test
 if($LASTEXITCODE){throw 'Viewer checks failed'}
}finally{
 $env:SHOW24=$original
 Write-Output $dir
}
