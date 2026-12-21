# [DSK] To-Do List · 待办清单 · 待辦清單

**1.1.1 · RimWorld 1.7** · [Downloads and release notes · 下载与版本记录 · 下載與版本紀錄](RELEASES.md) · [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3856904907) · [C# source](Source/) · [Build and verify](BUILD.md) · [MIT](LICENSE.txt)

Keep a checklist for each colony, set reminders and pin tasks to a resizable panel. Click the gold crosshair on a pinned task to jump to the linked pawn, building or item. Click again to cycle through multiple targets.

每份存档都有独立的待办清单。可设置提醒，将清单或单条事项置顶，并自由调整面板大小。点击置顶事项右侧的金色准星即可跳转至关联的角色、建筑或物品。若关联了多个目标，连续点击即可依次切换。

## Downloads · 下载 · 下載

[ToDoList_1.1.1.zip](https://github.com/Disk117/RimWorld/releases/download/todolist-v1.1.1/ToDoList_1.1.1.zip) · [ToDoList_1.1.0.zip](https://github.com/Disk117/RimWorld/releases/download/todolist-v1.1.0/ToDoList_1.1.0.zip) · [SHA-256](Downloads.sha256)

## Check your copy · 核对文件

Both ZIPs include their 11 C# source files. Rebuilding each version with its documented compiler and game references produced the same DLL byte for byte. Check the version in About/About.xml before comparing hashes. For all files, see [1.1.1](Release-1.1.1.sha256) or [1.1.0 Workshop](Workshop-1.1.0.sha256).

两个版本的安装包均附有 11 个 C# 源文件。按各自的编译说明重新编译后，生成的 DLL 与相应版本逐字节一致。请先查看 About/About.xml 中的版本号，再核对校验值。

**SHA-256 · Assemblies/ToDoList.dll**

    1.1.1  79ffa40aa61488045196b991f84cccdffd54f11b3fed59d57e2d488e069eb1af
    1.1.0  8d1742c635c540187c252473852b94c2ebf87a44de3c5bd553521e5c2cbb3ca8

From the installed mod folder, run this read-only PowerShell command. 在模组目录打开 PowerShell，运行以下命令即可核对文件。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\Assemblies\ToDoList.dll
```

A matching hash confirms file identity. It cannot establish safety on its own. See [verification instructions](Docs/Verify.md).

核对时忽略大小写。校验值一致只能说明文件内容相同。详见[校验说明](Docs/Verify.md)。

## Where to look in the code · 源码导读

| File | What it does | 用途 |
| --- | --- | --- |
| [Listing.cs](Source/Listing.cs) | When Harmony is already loaded, refreshes this mod’s localized title and description after RimWorld rebuilds the mod list. | 若已加载 Harmony，游戏刷新模组列表后会重新显示本模组的本地化名称和简介。 |
| [Search.cs](Source/Search.cs) | On the first icon search, reads English and Chinese item labels from the language folders and TAR archives of active mods for local search. | 首次搜索图标时，从已启用模组的语言目录及 TAR 包中读取物品译名，供本地搜索使用。 |
| [Readings.cs](Source/Readings.cs) | Stores a precomputed Chinese pinyin lookup table. See the [Unicode notice](Docs/Unicode.txt). | 拼音搜索使用的离线查找表。 |
| [Editors.cs](Source/Editors.cs) | Accepts pasted task text in a RimWorld text field. | 通过游戏内文本框接收玩家粘贴的事项。 |
| [Journal.cs](Source/Journal.cs) | Saves tasks, links, reminders and panel dimensions through RimWorld’s save system. | 通过游戏存档保存事项、关联目标、提醒和面板尺寸。 |
| [Links.cs](Source/Links.cs) · [PinPanel.cs](Source/PinPanel.cs) | Uses RimWorld’s camera controls to jump to linked targets. | 通过游戏的镜头控制功能跳转至关联目标。 |

## Reporting an alert · 反馈安全提示

Please include the security product, exact detection name, mod version, file path relative to the mod folder and SHA-256 if available. A screenshot with personal information removed is helpful. Leave protection enabled while the report is checked.

如遇报毒，请提供安全软件名称、完整报毒名称、模组版本、文件在模组目录中的相对路径，以及方便获取的 SHA-256 值。也可以附上隐去个人信息的截图。核查期间请保持安全软件开启。
