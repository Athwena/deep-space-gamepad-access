# Changelog / 版本更新历史 — Deep Space Gamepad Access (深空手柄通)

## [1.4.0] - 2026-12-14

### English
- **Adapted for *Probably Stolen* `v1.0.1+` (`ModScanner` v5 Compliance) & Backward Compatibility**:
  - Removed all retiring/unscannable capabilities (`native`, `reflection-external`, `files`) so the mod passes `ModScanner` v5 (`REFUSE_UNSCANNABLE_CAPABILITIES = true`) cleanly on `v1.0.1.5+` while keeping `GameVersions` (`1.0`) warning-free.
  - Replaced `System.IO.File` asset loading with `ModHelper.ModFileExists` / `ReadModFileBytes` backed by embedded PNG resources in the assembly (restoring full v1.3.1 CRT HUD, animated cursor, and radial wheel sprites even during early `OnEnable` initialization), eliminated dynamic assembly enumeration (`TryCloseTopModWindow` & `TrySwitchModTab` now use pure UGUI Canvas inspection), cached all `ItemContextHandler` reflection on static `typeof(...)` fields, and removed `user32.dll` mouse simulation in favor of pure-managed `VirtualBaseInput` + `CustomEventHandler.GetButtonDown` / `StoreMagnifyingWindow.Update` Harmony patches.
  - Updated `KeyBindGamepadPatch` to resolve `v1.0.1+` prefixed `CustomUIWindow` option IDs (`deep_space_gamepad_access:...`) alongside unprefixed IDs, restoring live Prompt Bar preview and controller-style sync in Options without `[CustomUI]` warnings, and ensured CJK fonts refresh dynamically once `FontLoader` finishes loading.
  - Wrapped `NegociationUIManager.OnStockPagePrevClick` / `OnStockPageNextClick` in safe cached reflection so the same DLL also runs without `MissingMethodException` on earlier `1.0.0.x` Steam builds.
- **Native `Steamworks.SteamInput` Backend + Multi-Controller Compatibility Hardening**:
  - Added `SteamInputSource` (`ModCapability.Steam` = `steam`) with bundled `.vdf` Action Manifest configurations for **Xbox 360 / Xbox One (`layout_xbox360.vdf` / `layout_xbox.vdf`), PS4, PS5 DualSense (`layout_ps5.vdf`, including Touchpad Click), Nintendo Switch Pro, and Steam Deck**, with post-`RunFrame` handle refresh and multi-slot brand probing.
  - Upgraded pure-managed `LegacyInputSource` (used outside Steam or when Steam Input is disabled) with per-slot 8-slot polling (`Joystick1..8Button`), empty/virtual-HID slot skipping (`SelectPreferredJoystickSlot`), keyboard `WASD`/Arrow axis masking, `AxisBaselineGuard` calibration on axes 6/7, Sony/Switch DirectInput button normalization, synchronized race-free keybind capture, and `LB/RB` page-scrolling in Options.
  - Note: Xbox / XInput controllers are hardware-verified on `v1.0.1+`; PlayStation / Switch / Steam Deck / DirectInput paths are compatibility-adapted inside the `v1.0.1+` no-native sandbox and perform best under Steam Input (or XInput wrappers such as DS4Windows).

### 简体中文
- **全面适配《深空当铺》`v1.0.1+` 安全沙盒（`ModScanner` v5 合规重构）并向下兼容 `v1.0.0.x`**：
  - 彻底移除官方已停用的 `native`、`reflection-external` 与 `files` 权限，清单仅保留合法的 `steam` 权限并通过 `ModScanner` v5（`0` 违规标记、`0` 淘汰权限拦截），同时将 `<GameVersions>` 更新为 `1.0` 以无缝覆盖 `1.0.0.x` 与 `1.0.1.x+`。
  - 贴图加载改用 `ModHelper.ReadModFileBytes` + 程序集内嵌 PNG 双通道兜底（确保 `OnEnable` 早期初始化时即可完整渲染 1.3 版 CRT 金属边框、动画光标与轮盘贴图），新增 `FontLoader` 字体就绪后自动刷新；跨模组窗口识别改为纯 UGUI 画布检测、`ItemContextHandler` 与 `NegociationUIManager` 翻页改用静态缓存反射，并以纯托管 `CustomEventHandler.GetButtonDown` / `StoreMagnifyingWindow.Update` 补丁替代 `user32.dll` 鼠标注入，兼顾老版本 Steam 分支不报 `MissingMethodException`。
  - 修复 `KeyBindGamepadPatch` 在 `v1.0.1+` 中读取 `CustomUIWindow` 带前缀选项 ID（`deep_space_gamepad_access:...`）与分区 ID 的问题，恢复“选项”菜单内的引导栏透明度/缩放/停靠实时预览与键标预设联动，并消除 `[CustomUI] Window 'game_options' has no element` 警告。
