# 深空手柄通 / Deep Space Gamepad Access v1.4.0

为《深空当铺：可能是偷的》（*Probably Stolen* `v1.0.1+` 与 `v1.0.0.x`）打造的合规手柄与掌机操控模组。全面移除已停用的底层原生 DLL 与外部反射权限，升级为 **`Steamworks.SteamInput` 原生输入信号 + 纯托管 Unity 输入双通道**，随游戏语言自动切换 **简体中文 / English**。

> Compliant controller & handheld support for *Probably Stolen* (`v1.0.1+` & `v1.0.0.x`). Replaces retired `native` / `reflection-external` / `files` permissions with **`Steamworks.SteamInput`** + pure-managed fallback while passing `ModScanner` v5. Automatically switches between English and Simplified Chinese matching the game language.

---

## v1.4.0 重要升级与支持范围说明 / Compatibility & Setup Notice

1. **新版本安全沙盒适配（`v1.0.1+` / `ModScanner` v5）**：
   - 游戏 `v1.0.1` 起全面停用 `native` 与 `reflection-external` 权限，旧版模组会被直接拒绝加载。
   - **v1.4.0** 已彻底移除 `native`、`reflection-external` 与 `files` 权限，仅保留官方允许的 `steam` 权限；首次从旧版升级时，请在主菜单 **「模组 / Mods」列表勾选启用一次** 以确认权限变更。
2. **如实分级说明 / Verified Support Scope**：
   - **已实机验证（开箱即用 / Verified）**：**Xbox Series / One / 360 手柄**及切换为 **XInput 模式**的第三方手柄（八位堂、飞智、盖世小鸡、北通等 XInput 模式），全部按键、摇杆、UI 引导栏与八向轮盘在最新 `v1.0.1+` 下已实机验证稳定可用。
   - **兼容适配（PlayStation DS4/DualSense、Switch Pro、Steam Deck、DirectInput）**：受 `v1.0.1+` 禁止模组加载底层 HID/原生 DLL 限制，模组内已提供 **`SteamInput/` 官方动作清单**（含 Xbox 360/One、PS4、PS5 DualSense、Switch Pro、Steam Deck）、多槽位 DirectInput 隔离与规范化、4 套键标预设及自由改绑。
     - Steam 用户推荐在 **Steam 库右键游戏 → 属性 → 控制器 → 开启「启用 Steam 输入」**，并在 `Shift+Tab` 面板选择**手柄 (`Gamepad`)** 布局（避免桌面键鼠模板遮蔽手柄）；非 Steam 环境也可借助 DS4Windows 转为 XInput 获得完整双摇杆与模拟扳机体验。
     - 若未开启 Steam 输入且直接走原版内置 `InputManager` 回退，**右摇杆、Xbox 模拟 `LT/RT` 及部分 DirectInput POV 十字键轴**未对原版开放；仍可通过左摇杆、主按键、`LB/RB`（含选项翻页）、`LS` 八向轮盘、`RS` 整理菜单与自定义改绑正常游玩。

---

## 核心特性 / Key Features

- **四套键标预设与双习惯布局 / Multi-Style Presets & Hot-Switch**：支持 **Xbox、PlayStation（`× 确认 / ○ 取消` 与 `○ 确认 / × 取消` 两套预设）与 Nintendo Switch**；推摇杆切手柄，动键鼠瞬回键鼠，断连安全释放物品。
- **轻松抓放与框选批量搬运 / Tap-to-Latch & Batch Dragging**：物品上点按确认键（Xbox `A` / PS `×`）抓取、再按放置（兼容按住拖拽）；空白网格按住拉框选后点击高亮物品即可整组搬运（`B` / `○` 取消）；`RT+A` 互传柜台，`LT+A` 快速上下展示柜 *(当当前输入路径支持扳机时)*。
- **店内十字键营业捷径 / In-Shop D-Pad Shortcuts**：无弹窗时 `↓` 叫下一位顾客（可改绑）、长按 `↑` 开关卷帘门、`←` 开关平板、`→` 一键转移柜台；菜单内自动恢复方向焦点导航。
- **开关式八向轮盘与高频瞬移 / 8-Way Radial Wheel & Quick Jumps**：按下左摇杆 `LS / L3` 呼出轮盘；`LB / RB` 往返存放区与柜台（且在选项内可直接翻页）；`RS / R3` 打开整理菜单。
- **彩色引导栏与游戏内自由改键 / Customizable Prompt Bar & Rebinding**：`View / Share / PS 触控板 / -` 一键显隐引导栏，左侧锁头可解锁拖动；游戏「选项」支持实时预览透明度（`0%–80%`）、缩放、Steam 原生输入开关与冲突检测改键（默认灵敏度 `650`）。

