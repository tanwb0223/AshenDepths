# 灰烬深渊 · Ashen Depths

一个像素风格的 3/4 俯视 ARPG（暗黑破坏神 2 风格），使用 **Godot 4.8 (.NET / C#)** 开发。
全部美术资源（角色、地图、图标、特效、UI、标题画）与全部音效/音乐均由 AI 通过代码程序化生成，无任何第三方素材。

## 特性

- **等距感 3/4 俯视像素地牢**：程序化随机地牢（房间 + 走廊 + 自动拼接墙体），火盆/玩家动态光照，阴影，Y-Sort
- **实时战斗**：点击寻路移动 / WASD 移动，普攻、暴击、护甲、五系伤害（物理/火/冰/电/毒）与四系抗性、生命/法力偷取、击退、状态效果（灼烧 / 中毒 / 冰冻减速）
- **技能系统**：横扫（扇形近战）、火球术（投射物 + 范围爆炸）、旋风斩（持续范围伤害）、霜影步（冲刺 + 冰冷伤害/减速 + 短暂无敌），技能点升级（上限 10 级）
- **物品系统**：20 种底材 + 23 种词缀（按物品等级分阶）+ 普通/魔法/稀有/独特四档稀有度 + 12 件独特装备；武器类型特性（剑/匕首/斧/锤/法杖各有隐含加成）；背包、装备栏、悬浮属性对比提示、掉落光柱、右键丢弃、Shift+右键出售
- **怪物**：骷髅战士、食尸鬼、洞穴蝠、骷髅弓手、邪教祭司、石魔像 + 精英怪（6 种词缀效果）+ 第 4 层起出现的霜语者（冰霜远程）与雷蝠（闪电） + Boss「灰烬守望者」（两阶段：召唤亡灵、狂暴、震地）
- **成长**：经验升级、属性点（力量/敏捷/体能/精力）、技能点、随深度递增的怪物强度，无尽向下探索
- **关卡机制**：每 3 层为 Boss 层（击败后解锁下层楼梯），宝箱，起始房间的「供奉祭坛」（用金币治疗 / 买药水 / 祈求装备）
- **完整 UI**：主菜单、HUD（血/蓝球、技能栏、经验条、小地图、消息、目标血条、Boss 血条）、背包、角色面板、技能面板、祭坛面板、设置面板（音乐/音效音量、全屏切换）、通关结算、死亡界面、暂停菜单
- **存档**：JSON 存档（`user://save.json`），下层 / 返回菜单 / 每 20 秒自动保存 / 关闭窗口时保存；新游戏覆盖旧存档前有二次确认；设置保存在 `user://settings.cfg`
- **状态延续**：下层保留当前生命/法力（死亡后重试满血）；读档时自动校验并修复旧版/损坏存档
- **音频**：25 个合成音效 + 3 段循环 BGM（地牢 / 标题 / Boss）

## 运行

环境要求：

- [Godot 4.8 — .NET 版](https://godotengine.org/download/)（Windows: `Godot_v4.8-stable_mono_win64`）
- .NET SDK 10.0（Godot 4.8 的 C# 目标框架为 `net10.0`）

```powershell
cd AshenDepths
dotnet build
Godot_v4.8-stable_mono_win64_console.exe --path . --rendering-driver opengl3
```

> 首次克隆后需要让 Godot 导入资源（生成 `.godot/imported`）：
> 用 Godot 编辑器打开工程一次，或执行
> `Godot_v4.8-stable_mono_win64_console.exe --headless --path . --import`
> （若命令行导入时因 `.csproj` 触发崩溃，可临时把 `AshenDepths.csproj` 改名后再导入，完成后改回并 `dotnet build`。）

## 操作

| 按键 | 功能 |
|---|---|
| `W A S D` / 方向键 | 直接移动 |
| 鼠标左键 | 点击地面移动（按住持续移动）；点击敌人自动追敌并攻击；点击掉落物/宝箱/祭坛/楼梯交互 |
| `1` `2` `3` `4` | 释放技能（朝鼠标方向），也可点击 HUD 技能格 |
| `Q` | 喝生命药水 |
| `I` / `Tab` | 打开/关闭背包与装备（左键装备/卸下，右键丢弃，Shift+右键出售） |
| `C` | 角色面板（分配属性点） |
| `K` | 技能面板（分配技能点） |
| `Esc` | 关闭面板 / 暂停菜单 |

## 数据驱动

所有数值都在 `data/*.json`，可直接修改后重新运行：

| 文件 | 内容 |
|---|---|
| `data/items.json` | 装备底材（武器伤害/攻速、防具属性、需求等级、槽位） |
| `data/affixes.json` | 词缀（前缀/后缀、互斥组、适用槽位、按 ilvl 分阶的数值范围与权重） |
| `data/uniques.json` | 独特装备 |
| `data/monsters.json` | 怪物属性、AI 类型、抗性、掉落权重、出现深度 |
| `data/skills.json` | 技能定义（消耗、冷却、伤害、半径等） |
| `data/names.json` | 稀有/精英名称词表 |

## 素材生成

素材不是手工文件，而是脚本产物，可随时重新生成：

```powershell
python tools/art/gen_actors.py    # 主角与怪物精灵表（3 方向 × 行走/攻击帧）
python tools/art/gen_tiles.py     # 地板、墙体自动拼接、装饰、楼梯、火盆、宝箱、祭坛、光照贴图、图标
python tools/art/gen_items.py     # 物品图标图集、技能图标
python tools/art/gen_vfx.py       # 斩击、旋风、火球、爆炸、命中、光柱等特效
python tools/art/gen_ui.py        # 9-patch 面板/按钮/格子、光标、标题背景
python tools/art/preview_scene.py # 场景合成预览
python tools/audio/gen_audio.py   # 全部音效与循环 BGM（numpy 合成）
```

生成后需要让 Godot 重新导入资源。

## 开发者自动化参数

`scripts/core/DevHarness.cs` 提供命令行测试入口（正常游玩不激活），参数写在 `--` 之后：

```powershell
Godot_v4.8-stable_mono_win64_console.exe --path . --rendering-driver opengl3 -- `
  --autostart --bot --give --depth=3 --tp=boss `
  --shots=3,6,10 --shotdir=D:/shots --quit=12
```

| 参数 | 作用 |
|---|---|
| `--autostart` | 跳过主菜单直接开始新游戏 |
| `--bot` | 自动战斗/寻路 |
| `--give` | 发放测试装备/等级/金币 |
| `--depth=N` | 直接进入第 N 层 |
| `--tp=boss\|stairs` | 传送玩家到 Boss 或楼梯旁 |
| `--ui=inv@2,char@4,skill@6,none@8` | 定时切换界面 |
| `--hover=inv:1` | 强制悬停某件物品（用于 Tooltip 截图） |
| `--shots=3,8,15` / `--shotdir=DIR` | 定时截图 |
| `--dieat=5` / `--saveat=4` / `--descendat=5` | 触发死亡/存档/下层事件 |
| `--click=x,y@t` / `--drag=x1,y1,x2,y2@t` | 定时合成鼠标点击/拖拽（多组用 `;` 分隔，用于 UI 自动化） |
| `--key=esc@t` | 定时合成按键（支持 `esc`、`space`） |
| `--continue` | 从存档继续 |
| `--smoke` | 运行内置端到端冒烟测试（面板/战斗/死亡/存读档/物品生成/切层），失败时以退出码 1 结束；测试使用独立存档 `save.smoke.json`，不会污染正式存档 |
| `--quit=20` | 指定时间后退出 |

```powershell
# 快速回归（约 2 秒）
Godot_v4.8-stable_mono_win64_console.exe --headless --path . -- --smoke
```

## 项目结构

```
project.godot / AshenDepths.csproj
scenes/Main.tscn            唯一场景，其余节点全部由代码构建
shaders/flash.gdshader      受击闪白着色器
data/*.json                 数值与定义
art/                        程序生成的像素素材
audio/                      程序合成的音效与音乐
fonts/zpix.ttf              中文像素字体
scripts/
  Main.cs                   程序入口
  core/                     Game（流程/存档/自动保存）、AudioManager、数据注册表、物品生成、UI 工具、DevHarness
  actors/                   Player、Enemy
  combat/                   DamageType、伤害结算
  world/                    Dungeon 生成器、Level（地图/实体/输入/特效）、Projectile、Props（掉落/宝箱/楼梯/火盆/祭坛）
  fx/                       AnimFx 序列帧特效
  ui/                       HUD、GameUi、背包/角色/技能/祭坛面板、菜单、结算界面
tools/                      素材与音频生成脚本
```

## 存档

- 路径：Godot 的 `user://save.json`（Windows 通常为 `%APPDATA%\Godot\app_userdata\灰烬深渊 Ashen Depths\save.json`）
- 保存内容：等级、经验、属性点、技能点、属性分配、技能等级、背包与装备（物品实例及词缀）、金币、药水、深度、当前层种子、击杀数、游戏时长、当前生命/法力、通关标记
- 写入方式：先写 `save.json.tmp` 再原子重命名，避免写入中断损坏存档；读档时校验并丢弃引用了已删除底材/技能的条目，数值越界自动修正
- 死亡后「重新挑战本层」会满血复活；正常下层则保留当前生命/法力（药水与祭坛可补充）
- 读档时按保存的种子与深度重建当前楼层（怪物重新生成）

## 致谢与许可

- 字体：[Zpix 最像素](https://github.com/SolidZORO/zpix-pixel-font)（中文像素字体，遵循其原始许可）
- 引擎：[Godot Engine](https://godotengine.org/)（MIT）
- 本项目代码与生成的素材：可自由学习与修改使用
