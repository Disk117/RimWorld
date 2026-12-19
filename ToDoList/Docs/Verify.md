# To-Do List 1.1.1 · Verify the DLL · 校验文件 · 驗證檔案

[Source and release checksums](https://github.com/Disk117/RimWorld/tree/main/ToDoList) · [Steam Workshop 3856904907](https://steamcommunity.com/sharedfiles/filedetails/?id=3856904907)

In PowerShell, open the installed mod folder containing `About` and `Assemblies`. This command reads the file without loading the DLL.

在包含 `About` 和 `Assemblies` 的模组目录打开 PowerShell，运行下方命令即可校验文件。命令只读取文件，不加载 DLL。

在含有 `About` 和 `Assemblies` 的模組目錄開啟 PowerShell，執行下方指令即可驗證檔案。指令只會讀取檔案，不會載入 DLL。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\Assemblies\ToDoList.dll
```

**SHA-256 · 1.1.1**

```text
79ffa40aa61488045196b991f84cccdffd54f11b3fed59d57e2d488e069eb1af
```

Compare with the value published on GitHub for your version. A match confirms the file is identical to that build. If a warning appears, keep protection enabled and report the product, detection name, mod version, relative file path and hash. Remove personal details from screenshots.

请与 GitHub 上对应版本的校验值核对。校验值相同表示文件一致。如遇报毒，请保持安全防护开启，并提供安全软件名称、完整报毒名称、模组版本、文件相对路径和校验值。截图请隐去个人信息。

請與 GitHub 上相同版本的驗證值核對。驗證值相同表示檔案一致。若出現警告，請保持安全防護開啟，並提供防毒軟體名稱、完整警告名稱、模組版本、檔案相對路徑和驗證值。截圖請隱去個人資料。
