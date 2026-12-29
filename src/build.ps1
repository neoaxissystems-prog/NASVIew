param([switch]$SetupOnly)
$ErrorActionPreference='Stop'
$generated = Join-Path ([System.IO.Path]::GetTempPath()) ("NASVIew-Payload-" + [guid]::NewGuid().ToString("N") + ".cs")
Push-Location $PSScriptRoot
try {
$f="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
if(!$SetupOnly){
& "$f\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:NASVIew.ico /resource:..\LICENSE.ja.txt,LicenseJa /resource:..\LICENSE.en.txt,LicenseEn /r:System.Drawing.dll,System.Windows.Forms.dll /codepage:65001 /lib:"$f\WPF" /lib:"$env:windir\System32\WinMetadata" /r:System.Runtime.WindowsRuntime.dll,Windows.Data.winmd,Windows.Foundation.winmd,Windows.Graphics.winmd,Windows.Storage.winmd,Windows.UI.winmd,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,System.IO.dll,System.Threading.Tasks.dll /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll /out:..\NASVIew.exe /win32manifest:Viewer.manifest /resource:NASVIew.ico,NASIcon Viewer.cs Discover.cs Documents.cs Sequence.cs PdfWorker.cs Stability.cs Ease.cs Nested.cs Batch.cs Manage.cs Formats.cs Reading.cs Comfort.cs Speed.cs Extensions.cs ExtraArchives.cs Product.cs Monitors.cs Theme.cs ArchiveIndex.cs ViewTools.cs DisplayEditor.cs Toolbar.cs Storage.cs Profile.cs Groups.cs Inputs.cs Navigation.cs Lang.cs SwitchLanguage.cs Release.cs Feedback.cs NativeSafety.cs Limits.cs Privacy.cs Features.cs Delete.cs Favorites.cs Hybrid.cs Edges.cs Playback.cs Thumbnails.cs Commands.cs
if($LASTEXITCODE){throw 'Build failed'}
}
$payloadHash=(Get-FileHash -LiteralPath ..\NASVIew.exe -Algorithm SHA256).Hash
$payloadClass='internal static class Payload { internal const string Sha256="'+$payloadHash+'"; }'
[System.IO.File]::WriteAllText($generated,$payloadClass)
& "$f\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:NASVIew.ico /resource:..\LICENSE.ja.txt,LicenseJa /resource:..\LICENSE.en.txt,LicenseEn /r:System.Windows.Forms.dll,System.Drawing.dll /resource:NASVIew.ico,NASIcon /resource:..\NASVIew.exe,Viewer /out:..\NASVIew-Setup.exe "$generated" Setup.cs Product.cs Deployment.cs Storage.cs Lang.cs Integration.cs NativeSafety.cs
if($LASTEXITCODE){throw 'Setup build failed'}

} finally {
 Pop-Location
 if (Test-Path -LiteralPath $generated) { Remove-Item -LiteralPath $generated }
}


