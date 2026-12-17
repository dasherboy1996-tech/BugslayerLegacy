# 希拉 · 杀虫专家 | Bugslayer Legacy

《杀戮尖塔 2》单人模组 · 作者 **为其**

在巢穴里，有人比你更熟悉那些翅膀的声音。

![希拉从天而降](Shila.png)

## 0.10.2 更新

- **呼救** 采用先古技能牌卡面，说明框半透明，卡缘带有浅绿色微光。
- **蜂群印记** 每次受到未格挡的攻击伤害时，攻击者失去 1 点力量，持续至战斗结束。
- **高级消杀** 移除 1 张牌后自选 2 张升级。**武器处理** 可自选 3 张攻击牌附加 2 层锋利。**杀虫剂** 为可附魔的打击牌附加 2 层锋利。
- **虫群核心** 每回合开始额外加入 1 张黏液。**虫肉处理指南** 的精英虫战奖励调整为 8 点生命上限。
- **安父之息** 仅在第 1 回合使用时可触发眩晕。**微光之茧** 的附魔修正为重放。
- **千足之节** 沉眠期间可以打出技能牌。多人模式改为掉落 **千足之核**，有队友存活时，死亡后跳过下个回合，以 30% 最大生命值复活，每场战斗限 1 次。

## 下载

| 游戏分支 | 安装包 | 安装方法 |
| --- | --- | --- |
| 正式版 v0.111.1 | [下载 0.10.2](https://github.com/dasherboy1996-tech/BugslayerLegacy/raw/refs/heads/main/BugslayerLegacy-0.10.2.zip) | 完整解压，退出游戏，双击 `Install.cmd` |
| Beta 0.113.x 至 0.115.x | [下载 0.10.2 Beta 试配包](https://github.com/dasherboy1996-tech/BugslayerLegacy/raw/refs/heads/main/BugslayerLegacy-0.10.2-Beta.zip) | 完整解压，运行 `Check-Beta.cmd`，通过后再运行 `Install-Beta.cmd` |

**Beta 尚未在实际 Beta 环境验证。** 它会用玩家本机的游戏程序集编译，需要兼容的 BaseLib 和 PowerShell 7.2+ 或 .NET SDK 8+。本包加入愚者专属台词。

正式版需要 [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127) 3.4.10 和 [RitsuLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295) 0.6.21 或兼容版本。正式版安装器默认游戏路径为 `E:\SteamLibrary\steamapps\common\Slay the Spire 2`。如果游戏在其他位置，在解压目录打开 PowerShell，把下面的路径改成自己的游戏根目录后运行。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Install.ps1 -Game "D:\SteamLibrary\steamapps\common\Slay the Spire 2"
```

两版使用相同的模组 ID，请只安装对应分支的一版。建议先结束旧对局，安装后启用前置和 BugslayerLegacy，再新开单人局。旧版会备份到游戏目录下的 `BugslayerBackups`。普通游玩无需启动测试模式。

## 在巢穴遇见希拉

第二幕为巢穴时，有 **75%** 的概率遇到先古之民希拉。她与问号事件中的害虫杀手是同一个人。她会根据来访者的身份与你交谈，并从每组等概率抽出一件遗物，让你三选一。

| 位置 | 候选遗物 |
| --- | --- |
| 上 | 虫群核心、高级消杀 |
| 中 | 杀虫剂、呼救装置 |
| 下 | 虫肉处理指南、杀手传承、武器处理 |

- **呼救装置** 将两张带有消耗的「呼救」加入牌组。希拉有 25 点生命，登场时出击并替你承伤。再次呼救会让她回满生命并再攻击一次。
- **杀手传承** 标记地图上的虫群，击败对应敌人可获得战利品。共有八件战利品遗物和一瓶药水。
- 两个压缩包均包含源码和资源。解压后打开 `Icons.html` 查看图标，打开 `Shila.html` 预览战斗动作。仓库中的 `Mod.cs` 为正式版源码，Beta 源码见对应压缩包。

## 反馈

欢迎通过 [Issues](https://github.com/dasherboy1996-tech/BugslayerLegacy/issues) 留下你在巢穴里的经历。遇到问题时，请附上游戏版本、模组版本、角色、复现步骤和相关截图。粘贴日志前请遮去个人路径及账号信息。

这是一个免费、非官方的玩家模组。感谢每一位参与测试和讨论的朋友。
