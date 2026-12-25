$ErrorActionPreference='Stop'
$f="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out=Join-Path ([IO.Path]::GetTempPath()) ('NASVIew-Speed-'+[guid]::NewGuid().ToString('N')+'.exe')
& "$f\csc.exe" /nologo /platform:x64 /codepage:65001 /lib:"$f\WPF" /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll "/out:$out" (Join-Path $PSScriptRoot 'SpeedValidation.cs')
if($LASTEXITCODE){throw 'Speed tests failed to compile'}
& $out (Join-Path $PSScriptRoot '..\NASVIew.exe')
if($LASTEXITCODE){throw 'Speed tests failed'}
