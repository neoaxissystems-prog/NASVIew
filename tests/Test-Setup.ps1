# SPDX-License-Identifier: GPL-3.0-only
param([switch]$AllTransitions,[string]$PreviousSetup)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
 $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
 $file = Join-Path ([IO.Path]::GetTempPath()) ('NagiView-Test-' + [guid]::NewGuid().ToString('N') + '.exe')
 & $compiler /nologo /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll,System.Drawing.dll "/out:$file" tests\SetupValidation.cs
 if ($LASTEXITCODE) { throw 'Compilation failed.' }
 if ($PreviousSetup) { & $file --upgrade (Resolve-Path -LiteralPath $PreviousSetup).Path } elseif ($AllTransitions) { & $file --transitions } else { & $file }
 if ($LASTEXITCODE) { throw 'Installer regression failed.' }
} finally {
 Pop-Location
 if ($file -and (Test-Path -LiteralPath $file)) { Remove-Item -LiteralPath $file }
}
