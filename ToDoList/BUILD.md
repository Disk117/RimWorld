# Rebuild To-Do List 1.1.0 · 重新编译

The 1.1.0 release was built on Windows using Roslyn 3.8.0-5.20604.10 (9ed4b774) from .NET SDK 5.0.102. The game executable reported file version 1.7.5041.1065. [Build-References.sha256](Build-References.sha256) lists the exact game reference files in compiler order. Use your own installed copy of RimWorld.

Run the commands in PowerShell from this directory, alongside `Source`. Set `$game` to the folder containing `Assembly-CSharp.dll`. The compiler writes to a new temporary folder. The commands do not install or load the resulting mod.

在本目录打开 PowerShell，将 `$game` 改为游戏中包含 `Assembly-CSharp.dll` 的目录。原版使用 .NET SDK 5.0.102 所带的 Roslyn 编译器。下方命令会核对游戏引用文件并在新建的临时目录中编译，不会替换游戏中的模组。

```powershell
$ErrorActionPreference = 'Stop'
$game = 'C:\Program Files (x86)\Steam\steamapps\common\RimWorld'
$compiler = Join-Path $env:ProgramFiles 'dotnet\sdk\5.0.102\Roslyn\bincore\csc.dll'
if (!(Test-Path -LiteralPath $compiler)) { throw "Compiler missing at $compiler" }
$references = foreach ($line in Get-Content -LiteralPath .\Build-References.sha256) {
    if ($line -notmatch '^([a-f0-9]{64})  ([A-Za-z0-9.-]+\.dll)$') { throw 'Invalid reference entry' }
    $expected = $Matches[1]
    $path = Join-Path $game $Matches[2]
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected) {
        throw "Reference differs from the 1.1.0 build input at $path"
    }
    "/r:$path"
}
$sources = Get-ChildItem -LiteralPath .\Source -File -Filter '*.cs' | Sort-Object Name | Select-Object -ExpandProperty FullName
if ($sources.Count -ne 11) { throw 'Expected 11 source files' }
$output = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
New-Item -ItemType Directory -Path $output | Out-Null
$dll = Join-Path $output 'ToDoList.dll'
& dotnet $compiler /nologo /target:library /nostdlib+ /optimize+ /deterministic+ @references "/out:$dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $dll).Hash
Write-Output "$hash  $dll"
if ($hash -ne '8d1742c635c540187c252473852b94c2ebf87a44de3c5bd553521e5c2cbb3ca8') {
    throw 'Output differs from the 1.1.0 Workshop release'
}
Write-Output 'Matches the 1.1.0 Workshop DLL'
```

Game updates and compiler differences can affect the output. If a hash differs, compare the release version, toolchain and input files first. The [Workshop checksums](Workshop-1.1.0.sha256) use paths relative to the installed mod folder. You can check the DLL directly without installing a compiler by following the [README](README.md).

游戏更新或编译器版本不同都可能影响结果。哈希值不一致时，请先核对模组版本、编译器和引用文件。如果只想核对工坊下载的 DLL，按[说明](README.md)操作即可，无需安装编译器。
