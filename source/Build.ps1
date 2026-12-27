$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x C# compiler is required.' }
$output = Join-Path (Split-Path $PSScriptRoot -Parent) 'Starship Troopers TC - CmdPause.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /main:CmdPause.Entry /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll "/out:$output" (Join-Path $PSScriptRoot 'Hotkeys.cs') (Join-Path $PSScriptRoot 'PatchSession.cs') (Join-Path $PSScriptRoot 'Launcher.cs') (Join-Path $PSScriptRoot 'Tests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Write-Output "Built $output"
