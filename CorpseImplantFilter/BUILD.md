# Build and verify · 编译与校验 · 編譯與驗證

Run the following in PowerShell from this project folder. The release uses RimWorld 1.7.5041 and Roslyn from .NET SDK 5.0.102. Supply your own game references. The output goes to a fresh temporary folder.

在此目录打开 PowerShell，按提示输入游戏目录。编译结果保存在临时目录中。

在此資料夾開啟 PowerShell，依提示輸入遊戲資料夾路徑。編譯結果會存放在暫存資料夾。

```powershell
$ErrorActionPreference = "Stop"
$game = Read-Host 'RimWorld folder containing Assembly-CSharp.dll'
$compiler = Join-Path $env:ProgramFiles 'dotnet\sdk\5.0.102\Roslyn\bincore\csc.dll'
$refs = 'Assembly-CSharp,System.Private.CoreLib,System.Runtime,System.Collections,netstandard,UnityStubs,Waylith.UnityCompat,Brutal.Core.Maths,Brutal.Core.Numerics,Waylith'.Split(',') | ForEach-Object {"/r:$game\$_.dll"}
[string[]]$files = Get-ChildItem -LiteralPath .\Source -Filter *.cs -File | Sort-Object Name | Select-Object -ExpandProperty FullName
$target = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $target | Out-Null
$output = Join-Path $target 'CorpseImplantFilter.dll'
& dotnet $compiler /nologo /target:library /nostdlib+ /optimize+ /deterministic+ @refs "/out:$output" @files
if ($LASTEXITCODE) { throw 'Compilation failed' }
Get-FileHash -LiteralPath $output -Algorithm SHA256
```

Release DLL · `Assemblies/CorpseImplantFilter.dll`

SHA-256 · `5813a724b202775bf6fa2fe1570402a1ff78ee764e3c96595189180997a5ed0e`

A different game build, reference set or compiler may produce a different hash.
