# Build and verify · 编译与校验 · 編譯與驗證

Run the following in PowerShell from this project folder. The release uses RimWorld 1.7.5041 and Roslyn from .NET SDK 5.0.102. Supply your own game references. The output goes to a fresh temporary folder.

在此目录打开 PowerShell，按提示输入游戏目录。编译结果保存在临时目录中。

在此資料夾開啟 PowerShell，依提示輸入遊戲資料夾路徑。編譯結果會存放在暫存資料夾。

```powershell
$ErrorActionPreference = "Stop"
$game = Read-Host 'RimWorld folder containing Assembly-CSharp.dll'
$compiler = Join-Path $env:ProgramFiles 'dotnet\sdk\5.0.102\Roslyn\bincore\csc.dll'
$refs = 'Assembly-CSharp,UnityStubs,Waylith.UnityCompat,Brutal.Core.Maths,System.Private.CoreLib,System.Runtime,System.Collections,System.Linq,netstandard,System.ObjectModel,System.Text.RegularExpressions,Waylith,Brutal.Core.Numerics,System.Runtime.Extensions,System.Collections.Concurrent,System.Private.Xml,System.Numerics.Vectors,System.Text.Encoding.Extensions,System.Formats.Tar,System.Threading.Tasks,System.Threading,System.Xml.ReaderWriter,System.IO.FileSystem,System.Text.Encoding'.Split(',') | ForEach-Object {"/r:$game\$_.dll"}
$harmony = Read-Host 'Full path to the 1.7 version of 0Harmony.dll'
$refs += "/r:$harmony"
[string[]]$files = Get-ChildItem -LiteralPath .\Source -Filter *.cs -File | Sort-Object Name | Select-Object -ExpandProperty FullName
$target = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $target | Out-Null
$output = Join-Path $target 'FeedingWorkTypeContinued.dll'
& dotnet $compiler /nologo /target:library /nostdlib+ /optimize+ /deterministic+ @refs "/out:$output" @files
if ($LASTEXITCODE) { throw 'Compilation failed' }
Get-FileHash -LiteralPath $output -Algorithm SHA256
```

Release DLL · `1.7/Assemblies/FeedingWorkTypeContinued.dll`

SHA-256 · `a7323fe7698759b1e628eaf0899d15e6be3a4d188ccac83c193d2665442732f0`

A different game build, reference set or compiler may produce a different hash.
