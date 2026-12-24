# Build and verify · 编译与校验 · 編譯與驗證

Version 1.0.0 was built on Windows against RimWorld 1.7.5041 rev1065 and the 1.7 assembly from Harmony 3.0.5.0. The build uses the Roslyn compiler from .NET SDK 5.0.102, with references from your game installation.

The [ZIP](Downloads/AvoidMechanoidSensors_1.0.0.zip?raw=1) contains the compiled DLL and the same [source](Source/) as this folder. The game's assemblies and Harmony must be supplied separately.

## Check the download and rebuild

In PowerShell 7, start from this project folder. Enter the RimWorld installation directory and the path to Harmony’s `1.7/Assemblies/0Harmony.dll` when prompted. The check rebuilds in a fresh temporary folder and compares both DLLs against [Release.sha256](Release.sha256).

在本项目目录打开 PowerShell 7。按提示输入游戏目录和 Harmony 的 DLL 路径。脚本会在临时目录中重新编译并核对校验值。

在本專案資料夾開啟 PowerShell 7。依提示輸入遊戲資料夾和 Harmony 的 DLL 路徑。指令會在暫存資料夾中重新編譯並核對雜湊值。

```powershell
$ErrorActionPreference = 'Stop'
$game = Read-Host 'RimWorld folder'
$harmony = Read-Host 'Path to 1.7/Assemblies/0Harmony.dll'
$hashes = Get-Content -LiteralPath 'Release.sha256'
$zip = 'Downloads/AvoidMechanoidSensors_1.0.0.zip'
if ((Get-FileHash -LiteralPath $zip).Hash -ne ($hashes[0] -split ' ')[0]) { throw 'ZIP hash mismatch' }
$work = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $zip -DestinationPath $work
$mod = Join-Path $work 'AvoidMechanoidSensors'
$dll = Join-Path $mod 'Assemblies/AvoidMechanoidSensorsContinued.dll'
$expected = ($hashes[1] -split ' ')[0]
if ((Get-FileHash -LiteralPath $dll).Hash -ne $expected) { throw 'Packaged DLL hash mismatch' }
Copy-Item -Path 'Source/*.cs' -Destination "$mod/Source"
$build = Get-Content -LiteralPath 'Source/Build.txt' -Raw
$build.Substring($build.IndexOf('param(')) | Set-Content -LiteralPath "$mod/Source/Build.ps1" -Encoding utf8
& "$mod/Source/Build.ps1" -Game $game -Harmony $harmony
if ((Get-FileHash -LiteralPath $dll).Hash -ne $expected) { throw 'Rebuilt DLL hash mismatch' }
Write-Output 'ZIP, packaged DLL and rebuilt DLL verified.'
```

## Test scope

RimWorld’s synchronous path solver on a 29 × 23 test map took a detour around an active sensor. Drafted pawns used the direct route when the option was enabled. The solver still found a route when a narrow corridor forced the pawn through the sensor zone. These checks used in-memory maps and did not exercise live colony play or the asynchronous scheduler.