---

## 默认键位总览（Xbox 默认布局 / Default Controls）

| 按键 / Button | 店内 / Shop Floor | 拖拽中 / Holding Item | 菜单与子面板 / Menus & Popups |
| :--- | :--- | :--- | :--- |
| **左摇杆 / L-Stick** | 移动虚拟光标 | 平滑移动单件或整组物品 | 移动光标 |
| **右摇杆 / R-Stick** | 高精度微距瞄准 *(Steam 输入)* | 微调落点 *(Steam 输入)* | 平滑滚动列表 *(Steam 输入)* |
| **十字键 / D-Pad** | `↓` 叫客 / 长按 `↑` 开关门 / `←` 平板 / `→` 转移 | 让位于精细拖拽 | 上下左右焦点步进 |
| **A** | 抓放 / 空位长按框选 / `RT+A` 送柜 / `LT+A` 货架 | 单个或整批放置 | 确认 / 点击 / 开关设置 |
| **B** | 关闭弹窗 / 清除框选 | 取消拖拽并弹回 | 返回 / 关闭面板 |
| **X** | 双击检查 / 推进对话；**放大镜**：切倍率；**平板**：盘问 | 顺时针旋转 90° | — |
| **Y** | 开关放大镜；**平板**：开关砍价 | 水平翻转 | — |
| **LB / RB** | 往返 **主存放区** / **交易柜台**；**平板**：切报价 | 携物快速跨区 | **选项/列表**：翻页 / **模组窗口**：切页 |
| **LT / RT** | `RT+A` 柜台 / `LT+A` 货架；**平板**：库存翻页 | 逆时针 / 顺时针旋转 | 列表上翻页 / 下翻页 |
| **LS** | 呼出/确认 8 向轮盘 | 关闭轮盘 | — |
| **RS** | 物品区呼出「整理」菜单 / 智能吸附 | 智能对齐落点 | 吸附最近控件 |
| **View / 触控板** | 全界面一键显隐引导栏 | 显隐引导栏 | 显隐引导栏 |
| **Menu** | 打开/关闭暂停与选项菜单 | 取消并打开菜单 | 关闭菜单 |

---

## 安装说明 / Installation

1. **创意工坊 / 小黑盒订阅**：订阅后启动游戏，在主菜单「模组」列表中勾选启用即可。
2. **手动安装**：将解压后的 `deep_space_gamepad_access` 文件夹放入 `<游戏目录>/Mods/`（确保包含 `Mods/deep_space_gamepad_access/manifest.xml` 与 `SteamInput/` 文件夹）。
3. 启动游戏后进入「选项 / Options」页面底部即可调节灵敏度（默认 `650`）、键标风格、Steam 原生输入开关、引导栏透明度与键位绑定。

---

## 实机预览 / Screenshots

| 店内虚拟光标与引导栏 | LS 八向情景轮盘 |
| :---: | :---: |
| ![Shop HUD](Media/gamepad_shot1_cursor.png) | ![Radial Wheel](Media/gamepad_shot3_wheel.png) |

| 点按抓放拖拽 | 游戏内选项与改键 |
| :---: | :---: |
| ![Tap-to-Latch](Media/gamepad_shot2_latch.png) | ![Options & Keybinds](Media/gamepad_shot4_settings.png) |

---

## 从源码编译 / Building from Source

需要 .NET SDK（推荐 .NET 8+）与《深空当铺：可能是偷的》游戏本体目录：

```bash
# 方式 1：通过 MSBuild 参数指定游戏目录
dotnet build DeepSpaceGamepadAccess.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen"

# 方式 2：或创建本地 Directory.Build.user.props（已被 .gitignore 忽略）写入 <GameDir> 路径后直接编译
dotnet build DeepSpaceGamepadAccess.csproj -c Release

# 运行脱机核心算法单元测试
dotnet run --project tests/GamepadCoreTests.csproj
```

---

## 开源协议与更新日志 / License & Changelog

- 更新记录见 [CHANGELOG.md](./CHANGELOG.md)。
- 本项目基于 [MIT License](./LICENSE) 开源。