- **新增 `Steamworks.SteamInput` 原生输入通道 & 多手柄兼容与隔离加固**：
  - 内置 `SteamInput/` 官方动作清单（拆分 `layout_xbox360.vdf`、`layout_xbox.vdf`、`layout_ps.vdf`、`layout_ps5.vdf`、`layout_switch.vdf`、`layout_steamdeck.vdf` 独立配置），补充 `RunFrame()` 后延迟刷新动作句柄与多索引手柄品牌反查。
  - 加固纯托管 `LegacyInputSource` 兜底后端与改键捕获：支持按 1–8 号槽位独立轮询、自动跳过空槽与虚拟 HID 占位、隔离键盘方向键干扰、`AxisBaselineGuard` 6/7 轴防卡死、Sony/Switch DirectInput 按键规范化、同帧同步防错位改键捕获，以及选项界面 `LB/RB` 翻页支持（注：`v1.0.1+` 下已完整实机验证 Xbox/XInput 手柄；其余手柄在沙盒规范内做兼容适配，推荐配合 Steam 输入或 XInput 映射使用）。

---

## [1.3.1] - 2026-12-05

### English
- **PlayStation DualSense / DualShock 4 Adaptation & "Only R-Stick / R2 Work" Fix**:
  - Fixed Windows `winmm.dll` multi-port lock bug and added full `"Wireless Controller"` Bluetooth recognition, `(Z,R)`/`(U,V)` Bluetooth axis auto-swap, and centered-trigger idle calibration so PS4/PS5 controllers work reliably across ports without affecting Xbox controllers (even when an idle PS pad is also plugged in).
  - Added hardware brand auto-detection (automatically switches prompts to PlayStation icons on connect unless manually overridden) and Touchpad Click support mapped alongside `Share/Create` to toggle the Prompt Bar.
  - Hardened `HotSwitchCoordinator` and `InputActionManager` mouse interception so Steam Input desktop-template echoes (such as `R2` sending left-click) do not override `×`/`○` confirm or hide the Prompt Bar while active gamepad input is present, plus added automatic in-game detection & guidance when Steam's `WASD+Mouse` template hides the controller (`only R-Stick & R2 work`).
  - Added a **PlayStation Classic (`○` Confirm / `×` Cancel)** preset alongside **PlayStation Standard (`×` Confirm / `○` Cancel)**, crisp color-coded `[×][○][□][△]` icons on the Prompt Bar, and live dynamic compound prompt labels (`R2+×` / `R2+○`).
- **In-Game Prompt Bar Visibility & Options Live Preview**:
  - Fixed an issue where adjusting Prompt Bar Transparency (`prompt_bar_opacity`) and Scale (`prompt_bar_scale`) in Options showed no live preview before entering Gamepad Mode, and ensured connecting a controller activates the HUD bar immediately.

### 简体中文
- **PlayStation 手柄深度适配与“仅右摇杆/R2 有效”修复**：
  - 修复 Windows `winmm.dll` 多端口锁死、蓝牙模式 `"Wireless Controller"` 名称漏识别以及部分蓝牙驱动 `(Z,R)/(U,V)` 轴对互换与扳机静息校准问题；新增 Xbox 多手柄严格隔离，确保同时插着 PS 手柄也不会影响 Xbox 手柄的识别与键标。
  - 新增手柄品牌自动识别（接入 PS 手柄且未手动指定布局时自动切换至 PlayStation 键标）与 **触控板按压** 显隐引导栏支持（与 `Share/Create` 等效）。
  - 加固手柄/键鼠热切换防抖与 `InputActionManager` 鼠标点击屏蔽；若 Steam 默认的 `WASD+鼠标` 模板完全屏蔽了底层 PS 手柄（导致玩家只有右摇杆与 R2 有效），推左摇杆时会自动触发游戏内双行横幅提示，一键指导通过 `Shift+Tab` 切换手柄模板或禁用 Steam 输入。
  - 在标准 **`PlayStation (×确认 / ○取消)`** 之外，新增 **`PlayStation 经典日系 (○确认 / ×取消)`** 一键预设；为底栏实装高对比像素彩色 `[×][○][□][△]` 图标，并将 `R2+A` 等组合提示升级为随实际绑定动态显示。
- **游戏内引导栏显隐与设置实时预览修复**：
  - 修复此前未激活手柄模式时在设置中调节「引导栏透明度 / 缩放」屏幕上无实时预览的问题，接入实体手柄即刻亮起虚拟光标与底部引导栏。

---

## [1.3.0] - 2026-11-29

### English
- **PlayStation DualSense / DS4 & Controller Safety**:
  - Added native USB & Bluetooth HID support for Sony DualSense and DualShock 4 controllers, with automatic active-controller arbitration alongside Xbox and Steam Input.
  - Added immediate disconnect recovery so unplugging or controller sleep safely releases held items and restores the mouse cursor without locking input.
