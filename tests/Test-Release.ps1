# SPDX-License-Identifier: GPL-3.0-only
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
 $build=[Reflection.AssemblyName]::GetAssemblyName("$PWD\NASVIew.exe").Version
 $version=$build.ToString(3)
 if(([xml](Get-Content src/Viewer.manifest -Raw)).assembly.assemblyIdentity.version -ne $build.ToString()){throw 'Manifest version mismatch'}
 foreach($name in 'NASVIew','NASVIew-Setup'){
  $info=[Diagnostics.FileVersionInfo]::GetVersionInfo("$PWD\$name.exe")
  if($info.ProductVersion -ne "$version Open Beta 1" -or $info.FileVersion -ne $build.ToString()){throw "$name version mismatch"}
 }
 foreach($language in 'ja','en'){
  $suffix=if($language -eq 'ja'){'.md'}else{'.en.md'}
  if(!(Get-Content "PRIVACY$suffix" -Raw -Encoding UTF8).Contains($version)){throw 'Privacy version mismatch'}
  if(!(Get-Content "docs/beta$suffix" -Raw -Encoding UTF8).Contains($version)){throw 'Test guide version mismatch'}
  foreach($kind in 'bug','idea'){
   $body=Get-Content ".github/ISSUE_TEMPLATE/$kind-$language.md" -Raw -Encoding UTF8
   if($body -notmatch '(?s)^---\r?\nname: "[^"]+"\r?\nabout: "[^"]+"\r?\n---' -or !$body.Contains('neoaxis.systems@gmail.com')){throw "Invalid $kind template"}
  }
  foreach($doc in "README$suffix","docs/beta$suffix"){
   $file=Get-Item -LiteralPath $doc
   $text=Get-Content $doc -Raw -Encoding UTF8
   if(!$text.Contains('https://github.com/neoaxissystems-prog/NASVIew/issues/new/choose')){throw "Missing feedback link $doc"}
   foreach($link in [regex]::Matches($text,'\]\(([^)#]+)(?:#[^)]*)?\)')){
    $target=$link.Groups[1].Value
    if($target -notmatch '^(https?://|mailto:)' -and !(Test-Path -LiteralPath (Join-Path $file.DirectoryName $target))){throw "Broken link $doc $target"}
   }
  }
 }
 Write-Output "PASS $version metadata, support links and templates"
} finally {Pop-Location}
