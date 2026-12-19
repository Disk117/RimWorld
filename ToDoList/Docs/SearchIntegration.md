# To-Do List · Search integration / 跨语言搜索接入

RimWorld 1.7 · ToDoList.Planner 1.1.1 · English / 简体中文 / 繁體中文

## What works automatically / 自动识别

The icon picker searches by ThingDef name, its current label, its original label when available, mod name, category and installed English, Simplified Chinese and Traditional Chinese ThingDef label translations. It also reads packaged language files. Missing translations and nicknames can be supplied as aliases.

图标选择器支持按 defName、当前语言名称、可用的原名、模组名、分类及已安装的英、简、繁三种物品译名搜索。若已有常规 ThingDef 译名，通常无需额外代码。可用别名补充简称或缺失的译名。

The mod settings search requires a small opt-in for each additional mod. The example below leaves the title unchanged when the helper is unavailable. It adds a matching search term in parentheses only while RimWorld needs it to display the result.

其他模组若要在原版模组设置中支持跨语言搜索，可使用下方的可选接入方式。只有当原版筛选器需要匹配别名时，才会临时在标题后显示搜索词。清空搜索框即恢复原标题。

## Optional integration / 可选接入

Copy this helper into your own namespace. Replace the sample defName, translations and settings aliases with your own. Call Bind once from your mod constructor through LongEventHandler.ExecuteWhenFinished. All registration runs on the game thread.

将辅助类复制到自己的命名空间，替换示例物品的 defName、译名及模组搜索别名。在构造函数中通过 LongEventHandler.ExecuteWhenFinished 调用一次 Bind。请勿每帧重新注册。

```csharp
using System;

internal static class OptionalPlannerSearch
{
    private static Func<string, string[], string> settingsTitle;
    private static readonly string[] aliases = {
        "Garden Tools", "GardenTools", "园艺工具", "園藝工具"
    };

    public static void Bind()
    {
        Type api = null;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetName().Name != "ToDoList") continue;
            api = assembly.GetType("ToDoList.Planner.PlannerSearch", false);
            if (api != null) break;
        }
        if (api == null) return;

        var args = new[] { typeof(string), typeof(string[]) };
        var add = api.GetMethod("RegisterIconAliases", args);
        if (add != null && add.ReturnType == typeof(void))
        {
            var register = (Action<string, string[]>)Delegate.CreateDelegate(
                typeof(Action<string, string[]>), add);
            register("Example_GardenPot", new[] { "Garden pot", "花盆", "盆栽" });
        }

        var title = api.GetMethod("SettingsTitle", args);
        if (title != null && title.ReturnType == typeof(string))
            settingsTitle = (Func<string, string[], string>)Delegate.CreateDelegate(
                typeof(Func<string, string[], string>), title);
    }

    public static string Title(string localizedTitle)
        => settingsTitle?.Invoke(localizedTitle, aliases) ?? localizedTitle;
}
```

Inside your existing Verse.Mod subclass, keep your settings initialization and use your own translated title. Add the first line in its constructor and adapt the existing override.

在已有的 Verse.Mod 子类构造函数中添加第一行。保留原有设置初始化逻辑，使用自己的标题翻译键修改 SettingsCategory 方法。

```csharp
// In the constructor / 构造函数内
Verse.LongEventHandler.ExecuteWhenFinished(OptionalPlannerSearch.Bind);

// At class level, with using Verse / 类内，需引入 Verse 命名空间
public override string SettingsCategory()
    => OptionalPlannerSearch.Title("MyMod_SettingsTitle".Translate().ToString());
```

## API and source / 接口与源码

- Assemblies/ToDoList.dll · ToDoList.Planner.PlannerSearch
- Source/Search.cs · public methods and language lookup / 公开方法与译名读取
- Source/IconBook.cs · icon filtering, batching and per-save results / 图标筛选、分批处理及存档缓存

| Method | Behavior / 用途 |
| --- | --- |
| Normalize(string text) | Unicode NFKC, lowercase, pinyin tone folding, Unicode marks and symbols. 忽略大小写、空格和连字符等标点。 |
| Matches(string query, params string[] names) | Uses normalized names, Mandarin readings and initials. 空查询匹配全部，别名分别匹配。 |
| RegisterIconAliases(string defName, params string[] names) | Adds searchable names for an existing icon. 仅补充搜索词，无法创建图标或绕过筛选。 |
| SettingsTitle(string title, params string[] aliases) | Call from SettingsCategory with the current localized title. 供原版模组设置筛选使用。 |

Aliases are session-wide. Register them once per launch. Save files store selection IDs and icon validation results. Other settings windows that replace the stock filter may need their own integration. If the stock filter field changes, the ordinary title still works.

别名在本次游戏进程中有效，每次启动时注册一次。存档记录所选图标的标识和校验结果。替换原版设置界面的模组可能需要自行接入。若原版筛选字段变更，仍会显示原有标题。

## Quick check / 快速验证

1. Try todo, to do, to-do, 待办清单 and 待辦清單 in Mod settings. Clear the filter and check that the normal title returns.
2. Enable item icons and load a save. Open the picker and try Steel, 钢铁 and 鋼鐵. With the sample adapted, try each of your own aliases. Right-click a selected icon to remove it.
3. Repeat in all three languages. Disable To-Do List and verify that your mod opens its own settings normally.

## 可直接转发给其他作者的接入说明

请为本模组增加对 待办清单 1.1.1 的可选搜索支持。参考 Docs/SearchIntegration.md，在模组加载后通过反射绑定 PlannerSearch。为已有 ThingDef 添加缺失的英、简、繁译名或常用简称，并在 SettingsCategory 中接入 SettingsTitle。保留原版标题和独立运行能力。请验证三种语言下的别名、连字符与空格搜索，并确认移除待办清单后仍能正常打开设置。



## Pinyin and Unicode / 拼音与 Unicode

Use Matches for queries against original text. Normalize prepares a query without adding aliases. Terms for Chinese names are generated locally, so callers do not need a pinyin library. For example, 待办清单 matches daibanqingdan, dài bàn qīng dān and dbqd. Use v for ü. Some characters have multiple readings. Register an extra alias for a name that uses a different reading. Unicode matching depends on text input and font support in the game.

在原文中搜索请调用 Matches。Normalize 仅处理查询词。拼音和首字母由模组离线生成，例如用 gangtie 或 gt 搜索钢铁。ü 可写作 v。多音字或人名读音不符时，可用 RegisterIconAliases 补充别名。输入和显示取决于游戏支持的输入法和字体。
