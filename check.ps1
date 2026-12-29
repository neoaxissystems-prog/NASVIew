$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$viewer=[IO.File]::ReadAllBytes("$PWD\NASVIew.exe")
foreach($name in 'NASVIew','NASVIew-Setup'){
 $a=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$PWD\$name.exe"))
 if($a.GetManifestResourceNames() -match '^(Exe7|Dll7)$'){throw 'Unexpected archive helper'}
 foreach($lang in 'Ja','En'){
  $reader=New-Object IO.StreamReader($a.GetManifestResourceStream("License$lang"))
  $terms=$reader.ReadToEnd()
  if(!$terms.Contains('GPL-3.0-only') -or !$terms.Contains('END OF TERMS AND CONDITIONS')){throw 'Missing license'}
 }
}
$hash=[Security.Cryptography.SHA256]::Create()
if([BitConverter]::ToString($hash.ComputeHash($viewer)) -ne [BitConverter]::ToString($hash.ComputeHash($a.GetManifestResourceStream('Viewer')))){throw 'Incorrect installer payload'}
Write-Output 'GPL resources and installer payload OK'
& .\tests\Test-Release.ps1
& .\tests\Test-Speed.ps1
& .\tests\Test-Viewer.ps1
& .\tests\Test-Setup.ps1
} finally {Pop-Location}