- **Smoother Cursor, Menu Protection & Default Sensitivity**:
  - Eliminated in-shop cursor stutter, removed double deadzone clipping, added velocity smoothing, and set the default cursor sensitivity to `650`.
  - Blocked background shop-floor item clicks while Options, Sort/Context submenus, dialogs, or tablets are open so `A` and `LB/RB` interact cleanly with the active window.
- **Shop-Floor Actions, Batch Move & Context Adaptation**:
  - Completed full item/fixture interaction, marquee box-selection, and batch carry across Storage, Display Shelf, and Trading Counter (`RT+A` counter quick-move, `LT+A` shelf quick-move).
  - Added D-Pad shop shortcuts (`↓` Call Next Customer, Hold `↑` Toggle Shutter with native blocked alert, `←` Tablet, `→` Collect Counter Items) that automatically revert to directional navigation inside menus.
  - Updated button prompts and actions across all 13 game contexts (Magnifier zoom on `X`, Negotiation Tablet interrogate on `X` / bargain on `Y` / page navigation on `LB/RB` & `LT/RT`).
- **Customizable HUD, Keybind Conflict Warnings & CRT Visual Polish**:
  - Added a left Lock/Unlock switch, drag-to-move grip, and quick-hide `×` button to the dynamic prompt bar, plus Options controls for `0%–80%` transparency (higher = more transparent), scale (`75%–125%`), dock presets, and dedicated `View` toggle hotkey.
  - Upgraded the 8-way radial wheel hub and notification banners to crisp CRT pixel visuals, and added automatic keybind conflict warnings when applying changes in Options.

### 简体中文
- **PS5 / PS4 手柄原生支持与断连保护**：
  - 新增索尼 DualSense / DualShock 4（USB 与蓝牙直连）原生识别，并与 Xbox / Steam Input 自动协调输入；手柄意外断连或休眠时自动安全归位物品并恢复鼠标，避免卡死。
- **光标顺滑度优化与菜单防穿透**：
  - 修复商店画面中移动光标的卡顿感，移除重复死区截断，默认光标灵敏度调整为 `650`；打开「选项」、整理子菜单或弹窗时不再误触下方物品。
- **店内快捷操作、批量搬运与全场景提示**：
  - 完善货架物品、档案箱、磁带机、垃圾桶点击交互，以及「长按 A 拉框选 + 再按 A 整批抓起跨区搬运」和 `RT+A` 送柜 / `LT+A` 上架快捷组合。
  - 新增店内十字键快捷营业（`↓` 摇铃叫客、长按 `↑` 开关卷帘门带原生受阻提示、`←` 平板、`→` 收回柜台物品），打开菜单或子面板时自动恢复方向步进。
  - 补全放大镜（`X` 切倍率）、议价平板（`X` 盘问、`Y` 砍价、`LB/RB` 与 `LT/RT` 翻页）等 13 种场景的真实按键联动与动态引导。
- **引导栏自由定位、改键冲突提示与轮盘视觉优化**：
  - 按键引导栏新增左侧锁定/解锁图标、解锁后自由拖动与右侧 `×` 隐藏；「选项」支持独立 `View` 显隐热键、`0%–80%` 透明度调节（数值越高越透明）、缩放及改键冲突提示。
  - 移除轮盘中心方框阴影并换装圆形 CRT 底盘与像素方向箭头，同步升级悬浮提示条边框样式。

---

## [1.2.0] - 2026-11-28

### English
- Added automatic English / Simplified Chinese switching across all mod menus, prompts, radial wheel slices, and binding labels (`en.csv` / `zh.csv`).
- Added CRT riveted prompt bar bezel, 8 pixel radial wheel icons, and animated cursor reticles.

### 简体中文
- 完善全界面简体中文 / 英文语言自适应，修复英文系统下部分设置项与提示未跟随切换的问题。
- 实装 CRT 金属质感引导栏边框、轮盘 8 枚功能像素图标与动态光标样式。

---

## [1.1.0] - 2026-11-26

### English
- Moved radial wheel trigger to `LS`, bound `RS` to open native Sort Menus, and refined `LB/RB` zone jumps and Right Stick scrolling.

### 简体中文
- 将八向轮盘调至左摇杆下压 `LS`，`RS` 一键呼出原生整理菜单，并优化 `LB/RB` 跨区跳转与右摇杆平滑滚动。

---

## [1.0.0] - 2026-11-24

### English
- Initial release featuring virtual cursor, Tap-to-Latch drag & drop, D-Pad stepping, and Options key rebinding.

### 简体中文
- 首个公开版本上线：虚拟光标、点按抓取拖拽、十字键网格步进与游戏「选项」内按键绑定。
