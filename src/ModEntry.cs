using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DeepSpaceGamepadAccess.Config;
using DeepSpaceGamepadAccess.Core;
using DeepSpaceGamepadAccess.Input;
using DeepSpaceGamepadAccess.Adapter;
using DeepSpaceGamepadAccess.UI;

namespace DeepSpaceGamepadAccess
{
    public class ModEntry : IMod
    {
        public static ModEntry? Instance { get; private set; }
        public static ModManifest? Manifest { get; private set; }
        private GameObject? _rootObj;

        public void Init(ModManifest manifest)
        {
            Instance = this;
            Manifest = manifest;
            GamepadSettings.Load();
            Debug.Log("[GamepadAccess] Mod initialized.");
            var names = UnityEngine.Input.GetJoystickNames();
            string joystickNames = names.Length > 0 ? string.Join("|", names) : "NONE";
            Debug.Log("[GamepadAccess] Init joystick names count=" + names.Length + "; names=" + joystickNames);

            RegisterGameOptions();
        }

        public void OnEnable()
        {
            Debug.Log("[GamepadAccess] Mod enabled.");
            VirtualMouseInputPatch.ApplyPatches();
            if (_rootObj == null)
            {
                _rootObj = new GameObject("[DeepSpaceGamepadAccess_Root]");
                UnityEngine.Object.DontDestroyOnLoad(_rootObj);
            }

            if (_rootObj.GetComponent<GamepadController>() == null) _rootObj.AddComponent<GamepadController>();
            if (_rootObj.GetComponent<VirtualCursorOverlay>() == null) _rootObj.AddComponent<VirtualCursorOverlay>();
            if (_rootObj.GetComponent<ContextPromptBar>() == null) _rootObj.AddComponent<ContextPromptBar>();
            if (_rootObj.GetComponent<RadialContextWheel>() == null) _rootObj.AddComponent<RadialContextWheel>();
            if (_rootObj.GetComponent<AdaptivePromptManager>() == null) _rootObj.AddComponent<AdaptivePromptManager>();
            if (_rootObj.GetComponent<SafetyReleaseWatcher>() == null) _rootObj.AddComponent<SafetyReleaseWatcher>();

            _rootObj.SetActive(true);
        }

        public void OnDisable()
        {
            Debug.Log("[GamepadAccess] Mod disabled.");
        }

        public static bool IsChinese
        {
            get
            {
                try
                {
                    string code = LocHelper.GetCurrentLocaleCode();
                    if (!string.IsNullOrEmpty(code))
                    {
                        return code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
                    }
                }
                catch { }
                return Application.systemLanguage == SystemLanguage.Chinese
                    || Application.systemLanguage == SystemLanguage.ChineseSimplified
                    || Application.systemLanguage == SystemLanguage.ChineseTraditional;
            }
        }

        private void RegisterGameOptions()
        {
            try
            {
                // 通过官方 ModHelper 注册原生模组设置与热键
                string modId = "deep_space_gamepad_access";
                string section = "gamepad_section";

                ModHelper.AddGameOptionSection(modId, section, () => {
                    bool zh = IsChinese;
                    return zh ? "【深空手柄通】原生操控与按键绑定" : "[Gamepad Access] Controls & Keybindings";
                });

                ModHelper.AddGameOptionDropdown(modId, section, "keymark_style",
                    () => (IsChinese)
                        ? "手柄键标风格" : "Controller Icon Style",
                    () => {
                        bool zh = IsChinese;
                        return new string[] {
                            zh ? "Xbox 标准布局 (A确认 / B取消)" : "Xbox Standard (A Confirm / B Cancel)",
                            zh ? "PlayStation 标准布局 (×确认 / ○取消)" : "PlayStation Standard (X Confirm / O Cancel)",
                            zh ? "Switch 掌机布局 (A确认 / B取消)" : "Switch Handheld (A Confirm / B Cancel)",
                            zh ? "PlayStation 经典日系 (○确认 / ×取消)" : "PlayStation Classic (O Confirm / X Cancel)"
                        };
                    },
                    () => (int)GamepadSettings.Instance.KeymarkStyle,
                    val => {
                        var style = Enum.IsDefined(typeof(KeymarkStyle), val) ? (KeymarkStyle)val : KeymarkStyle.Xbox;
                        bool switched = style != GamepadSettings.Instance.KeymarkStyle;
                        GamepadSettings.Instance.HasUserSelectedKeymarkStyle = true;
                        GamepadSettings.Instance.ApplyLayoutPreset(style);
                        GamepadSettings.Save();
                        if (GameOptionUIManager.Instance != null && GameOptionUIManager.Instance.IsOpen)
                        {
                            KeyBindGamepadPatch.SyncOptionsUIFromStyle(GameOptionUIManager.Instance, style, applyPreset: false);
                        }
                        if (switched && ControlProfileMapper.IsPlayStationStyle(style) && !GamepadController.IsHardwareConnected)
                        {
                            KeyBindGamepadPatch.NotifyPlayStationSteamHint(GameOptionUIManager.Instance);
                        }
                        AdaptivePromptManager.Instance?.RefreshPromptsImmediate();
                        ContextPromptBar.Instance?.RefreshImmediate();
                        RadialContextWheel.Instance?.RefreshLocalizedLabels();
                    },
                    () => (IsChinese)
                        ? "切换手柄类型与确认习惯（Xbox / PS ×确认 / PS ○确认 / Switch）。切换时自动套用推荐按键预设"
                        : "Switch controller brand & confirm habit (Xbox / PS X-Confirm / PS O-Confirm / Switch). Auto-applies recommended preset.");

                ModHelper.AddGameOptionToggle(modId, section, "steam_input_native",
                    () => (IsChinese)
                        ? "启用 Steam 原生输入信号 (SteamInput)" : "Enable Steam Input Native Backend",
                    () => GamepadSettings.Instance.EnableSteamInputNative,
                    val => {
                        GamepadSettings.Instance.EnableSteamInputNative = val;
                        GamepadSettings.Save();
                    },
                    () => (IsChinese)
                        ? "推荐开启：通过 Steam 原生输入接口读取双摇杆、模拟扳机与全型号手柄信号；非 Steam 环境自动回退纯托管适配"
                        : "Recommended: reads full dual sticks, analog triggers, and brand detection via Steam Input; auto-falls back when unavailable.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionGrabPlace",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation => "点按抓取与放置 [推荐 × 键]",
                                KeymarkStyle.PlayStationCircleConfirm => "点按抓取与放置 [推荐 ○ 键]",
                                KeymarkStyle.NintendoSwitch => "点按抓取与放置 [推荐 A 键 (右键)]",
                                _ => "点按抓取与放置 [推荐 A 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation => "Grab and Place [Rec X]",
                                KeymarkStyle.PlayStationCircleConfirm => "Grab and Place [Rec O]",
                                KeymarkStyle.NintendoSwitch => "Grab and Place [Rec A (Right)]",
                                _ => "Grab and Place [Rec A]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionGrabPlace,
                    k => { GamepadSettings.Instance.ActionGrabPlace = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "抓取物体或入槽放置，可在设置中直接按下手柄任意键改绑"
                        : "Grab object or place into slot. Press any gamepad button to rebind.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionCancelBack",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation => "取消与返回 [推荐 ○ 键]",
                                KeymarkStyle.PlayStationCircleConfirm => "取消与返回 [推荐 × 键]",
                                KeymarkStyle.NintendoSwitch => "取消与返回 [推荐 B 键 (下键)]",
                                _ => "取消与返回 [推荐 B 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation => "Cancel and Back [Rec O]",
                                KeymarkStyle.PlayStationCircleConfirm => "Cancel and Back [Rec X]",
                                KeymarkStyle.NintendoSwitch => "Cancel and Back [Rec B (Bottom)]",
                                _ => "Cancel and Back [Rec B]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionCancelBack,
                    k => { GamepadSettings.Instance.ActionCancelBack = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "取消抓取或关闭当前弹窗"
                        : "Cancel grabbing or close current window.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionRotateCW",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "顺时针旋转 [推荐 □ 键]",
                                KeymarkStyle.NintendoSwitch => "顺时针旋转 [推荐 Y 键 (左键)]",
                                _ => "顺时针旋转 [推荐 X 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "Rotate CW [Rec Square]",
                                KeymarkStyle.NintendoSwitch => "Rotate CW [Rec Y (Left)]",
                                _ => "Rotate CW [Rec X]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionRotateCW,
                    k => { GamepadSettings.Instance.ActionRotateCW = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "抓取中顺时针旋转物体 90 度"
                        : "Rotate grabbed item 90 degrees clockwise.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionFlip",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "水平翻转 [推荐 △ 键]",
                                KeymarkStyle.NintendoSwitch => "水平翻转 [推荐 X 键 (上键)]",
                                _ => "水平翻转 [推荐 Y 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "Flip Horizontal [Rec Triangle]",
                                KeymarkStyle.NintendoSwitch => "Flip Horizontal [Rec X (Top)]",
                                _ => "Flip Horizontal [Rec Y]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionFlip,
                    k => { GamepadSettings.Instance.ActionFlip = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "抓取中水平镜像翻转物体"
                        : "Flip grabbed item horizontally.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionRadialWheel",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "情景极速轮盘 [推荐 L3 键]",
                                KeymarkStyle.NintendoSwitch => "情景极速轮盘 [推荐 LS 键]",
                                _ => "情景极速轮盘 [推荐 LS 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "Radial Wheel [Rec L3]",
                                KeymarkStyle.NintendoSwitch => "Radial Wheel [Rec LS]",
                                _ => "Radial Wheel [Rec LS]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionRadialWheel,
                    k => { GamepadSettings.Instance.ActionRadialWheel = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "店内按下呼出 8 向极速跳转情景轮盘（松手不取消，推左摇杆选区）"
                        : "Press in shop to toggle open the 8-way radial context wheel.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionJumpPrev",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "区域瞬移前切 [推荐 L1 键]",
                                KeymarkStyle.NintendoSwitch => "区域瞬移前切 [推荐 L 键]",
                                _ => "区域瞬移前切 [推荐 LB 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "Jump Area Prev [Rec L1]",
                                KeymarkStyle.NintendoSwitch => "Jump Area Prev [Rec L]",
                                _ => "Jump Area Prev [Rec LB]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionJumpPrev,
                    k => { GamepadSettings.Instance.ActionJumpPrev = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "在柜台、货架、背包之间快速切换光标位置"
                        : "Jump cursor between counter, showcase, and inventory.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionJumpNext",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "区域瞬移后切 [推荐 R1 键]",
                                KeymarkStyle.NintendoSwitch => "区域瞬移后切 [推荐 R 键]",
                                _ => "区域瞬移后切 [推荐 RB 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "Jump Area Next [Rec R1]",
                                KeymarkStyle.NintendoSwitch => "Jump Area Next [Rec R]",
                                _ => "Jump Area Next [Rec RB]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionJumpNext,
                    k => { GamepadSettings.Instance.ActionJumpNext = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "在柜台、货架、背包之间快速切换光标位置"
                        : "Jump cursor between counter, showcase, and inventory.");

                ModHelper.AddGameOptionSlider(modId, section, "sensitivity",
                    () => (IsChinese)
                        ? "虚拟光标灵敏度" : "Cursor Sensitivity",
                    () => GamepadSettings.Instance.BaseSpeed,
                    val => { GamepadSettings.Instance.BaseSpeed = val; GamepadSettings.Save(); },
                    200f, 2000f, true,
                    () => (IsChinese)
                        ? "调整手柄虚拟光标在屏幕上的最大移动速度"
                        : "Adjust maximum virtual cursor movement speed on screen.");

                ModHelper.AddGameOptionSlider(modId, section, "deadzone",
                    () => (IsChinese)
                        ? "摇杆漂移死区" : "Stick Deadzone",
                    () => GamepadSettings.Instance.Deadzone * 100f,
                    val => { GamepadSettings.Instance.Deadzone = val / 100f; GamepadSettings.Save(); },
                    5f, 40f, true,
                    () => (IsChinese)
                        ? "过滤摇杆物理磨损漂移的初始盲区百分比"
                        : "Deadzone percentage to prevent analog stick drift.");

                ModHelper.AddGameOptionSlider(modId, section, "snap_strength",
                    () => (IsChinese)
                        ? "智能磁吸对齐强度" : "Magnetic Snap Strength",
                    () => GamepadSettings.Instance.SnapStrength * 100f,
                    val => { GamepadSettings.Instance.SnapStrength = val / 100f; GamepadSettings.Save(); },
                    0f, 100f, true,
                    () => (IsChinese)
                        ? "靠近按钮与物品中心时的减速阻尼与自动对齐拉力"
                        : "Damping and magnetic pull strength when approaching interactive elements.");

                ModHelper.AddGameOptionToggle(modId, section, "drag_tap_latch",
                    () => (IsChinese)
                        ? "点按抓取模式 (无障碍锁定)" : "Tap-to-Latch Mode (Accessibility)",
                    () => GamepadSettings.Instance.DragMode == DragMode.TapToLatch,
                    val => { GamepadSettings.Instance.DragMode = val ? DragMode.TapToLatch : DragMode.HoldToDrag; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "开启后单按确认键抓取，单按确认键放置，无需全程按住；关闭则为长按拖拽"
                        : "Tap once to grab and tap again to place without holding buttons continuously.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ToggleModKey",
                    () => (IsChinese)
                        ? "手柄输入接管总开关热键" : "Gamepad Takeover Toggle Hotkey",
                    () => GamepadSettings.Instance.ToggleModKey,
                    k => { GamepadSettings.Instance.ToggleModKey = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "快捷启用或暂停手柄虚拟输入接管"
                        : "Quickly toggle gamepad input takeover.");

                ModHelper.AddGameOptionDropdown(modId, section, "dpad_shop_mode",
                    () => (IsChinese)
                        ? "店内十字键模式" : "In-Shop D-Pad Mode",
                    () => (IsChinese)
                        ? new string[] {
                            "营业快捷键 (↓叫客 / 长按↑关开店 / ←平板 / →收货)",
                            "网格跳格导航 (纯方向键移动光标)"
                        }
                        : new string[] {
                            "Shop Shortcuts (Down=Bell / Hold Up=Open-Close / Left=Tablet / Right=Transfer)",
                            "Grid Navigation (Directional cursor stepping)"
                        },
                    () => (int)GamepadSettings.Instance.DPadShopMode,
                    val => {
                        GamepadSettings.Instance.DPadShopMode = Enum.IsDefined(typeof(DPadShopMode), val) ? (DPadShopMode)val : DPadShopMode.ShopShortcuts;
                        GamepadSettings.Save();
                        ContextPromptBar.Instance?.RefreshImmediate();
                    },
                    () => (IsChinese)
                        ? "开启「营业快捷键」后，在店铺桌面无弹窗状态下可直接用 ↓ 摇铃呼叫下一位顾客；打开菜单/弹窗时会自动恢复方向导航"
                        : "In Shop Shortcuts mode, D-Pad Down rings the bell on the shop floor while automatically reverting to menu navigation inside panels and popups.");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionCallNextCustomer",
                    () => (IsChinese)
                        ? "呼叫下一位顾客热键 [默认 ↓]" : "Call Next Customer [Rec D-Down]",
                    () => GamepadSettings.Instance.ActionCallNextCustomer,
                    k => { GamepadSettings.Instance.ActionCallNextCustomer = k; GamepadSettings.Save(); AdaptivePromptManager.Instance?.RefreshPromptsImmediate(); },
                    () => (IsChinese)
                        ? "在店内一键摇铃/请下一位顾客；即使切换回网格导航也可改绑至其余空闲手柄按键"
                        : "Ring the service bell to dismiss or call the next customer in the shop.");

                ModHelper.AddGameOptionToggle(modId, section, "prompt_bar_visible",
                    () => (IsChinese)
                        ? "显示底部按键引导栏" : "Show Prompt Bar HUD",
                    () => GamepadSettings.Instance.ShowPromptBar,
                    val => {
                        GamepadSettings.Instance.ShowPromptBar = val;
                        GamepadSettings.Save();
                        ContextPromptBar.Instance?.SyncSettingsChanged();
                    },
                    () => (IsChinese)
                        ? "隐藏或显示画面上的手柄动态按键引导栏（关闭后不会遮挡任何区域）"
                        : "Show or hide the floating dynamic controller prompt bar.");

                ModHelper.AddGameOptionDropdown(modId, section, "prompt_bar_position",
                    () => (IsChinese)
                        ? "引导栏停靠位置" : "Prompt Bar Dock Position",
                    () => (IsChinese)
                        ? new string[] { "底部居中 (默认)", "顶部居中", "左上角", "右上角", "左下角", "右下角", "自由拖动位置" }
                        : new string[] { "Bottom Center (Default)", "Top Center", "Top Left", "Top Right", "Bottom Left", "Bottom Right", "Custom Drag Position" },
                    () => (int)GamepadSettings.Instance.PromptBarPosition,
                    val => {
                        GamepadSettings.Instance.PromptBarPosition = Enum.IsDefined(typeof(PromptBarDockPreset), val)
                            ? (PromptBarDockPreset)val
                            : PromptBarDockPreset.BottomCenter;
                        GamepadSettings.Save();
                        ContextPromptBar.Instance?.SyncSettingsChanged(snapPositionImmediately: true);
                    },
                    () => (IsChinese)
                        ? "快速停靠到画面任意边缘避开物品栏；也可以直接按住引导栏左侧拖手或空白处自由拖动"
                        : "Dock the prompt bar to any screen edge, or grab its left grip to drag it anywhere freely.");

                ModHelper.AddGameOptionToggle(modId, section, "prompt_bar_locked",
                    () => (IsChinese)
                        ? "锁定引导栏位置" : "Lock Prompt Bar Position",
                    () => GamepadSettings.Instance.PromptBarLocked,
                    val => {
                        GamepadSettings.Instance.PromptBarLocked = val;
                        GamepadSettings.Save();
                        ContextPromptBar.Instance?.SyncSettingsChanged();
                    },
                    () => (IsChinese)
                        ? "锁定后防止误拖引导栏；关闭此项或点击引导栏左侧锁图标即可自由拖动"
                        : "Prevent accidental dragging when locked; toggle off or click the lock icon to move freely.");

                ModHelper.AddGameOptionSlider(modId, section, "prompt_bar_opacity",
                    () => (IsChinese)
                        ? "引导栏透明度 (%)" : "Prompt Bar Transparency (%)",
                    () => Mathf.Round((1f - Mathf.Clamp(GamepadSettings.Instance.PromptBarOpacity, 0.20f, 1.00f)) * 100f),
                    val => {
                        GamepadSettings.Instance.PromptBarOpacity = Mathf.Clamp(1f - (val / 100f), 0.20f, 1.00f);
                        GamepadSettings.Save();
                        ContextPromptBar.Instance?.SyncSettingsChanged();
                    },
                    0f, 80f, true,
                    () => (IsChinese)
                        ? "调节引导栏的透明程度（0% = 完全不透明，80% = 最高透明度，数值越高越透明）"
                        : "Adjust prompt bar transparency (0% = solid opaque, 80% = most transparent).");

                ModHelper.AddGameOptionSlider(modId, section, "prompt_bar_scale",
                    () => (IsChinese)
                        ? "引导栏缩放比例 (%)" : "Prompt Bar Scale (%)",
                    () => GamepadSettings.Instance.PromptBarScale * 100f,
                    val => {
                        GamepadSettings.Instance.PromptBarScale = Mathf.Clamp(val / 100f, 0.75f, 1.25f);
                        GamepadSettings.Save();
                        ContextPromptBar.Instance?.SyncSettingsChanged();
                    },
                    75f, 125f, true,
                    () => (IsChinese)
                        ? "微调手柄引导栏的整体视觉尺寸（75% ~ 125%）"
                        : "Scale the floating controller prompt bar size (75% - 125%).");

                ModHelper.AddGameOptionKeyBind(modId, section, "ActionTogglePromptBar",
                    () => {
                        bool zh = IsChinese;
                        var s = GamepadSettings.Instance.KeymarkStyle;
                        if (zh)
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "引导栏显隐快捷键 [推荐 Share/触控板]",
                                KeymarkStyle.NintendoSwitch => "引导栏显隐快捷键 [推荐 - 键]",
                                _ => "引导栏显隐快捷键 [推荐 View 键]"
                            };
                        }
                        else
                        {
                            return s switch
                            {
                                KeymarkStyle.PlayStation or KeymarkStyle.PlayStationCircleConfirm => "Toggle Prompt Bar [Rec Share/Touchpad]",
                                KeymarkStyle.NintendoSwitch => "Toggle Prompt Bar [Rec -]",
                                _ => "Toggle Prompt Bar [Rec View]"
                            };
                        }
                    },
                    () => GamepadSettings.Instance.ActionTogglePromptBar,
                    k => { GamepadSettings.Instance.ActionTogglePromptBar = k; GamepadSettings.Save(); },
                    () => (IsChinese)
                        ? "在任意界面一键显示或隐藏浮动按键引导栏（与 LS 轮盘不冲突）"
                        : "Toggle the floating prompt bar anywhere without conflicting with LS radial wheel.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] RegisterGameOptions failed: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 全局手柄主循环帧控制器
    /// </summary>
    public class GamepadController : MonoBehaviour
    {
        private static readonly MethodInfo? _windowsCloseLastMethod =
            typeof(WindowsHandler).GetMethod("CloseLastClosableWindows", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static int _lastModCloseFrame = -1;
        private static int _cachedTopModCanvasFrame = -1;
        private static Canvas? _cachedTopModCanvas;
        private static int _lastModTabIdx = 0;

        public static bool IsHardwareConnected { get; private set; }
        public static string ActiveDeviceName { get; private set; } = "None";

        private IGamepadHardwareSource _hardwareSource = new CompositeGamepadSource();
        private GamepadState _gamepadState = new GamepadState();
        private CursorPhysicsEngine _physics = new CursorPhysicsEngine();
        private DragLatchStateMachine _stateMachine = new DragLatchStateMachine();
        private GameNavigationBridge _bridge = new GameNavigationBridge();
        private HotSwitchCoordinator _hotSwitch = new HotSwitchCoordinator();
        private ControlProfileMapper _mapper = new ControlProfileMapper();

        // 维持完整帧周期的脉冲按键状态，彻底杜绝单帧内清零导致的 UI 事件丢包
        private bool _mouse0DownActive;
        private bool _mouse0UpActive;
        private bool _mouse1DownActive;
        private bool _mouse1UpActive;
        private bool _isNativeLeftClickHeld;
        private bool _isVirtualBoxSelecting;
        private bool _isBatchGroupDragging;
        private float _grabStartedAt = -10f;
        private Vector2 _grabStartedPos;
        private bool _hasMovedSignificantlyWhileHoldingA;
        private bool _manualDisabled;
        private int _pendingLatchNudgeFrames;
        private float _wheelOpenedAt = -10f;
        private NavigationDirection? _dpadHeldDir;
        private float _dpadNextRepeatTime;
        private float _dpadUpHoldSeconds;
        private bool _dpadUpHoldTriggered;
        private bool _wasControllerConnected;
        private int _disconnectGraceFrames;
        private DetectedControllerBrand _lastDetectedBrand = DetectedControllerBrand.Unknown;
        private float _lastSteamKbmTrapHintTime = -60f;
        private int _steamKbmTrapCount = 0;
        private float _wasdWindowStartTime = -10f;
        private int _unboundWasdTaps = 0;
        private int _lastCapturePollFrame = -1;

        private void Awake()
        {
            KeyBindGamepadPatch.PollNormalizedCaptureEdges = PollCaptureEdgesForPatch;
            KeyBindGamepadPatch.IsNormalizedControllerConnected = () => !_manualDisabled && _hardwareSource.IsConnected;
        }

        private GamepadButton PollCaptureEdgesForPatch()
        {
            if (_manualDisabled) return GamepadButton.None;
            int frame = Time.frameCount;
            if (_lastCapturePollFrame != frame)
            {
                _lastCapturePollFrame = frame;
                _hardwareSource.Poll(out var capButtons, out var capLs, out var capRs, out float capLt, out float capRt);
                _gamepadState.Update(capButtons, capLs, capRs, capLt, capRt);
                KeyBindGamepadPatch.LatestXInputPressedEdges = _gamepadState.ButtonsPressed;
            }
            return KeyBindGamepadPatch.LatestXInputPressedEdges;
        }

        private void Start()
        {
            _physics.SetScreenBounds(Screen.width, Screen.height);
            RadialContextWheel.CenterCursorAction = () =>
            {
                _physics.ResetPosition(Screen.width * 0.5f, Screen.height * 0.5f);
                var centerPos = new Vector2(_physics.Position.X, _physics.Position.Y);
                VirtualBaseInput.VirtualPosition = centerPos;
                _hotSwitch.NotifyVirtualCursorSynced(centerPos);
            };
            RadialContextWheel.JumpToAnchorAction = anchor =>
            {
                var targetPos = _bridge.GetAnchorPosition(anchor);
                if (targetPos.HasValue)
                {
                    _physics.Position = targetPos.Value;
                    var vPos = new Vector2((float)targetPos.Value.X, (float)targetPos.Value.Y);
                    VirtualBaseInput.VirtualPosition = vPos;
                    _hotSwitch.NotifyVirtualCursorSynced(vPos);
                    if (_isBatchGroupDragging || _bridge.IsGroupDraggingItems())
                    {
                        _bridge.SyncGroupDragVisualToCursor();
                    }
                    else if (_stateMachine.IsDragging || _bridge.IsHoldingItem())
                    {
                        _bridge.SyncDraggedItemVisualToCursor();
                    }
                }
            };
            RadialContextWheel.ToggleMagnifyAction = () => _bridge.ToggleMagnifyingMode();

            // 连接状态机回调与游戏桥接（纯托管虚拟鼠标状态 + TryStartDrag，零 native 依赖）
            _stateMachine.StartDragAction = () => {
                var vPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
                VirtualBaseInput.VirtualPosition = vPos;
                _hotSwitch.NotifyVirtualCursorSynced(vPos);
                _hotSwitch.NotifyNativeMouseInjected();

                VirtualBaseInput.VirtualMouse0Held = true;
                bool started = _bridge.TryStartDrag();
                if (!started)
                {
                    VirtualBaseInput.VirtualMouse0Held = false;
                    _pendingLatchNudgeFrames = 0;
                    _stateMachine.ForceSafetyRelease();
                    return;
                }

                _pendingLatchNudgeFrames = 0;
                _grabStartedAt = Time.unscaledTime;
                _grabStartedPos = vPos;
                _hasMovedSignificantlyWhileHoldingA = false;
                Debug.Log("[GamepadAccess] Action=Grab; state=Latched");
            };

            _stateMachine.EndDragAction = () => {
                _pendingLatchNudgeFrames = 0;
                Debug.Log("[GamepadAccess] Action=Place; state=Idle");
                if (_bridge.IsHoldingItem())
                {
                    // 先保持 VirtualMouse0Held=true 与精确 VirtualPosition 执行 TryEndDrag(false) 完成入槽，随后再松开左键
                    _bridge.TryEndDrag(false);
                }
                _hotSwitch.NotifyNativeMouseInjected();
                VirtualBaseInput.VirtualMouse0Held = false;
                VirtualBaseInput.VirtualMouse0Up = true;
                _mouse0UpActive = true;
                _isNativeLeftClickHeld = false;
            };

            _stateMachine.CancelDragAction = () => {
                _pendingLatchNudgeFrames = 0;
                Debug.Log("[GamepadAccess] Action=Cancel; state=Idle");
                if (_bridge.IsHoldingItem())
                {
                    _bridge.TryEndDrag(true);
                    _bridge.CancelHeldItem();
                }
                _hotSwitch.NotifyNativeMouseInjected();
                VirtualBaseInput.VirtualMouse0Held = false;
                VirtualBaseInput.VirtualMouse0Up = true;
                _mouse0UpActive = true;
                _isNativeLeftClickHeld = false;
            };

            _stateMachine.RotateCWAction = () => {
                _bridge.RotateHeldItemCW();
            };

            _stateMachine.FlipAction = () => {
                _bridge.FlipHeldItem();
            };

            if (SafetyReleaseWatcher.Instance != null)
            {
                SafetyReleaseWatcher.Instance.StateMachine = _stateMachine;
                SafetyReleaseWatcher.Instance.OnSafetyReleaseAction = ReleaseHeldVirtualLeftMouse;
            }

            _hotSwitch.OnModeChanged += OnInputModeChanged;
        }

        private void ReleaseHeldVirtualLeftMouse()
        {
            _pendingLatchNudgeFrames = 0;
            _isVirtualBoxSelecting = false;
            _isBatchGroupDragging = false;
            _hasMovedSignificantlyWhileHoldingA = false;
            _isNativeLeftClickHeld = false;
            VirtualBaseInput.VirtualMouse0Held = false;
            if (!Application.isFocused || _manualDisabled || !_hotSwitch.IsGamepadMode)
            {
                Cursor.visible = true;
            }
        }

        private void OnDestroy()
        {
            IsHardwareConnected = false;
            ActiveDeviceName = "None";
            KeyBindGamepadPatch.PollNormalizedCaptureEdges = null;
            KeyBindGamepadPatch.IsNormalizedControllerConnected = null;
            ReleaseHeldVirtualLeftMouse();
            Cursor.visible = true;
            _hotSwitch.OnModeChanged -= OnInputModeChanged;
            RadialContextWheel.CenterCursorAction = null;
            RadialContextWheel.JumpToAnchorAction = null;
            RadialContextWheel.ToggleMagnifyAction = null;
        }

        private static bool IsUnboundMovementKeyDown(KeyCode key)
        {
            if (!UnityEngine.Input.GetKeyDown(key)) return false;
            try
            {
                var bindings = KeyBindHelper.Bindings;
                if (bindings != null)
                {
                    for (int i = 0; i < bindings.Count; i++)
                    {
                        if (KeyBindHelper.Get(bindings[i].id) == key) return false;
                    }
                }
            }
            catch { }
            return true;
        }

        private void CheckSteamWasdMouseTrap()
        {
            if (_steamKbmTrapCount >= 2 || _hotSwitch.IsTyping()) return;
            try
            {
                if (KeyBindHelper.IsCapturing) return;
            }
            catch { }

            if (Time.unscaledTime - _lastSteamKbmTrapHintTime < 35f) return;

            bool tap = IsUnboundMovementKeyDown(KeyCode.W) ||
                       IsUnboundMovementKeyDown(KeyCode.A) ||
                       IsUnboundMovementKeyDown(KeyCode.D);
            if (!tap) return;

            if (Time.unscaledTime - _wasdWindowStartTime > 2.0f)
            {
                _wasdWindowStartTime = Time.unscaledTime;
                _unboundWasdTaps = 1;
                return;
            }

            _unboundWasdTaps++;
            if (_unboundWasdTaps < 3) return;

            _unboundWasdTaps = 0;
            _lastSteamKbmTrapHintTime = Time.unscaledTime;
            _steamKbmTrapCount++;

            string msg = ModEntry.IsChinese
                ? "检测到 Steam 可能将手柄映射成了桌面键鼠模板\n建议在 Steam 库右键游戏 → 属性 → 控制器 → 开启「Steam 输入」并按 Shift+Tab 选「深空手柄通」/「手柄」布局"
                : "Steam may have mapped your controller to Mouse+WASD\nSet Steam Properties -> Controller -> Enable Steam Input and choose the Gamepad layout in Shift+Tab";
            ContextPromptBar.Instance?.ShowToast(msg, 8.0f, isWarning: true);
            Debug.LogWarning("[GamepadAccess] Steam Desktop WASD+Mouse mapping suspected while no hardware controller is exposed.");
        }

        private void TryAutoSelectControllerStyle(bool showNotice)
        {
            if (_hardwareSource is not CompositeGamepadSource comp || !comp.IsConnected) return;

            var brand = comp.DetectedBrand;
            if (brand == _lastDetectedBrand) return;
            _lastDetectedBrand = brand;

            if (GamepadSettings.Instance.HasUserSelectedKeymarkStyle) return;

            KeymarkStyle? targetStyle = brand switch
            {
                DetectedControllerBrand.PlayStation when !ControlProfileMapper.IsPlayStationStyle(GamepadSettings.Instance.KeymarkStyle) => KeymarkStyle.PlayStation,
                DetectedControllerBrand.NintendoSwitch when GamepadSettings.Instance.KeymarkStyle != KeymarkStyle.NintendoSwitch => KeymarkStyle.NintendoSwitch,
                _ => null
            };
            if (!targetStyle.HasValue) return;

            GamepadSettings.Instance.ApplyLayoutPreset(targetStyle.Value);
            GamepadSettings.Save();
            if (GameOptionUIManager.Instance != null && GameOptionUIManager.Instance.IsOpen)
            {
                KeyBindGamepadPatch.SyncOptionsUIFromStyle(GameOptionUIManager.Instance, targetStyle.Value, applyPreset: false);
            }
            AdaptivePromptManager.Instance?.RefreshPromptsImmediate();
            ContextPromptBar.Instance?.RefreshImmediate();
            RadialContextWheel.Instance?.RefreshLocalizedLabels();

            if (showNotice)
            {
                string msg = targetStyle.Value == KeymarkStyle.PlayStation
                    ? (ModEntry.IsChinese ? "已识别 PlayStation 手柄：自动切换 [×] 确认 / [○] 取消" : "PlayStation controller detected: switched to [X] Confirm / [O] Cancel")
                    : (ModEntry.IsChinese ? "已识别 Switch 手柄：自动切换 [A] 确认 / [B] 取消" : "Switch controller detected: switched to [A] Confirm / [B] Cancel");
                ContextPromptBar.Instance?.ShowToast(msg, 3.0f);
            }
        }

        private void OnInputModeChanged(bool isGamepad)
        {
            VirtualCursorOverlay.Instance?.SetVisible(isGamepad);
            ContextPromptBar.Instance?.SetVisible(isGamepad);
            AdaptivePromptManager.Instance?.SetInputMode(isGamepad);
            Cursor.visible = !isGamepad;
            if (!isGamepad)
            {
                if (_bridge.IsGroupDraggingItems())
                {
                    _bridge.TryEndGroupDrag(cancelled: true);
                }
                ReleaseHeldVirtualLeftMouse();
                _stateMachine.ForceSafetyRelease();
            }
        }

        private void LateUpdate()
        {
            if (!_manualDisabled && _hotSwitch.IsGamepadMode && Application.isFocused)
            {
                bool typing = false;
                try { typing = KeyBindHelper.IsCapturing || StoreUIManager.IsAnyTyping(); } catch { }
                if (!typing && Cursor.visible)
                {
                    Cursor.visible = false;
                }
            }
        }

        private bool TryDetectGameWindow()
        {
            try
            {
                return EmporiumEntry.Instance != null && EmporiumEntry.Instance.gameObject.activeInHierarchy;
            }
            catch
            {
                return false;
            }
        }

        private bool TryDetectModWindow() => IsAnyModTerminalOpen();

        private void Update()
        {
            // 全局激活手柄：在主菜单、暂停界面、柜台全天经营与所有模组终端均生效，仅在窗口失焦或按键改绑采集时避让
            if (!Application.isFocused)
            {
                return;
            }

            if (GamepadSettings.Instance.ToggleModKey != KeyCode.None &&
                UnityEngine.Input.GetKeyDown(GamepadSettings.Instance.ToggleModKey))
            {
                _manualDisabled = !_manualDisabled;
                if (_manualDisabled && _hotSwitch.IsGamepadMode)
                {
                    OnInputModeChanged(false);
                }
            }
            if (_manualDisabled) return;

            try
            {
                if (KeyBindHelper.IsCapturing)
                {
                    PollCaptureEdgesForPatch();
                    KeyBindGamepadPatch.SuppressLegacyJoystickKeysDuringCapture = _hardwareSource.IsConnected;
                    Cursor.visible = true;
                    return;
                }
                KeyBindGamepadPatch.LatestXInputPressedEdges = GamepadButton.None;
                KeyBindGamepadPatch.SuppressLegacyJoystickKeysDuringCapture = false;
            }
            catch { }

            // 帧首：清理上一帧产生的单帧脉冲信号，确保其在上一帧经历了完整的渲染与 UI 轮询
            if (_mouse0DownActive)
            {
                VirtualBaseInput.VirtualMouse0Down = false;
                _mouse0DownActive = false;
            }
            if (_mouse0UpActive)
            {
                VirtualBaseInput.VirtualMouse0Up = false;
                _mouse0UpActive = false;
            }
            if (_mouse1DownActive)
            {
                VirtualBaseInput.VirtualMouse1Down = false;
                _mouse1DownActive = false;
            }
            if (_mouse1UpActive)
            {
                VirtualBaseInput.VirtualMouse1Up = false;
                _mouse1UpActive = false;
            }

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.1f) dt = 0.016f;

            VirtualMouseInputPatch.EnsureBaseInputInjected();

            // 1. 轮询手柄硬件
            _hardwareSource.Poll(out var buttons, out var leftStick, out var rightStick, out float lt, out float rt);
            _gamepadState.Update(buttons, leftStick, rightStick, lt, rt);

            // 1.5 手柄断开连接实时自愈保护：若在手柄接管态发生断连，立刻释放所有拖拽/左键状态并无损退回键鼠，严防卡死
            bool isControllerConnected = _hardwareSource.IsConnected;
            IsHardwareConnected = isControllerConnected;
            ActiveDeviceName = isControllerConnected ? _hardwareSource.DeviceName : "None";
            if (isControllerConnected)
            {
                _disconnectGraceFrames = 0;
                if (!_wasControllerConnected)
                {
                    _wasControllerConnected = true;
                    _gamepadState.Reset();
                    _mapper.ResetToggles();
                    TryAutoSelectControllerStyle(showNotice: true);
                    if (!_hotSwitch.IsTyping())
                    {
                        _hotSwitch.ForceGamepadMode();
                    }
                }
                else
                {
                    TryAutoSelectControllerStyle(showNotice: true);
                }
            }
            else
            {
                if (_wasControllerConnected)
                {
                    _disconnectGraceFrames++;
                    if (_disconnectGraceFrames >= 2)
                    {
                        _wasControllerConnected = false;
                        _disconnectGraceFrames = 0;
                        _lastDetectedBrand = DetectedControllerBrand.Unknown;
                        _pendingLatchNudgeFrames = 0;
                        _dpadUpHoldSeconds = 0f;
                        _dpadUpHoldTriggered = false;
                        VirtualCursorOverlay.Instance?.SetHoldProgress(0f);
                        ContextPromptBar.Instance?.EndDrag();
                        if (_stateMachine.IsDragging)
                        {
                            _bridge.TryEndDrag(true);
                            _bridge.CancelHeldItem();
                            _stateMachine.ForceSafetyRelease();
                        }
                        if (_isBatchGroupDragging || _bridge.IsGroupDraggingItems())
                        {
                            _bridge.TryEndGroupDrag(true);
                        }
                        ReleaseHeldVirtualLeftMouse();
                        RadialContextWheel.Instance?.CancelClose();
                        _gamepadState.Reset();
                        _mapper.ResetToggles();
                        _hotSwitch.SuppressNativeMouseCheck = false;
                        _hotSwitch.ForceMouseMode();
                        Cursor.visible = true;
                        Debug.Log("[GamepadAccess] Controller disconnected; safely restored mouse & released active latches.");
                        return;
                    }
                }
                else
                {
                    CheckSteamWasdMouseTrap();
                }
            }

            // 防止自身注入的 OS 左键或虚拟拖拽/框选/引导栏拖动被热切换误判为玩家切回物理鼠标
            _hotSwitch.SuppressNativeMouseCheck =
                _stateMachine.IsDragging || _isBatchGroupDragging || _isVirtualBoxSelecting ||
                (ContextPromptBar.Instance != null && ContextPromptBar.Instance.IsDraggingBar) ||
                _isNativeLeftClickHeld || _pendingLatchNudgeFrames > 0;

            bool hasValidGamepadInput =
                leftStick.Magnitude > GamepadSettings.Instance.Deadzone ||
                rightStick.Magnitude > GamepadSettings.Instance.Deadzone ||
                buttons != GamepadButton.None;

            if (hasValidGamepadInput && !_hotSwitch.IsTyping())
            {
                _hotSwitch.ForceGamepadMode();
            }
            else
            {
                _hotSwitch.CheckSwitch(leftStick, rightStick, buttons, GamepadSettings.Instance.Deadzone);
            }

            if (!_hotSwitch.IsGamepadMode)
            {
                // 处于物理键鼠模式，不注入虚拟输入
                return;
            }

            // 隐藏硬件系统鼠标，并兜底确保虚拟光标与提示栏可见（防止画布切换或误切恢复后处于盲摸状态）
            if (Cursor.visible && !_hotSwitch.IsTyping())
            {
                Cursor.visible = false;
            }
            if (VirtualCursorOverlay.Instance != null && !VirtualCursorOverlay.Instance.IsVisible &&
                !(RadialContextWheel.Instance != null && RadialContextWheel.Instance.IsOpen))
            {
                VirtualCursorOverlay.Instance.SetVisible(true);
                ContextPromptBar.Instance?.SetVisible(true);
            }

            bool inShopContextForWheel = TryDetectGameWindow() && !IsAnyModTerminalOpen() &&
                                         !_bridge.IsOptionsOpen() && !_bridge.IsPriorityConfirmOrEscapeOpen();
            var wheelKeyBtn = MapKeyCodeToGamepadButton(GamepadSettings.Instance.ActionRadialWheel);
            if (wheelKeyBtn == GamepadButton.None && GamepadSettings.Instance.ActionRadialWheel == KeyCode.None)
            {
                wheelKeyBtn = GamepadButton.LS;
            }

            // 3. 8 向情景轮盘（仅在店内无系统弹窗时有效；默认 LS 开关式触发，不与 View 引导栏显隐冲突）
            bool wheelBtnPressed = IsActionPressed(GamepadSettings.Instance.ActionRadialWheel, GamepadButton.LS);

            if (wheelBtnPressed)
            {
                if (RadialContextWheel.Instance != null && RadialContextWheel.Instance.IsOpen)
                {
                    if (RadialContextWheel.Instance.SelectedSector >= 0)
                    {
                        RadialContextWheel.Instance.CloseAndExecute();
                        var jumpPos = new Vector2(_physics.Position.X, _physics.Position.Y);
                        VirtualCursorOverlay.Instance?.UpdateCursor(_physics.Position, _stateMachine.CurrentState);
                        _hotSwitch.NotifyVirtualCursorSynced(jumpPos);
                    }
                    else
                    {
                        RadialContextWheel.Instance.CancelClose();
                    }
                    return;
                }
                else if (inShopContextForWheel)
                {
                    _wheelOpenedAt = Time.unscaledTime;
                    RadialContextWheel.Instance?.Open();
                    return;
                }
            }

            // 独立切换浮动引导栏显隐（默认 View / Share / - 键，全场景生效，不与 LS 轮盘产生任何键位冲突）
            if (GamepadSettings.Instance.ActionTogglePromptBar != KeyCode.None &&
                !(RadialContextWheel.Instance != null && RadialContextWheel.Instance.IsOpen) &&
                IsActionPressed(GamepadSettings.Instance.ActionTogglePromptBar, GamepadButton.View))
            {
                GamepadSettings.Instance.ShowPromptBar = !GamepadSettings.Instance.ShowPromptBar;
                GamepadSettings.Save();
                ContextPromptBar.Instance?.SyncSettingsChanged(snapPositionImmediately: true);
                KeyBindGamepadPatch.SyncPromptBarControlsToOpenOptions();
                ContextPromptBar.Instance?.ShowToast(
                    GamepadSettings.Instance.ShowPromptBar
                        ? (ModEntry.IsChinese ? "按键引导栏已显示" : "Prompt Bar Shown")
                        : (ModEntry.IsChinese ? "按键引导栏已隐藏" : "Prompt Bar Hidden"),
                    1.8f);
            }

            if (RadialContextWheel.Instance != null && RadialContextWheel.Instance.IsOpen)
            {
                // 呼出后前 0.08s 避让摇杆下压瞬间自带的斜向物理抖动
                if (Time.unscaledTime - _wheelOpenedAt >= 0.08f)
                {
                    var wheelStick = leftStick.Magnitude >= 0.22f ? leftStick : rightStick;
                    RadialContextWheel.Instance.UpdateInput(wheelStick);
                }

                // 确认键（默认 A / ×）：若已选定扇区则执行跳转并同步光标，未选则关闭
                if (IsActionPressed(GamepadSettings.Instance.ActionGrabPlace, GamepadButton.A))
                {
                    if (RadialContextWheel.Instance.SelectedSector >= 0)
                    {
                        RadialContextWheel.Instance.CloseAndExecute();
                        var jumpPos = new Vector2(_physics.Position.X, _physics.Position.Y);
                        VirtualCursorOverlay.Instance?.UpdateCursor(_physics.Position, _stateMachine.CurrentState);
                        _hotSwitch.NotifyVirtualCursorSynced(jumpPos);
                    }
                    else
                    {
                        RadialContextWheel.Instance.CancelClose();
                    }
                    return;
                }

                // 按下除轮盘绑定键（默认 LS）外的其余任意手柄按键均取消关闭八项轮盘（松开不取消）
                var cancelMask = wheelKeyBtn != GamepadButton.None ? ~wheelKeyBtn : ~GamepadButton.LS;
                var cancelButtons = _gamepadState.ButtonsPressed & cancelMask;
                if (cancelButtons != GamepadButton.None)
                {
                    RadialContextWheel.Instance.CancelClose();
                }
                return; // 轮盘呼出期间暂停游标移动
            }

            // 4. 同步状态机悬停/拖拽状态（含界面防穿透锁：打开选项、子菜单、面板或光标在 UI 控件上时绝不穿透悬停后台物品）
            bool isInGameWindow = TryDetectGameWindow();
            var curScreenForUi = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
            bool uiBlocksWorldNow = !isInGameWindow || IsAnyModTerminalOpen() || _bridge.IsPointerBlockingGameWorld(curScreenForUi);
            if (isInGameWindow)
            {
                if (_stateMachine.IsDragging && !_bridge.IsHoldingItem())
                {
                    _pendingLatchNudgeFrames = 0;
                    _stateMachine.ForceSafetyRelease();
                    VirtualBaseInput.VirtualMouse0Held = false;
                }
                if (_isBatchGroupDragging && !_bridge.IsGroupDraggingItems())
                {
                    _isBatchGroupDragging = false;
                    VirtualBaseInput.VirtualMouse0Held = false;
                }
                else if (_isBatchGroupDragging)
                {
                    _bridge.SyncGroupDragVisualToCursor();
                }

                bool isHovering = _stateMachine.IsDragging || (!uiBlocksWorldNow && _bridge.IsHoveringItem());
                _stateMachine.SetHoveringItem(isHovering);
                _stateMachine.Mode = GamepadSettings.Instance.DragMode;
            }
            else
            {
                _pendingLatchNudgeFrames = 0;
                _isBatchGroupDragging = false;
                _stateMachine.SetHoveringItem(false);
            }

            // 5. 游标物理运算 (死区滤波 + 非线性曲线 + 磁吸阻尼)
            _physics.BaseSpeed = GamepadSettings.Instance.BaseSpeed;
            _physics.Deadzone = GamepadSettings.Instance.Deadzone;
            _physics.SnapStrength = GamepadSettings.Instance.SnapStrength;
            _physics.SetScreenBounds(Screen.width, Screen.height);

            var preCursorPos = new Vector2(_physics.Position.X, _physics.Position.Y);
            var activeScroll = FindTargetScrollRect(preCursorPos, allowSceneFallback: !isInGameWindow || uiBlocksWorldNow);

            bool isPrecision = leftStick.Magnitude > GamepadSettings.Instance.Deadzone && _mapper.IsPrecisionActive(_gamepadState);
            bool isBoost = leftStick.Magnitude > GamepadSettings.Instance.Deadzone && _mapper.IsBoostActive(_gamepadState);

            // 若当前无滚动列表且左摇杆静止，允许玩家用右摇杆进行精准慢速微调（双摇杆微操手感）
            if (leftStick.Magnitude > GamepadSettings.Instance.Deadzone)
            {
                _physics.Update(leftStick, isPrecision, isBoost, dt, null);
            }
            else if (activeScroll == null && rightStick.Magnitude > GamepadSettings.Instance.Deadzone)
            {
                _physics.Update(rightStick, isPrecision: true, isBoost: false, dt, null);
            }
            else
            {
                _physics.Update(leftStick, isPrecision, isBoost, dt, null);
            }

            var vPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
            if (_pendingLatchNudgeFrames == 1)
            {
                // 同步虚拟位置跨越 dragThreshold (4px)，确保无需推动左摇杆也能在下一帧立刻抓起物品
                var nudgePos = vPos + new Vector2(8f, 0f);
                VirtualBaseInput.VirtualPosition = nudgePos;
            }
            else
            {
                VirtualBaseInput.VirtualPosition = vPos;
            }

            // 玩家推动摇杆移动时，若已远离之前 D-Pad 选中的控件，自动清理旧选中状态，避免后续按 A 错点旧按钮
            if (leftStick.Magnitude > GamepadSettings.Instance.Deadzone || (activeScroll == null && rightStick.Magnitude > GamepadSettings.Instance.Deadzone))
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null && es.currentSelectedGameObject != null)
                {
                    var sel = es.currentSelectedGameObject.GetComponent<UnityEngine.UI.Selectable>();
                    if (sel != null && Vector2.Distance(GetSelectableScreenPos(sel), vPos) > 64f)
                    {
                        es.SetSelectedGameObject(null);
                    }
                }
            }

            // 若正在拖拽调整按键引导栏位置，实时跟随虚拟光标移动，并跳过常规界面点击
            if (ContextPromptBar.Instance != null && ContextPromptBar.Instance.IsDraggingBar)
            {
                ContextPromptBar.Instance.UpdateDrag(vPos);
            }

            // 6. 十字键 (D-Pad) 店内营业快捷键 / 菜单与弹窗方向步进导航
            HandleDPadNavigation();

            // 自定义绑定「呼叫下一位顾客」（非默认 DPadDown 时独立生效）
            if (GamepadSettings.Instance.ActionCallNextCustomer != KeyCode.JoystickButton13 &&
                GamepadSettings.Instance.ActionCallNextCustomer != KeyCode.None &&
                CanTriggerShopFloorShortcuts() &&
                IsActionPressed(GamepadSettings.Instance.ActionCallNextCustomer, GamepadButton.None))
            {
                _bridge.TryCallNextCustomerOrRingBell();
            }

            // 7. 处理按键事件 (A 抓取/入槽/确认/拖拽引导栏, B 取消/弹回/关窗, X 旋转/双击打开/推进对话, Y 翻转/开关放大镜, LT/RT 旋转或快速移物)
            HandleButtonEvents();

            // 8. LB / RB 模组页签切换与场景巡航
            HandleAnchorJumps();

            // 9. 右摇杆在可滚动列表/菜单/终端内平滑滚动（店内无列表时作为慢速精准微调，避免突兀跳区）
            VirtualBaseInput.VirtualScrollDelta = new Vector2(rightStick.X * 4f, rightStick.Y * 4f);
            if (activeScroll != null && (Mathf.Abs(rightStick.Y) > 0.18f || Mathf.Abs(rightStick.X) > 0.18f))
            {
                ApplyRightStickScroll(vPos, rightStick.Y * 780f * dt, rightStick.X * 780f * dt);
            }

            // LT / RT 在滚动列表内触发翻页；在议价平板内切换库存页（不与拖拽旋转和 RT+A/LT+A 快速移物冲突）
            if (!_stateMachine.IsDragging && !_isBatchGroupDragging && leftStick.Magnitude <= GamepadSettings.Instance.Deadzone)
            {
                if (_gamepadState.WasPressed(GamepadButton.LT) && !IsButtonBoundElsewhere(GamepadButton.LT))
                {
                    if (activeScroll != null)
                        ApplyScrollPageJump(vPos, +1f);
                    else if (_bridge.IsNegotiationTabletOpen())
                        _bridge.TryNegotiationCycleStockPage(-1);
                }
                else if (_gamepadState.WasPressed(GamepadButton.RT) && !IsButtonBoundElsewhere(GamepadButton.RT))
                {
                    if (activeScroll != null)
                        ApplyScrollPageJump(vPos, -1f);
                    else if (_bridge.IsNegotiationTabletOpen())
                        _bridge.TryNegotiationCycleStockPage(1);
                }
            }

            // RS 下压：在物品网格内直接呼出「整理物品」菜单（等价右键整理，装满物品也能呼出）；其余位置智能吸附最近物品或 UI 按钮
            if (_gamepadState.WasPressed(GamepadButton.RS) && !IsButtonBoundElsewhere(GamepadButton.RS))
            {
                bool inShop = TryDetectGameWindow() && !IsAnyModTerminalOpen() && !_bridge.IsOptionsOpen() &&
                              !_bridge.IsPriorityConfirmOrEscapeOpen() && !_bridge.IsBlockingShopModalOpen();
                if (inShop && !_stateMachine.IsDragging && _bridge.TryOpenSortMenuAtCursor())
                {
                    // 已直接在当前存放区/展示柜/垃圾桶位置呼出整理菜单
                }
                else
                {
                    Vector2D? snapPos = inShop ? _bridge.FindNearestSmartSnapTarget(_physics.Position, 260f) : null;
                    if (!snapPos.HasValue)
                    {
                        var nearest = FindClosestSelectableToPosition(_physics.Position);
                        if (nearest != null)
                        {
                            nearest.Select();
                            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(nearest.gameObject);
                            var p = GetSelectableScreenPos(nearest);
                            snapPos = new Vector2D(p.x, p.y);
                        }
                    }
                    if (snapPos.HasValue)
                    {
                        _physics.Position = snapPos.Value;
                        var sp = new Vector2(snapPos.Value.X, snapPos.Value.Y);
                        VirtualBaseInput.VirtualPosition = sp;
                        _hotSwitch.NotifyVirtualCursorSynced(sp);
                    }
                }
            }
            // Menu 键：关闭顶层弹窗，或若当前无弹窗则打开/关闭游戏系统选项菜单
            if (_gamepadState.WasPressed(GamepadButton.Menu) && !IsButtonBoundElsewhere(GamepadButton.Menu))
            {
                HandleBackOrCancel(openOptionsIfIdle: true);
            }

            // 10. 刷新 UI 表现层（全情景精确解析 + 遮挡面板/菜单下严格禁亮后台物品，确保底栏提示与真实当前情景 100% 一致）
            bool modOpenNow = IsAnyModTerminalOpen();
            bool inShopNow = isInGameWindow && !modOpenNow;
            var latestScreenPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
            bool uiBlockedPostMove = !inShopNow || _bridge.IsPointerBlockingGameWorld(latestScreenPos);
            if (inShopNow)
            {
                _stateMachine.SetHoveringItem(_stateMachine.IsDragging || (!uiBlockedPostMove && _bridge.IsHoveringItem()));
            }
            bool batchDraggingNow = inShopNow && (_isBatchGroupDragging || _bridge.IsGroupDraggingItems());
            int batchCountNow = inShopNow ? _bridge.GetMultiSelectedCount() : 0;
            bool hoverSelectedNow = inShopNow && !uiBlockedPostMove && batchCountNow > 0 && !batchDraggingNow && _bridge.IsCursorOverMultiSelectedItem();
            bool canBoxNow = inShopNow && !uiBlockedPostMove && !_stateMachine.IsDragging && !batchDraggingNow && !_stateMachine.IsHoveringItem &&
                             !_bridge.IsBlockingShopModalOpen() && _bridge.IsPointerOverMultiSelectSurface();

            PromptContext activeContext = ResolveCurrentPromptContext(isInGameWindow, modOpenNow, batchDraggingNow, batchCountNow);

            DragState cursorVisualState = (_stateMachine.IsDragging || batchDraggingNow)
                ? DragState.LatchedDragging
                : _stateMachine.CurrentState;
            VirtualCursorOverlay.Instance?.UpdateCursor(_physics.Position, cursorVisualState);
            ContextPromptBar.Instance?.UpdatePrompt(
                activeContext,
                _stateMachine.CurrentState,
                batchCountNow,
                hoverSelectedNow,
                canBoxNow,
                hasScrollable: activeScroll != null);
        }

        private PromptContext ResolveCurrentPromptContext(bool isInGameWindow, bool modOpenNow, bool batchDraggingNow, int batchCountNow)
        {
            var snapshot = new PromptContextSnapshot
            {
                IsInGameWindow = isInGameWindow,
                IsModWindowOpen = modOpenNow,
                IsOptionsOpen = _bridge.IsOptionsOpen(),
                IsPriorityConfirmOrEscapeOpen = _bridge.IsPriorityConfirmOrEscapeOpen(),
                IsSortOrContextMenuOpen = _bridge.IsContextOrSortMenuOpen(),
                IsBlockingModalOpen = _bridge.IsBlockingShopModalOpen(),
                IsMagnifyingMode = _bridge.IsMagnifyingMode(),
                IsNegotiationTabletOpen = _bridge.IsNegotiationTabletOpen(),
                IsDialogueChoice = _bridge.IsDialogueChoice(),
                IsDialogueActive = _bridge.IsDialogueActive(),
                DragState = _stateMachine.CurrentState,
                BatchSelectCount = batchCountNow,
                IsBatchDragging = batchDraggingNow
            };
            return PromptContextResolver.Resolve(in snapshot);
        }

        private bool CanTriggerShopFloorShortcuts()
        {
            if (!TryDetectGameWindow()) return false;
            if (IsAnyModTerminalOpen()) return false;
            if (_stateMachine.IsDragging || _isBatchGroupDragging || _isVirtualBoxSelecting) return false;
            if (ContextPromptBar.Instance != null && ContextPromptBar.Instance.IsDraggingBar) return false;
            if (_bridge.IsBlockingShopModalOpen()) return false;
            return true;
        }

        private bool IsButtonBoundElsewhere(GamepadButton btn)
        {
            var s = GamepadSettings.Instance;
            var callBtn = MapKeyCodeToGamepadButton(s.ActionCallNextCustomer);
            bool isCallNonDPad = callBtn != GamepadButton.None &&
                                 callBtn != GamepadButton.DPadUp &&
                                 callBtn != GamepadButton.DPadDown &&
                                 callBtn != GamepadButton.DPadLeft &&
                                 callBtn != GamepadButton.DPadRight;

            return MapKeyCodeToGamepadButton(s.ActionGrabPlace) == btn
                || MapKeyCodeToGamepadButton(s.ActionCancelBack) == btn
                || MapKeyCodeToGamepadButton(s.ActionRotateCW) == btn
                || MapKeyCodeToGamepadButton(s.ActionFlip) == btn
                || MapKeyCodeToGamepadButton(s.ActionJumpPrev) == btn
                || MapKeyCodeToGamepadButton(s.ActionJumpNext) == btn
                || MapKeyCodeToGamepadButton(s.ActionRadialWheel) == btn
                || MapKeyCodeToGamepadButton(s.ActionTogglePromptBar) == btn
                || (isCallNonDPad && callBtn == btn);
        }

        private float _nextScrollScanTime = -10f;
        private UnityEngine.UI.ScrollRect? _cachedFallbackScrollRect;

        private UnityEngine.UI.ScrollRect? FindTargetScrollRect(Vector2 screenPos, bool allowSceneFallback = true)
        {
            var hoveredSr = _bridge.GetHoveredScrollRect(screenPos);
            if (hoveredSr != null)
            {
                _cachedFallbackScrollRect = hoveredSr;
                return hoveredSr;
            }

            if (!allowSceneFallback)
            {
                return null;
            }

            // 仅在菜单/选项/模态框/模组终端内查找兜底列表，且节流缓存（严禁在店面日常经营帧每帧全场景扫描 ScrollRect！）
            if (_cachedFallbackScrollRect != null &&
                _cachedFallbackScrollRect.isActiveAndEnabled &&
                _cachedFallbackScrollRect.gameObject.activeInHierarchy &&
                _cachedFallbackScrollRect.content != null)
            {
                var vp = _cachedFallbackScrollRect.viewport != null ? _cachedFallbackScrollRect.viewport : (_cachedFallbackScrollRect.transform as RectTransform);
                if (vp != null)
                {
                    bool canY = _cachedFallbackScrollRect.vertical && _cachedFallbackScrollRect.content.rect.height > vp.rect.height + 4f;
                    bool canX = _cachedFallbackScrollRect.horizontal && _cachedFallbackScrollRect.content.rect.width > vp.rect.width + 4f;
                    if (canY || canX) return _cachedFallbackScrollRect;
                }
            }

            if (Time.unscaledTime < _nextScrollScanTime)
            {
                return null;
            }
            _nextScrollScanTime = Time.unscaledTime + 0.45f;
            _cachedFallbackScrollRect = null;

            UnityEngine.UI.ScrollRect? bestSr = null;
            int bestOrder = int.MinValue;
            var allScrolls = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.ScrollRect>();
            for (int i = 0; i < allScrolls.Length; i++)
            {
                var cand = allScrolls[i];
                if (cand == null || !cand.isActiveAndEnabled || cand.content == null || !cand.gameObject.activeInHierarchy) continue;
                if (!cand.vertical && !cand.horizontal) continue;

                var vp = cand.viewport != null ? cand.viewport : (cand.transform as RectTransform);
                if (vp == null) continue;
                bool canScrollY = cand.vertical && cand.content.rect.height > vp.rect.height + 4f;
                bool canScrollX = cand.horizontal && cand.content.rect.width > vp.rect.width + 4f;
                if (!canScrollY && !canScrollX) continue;

                var c = cand.GetComponentInParent<Canvas>();
                int order = c != null ? c.sortingOrder : 0;
                if (order >= bestOrder)
                {
                    bestOrder = order;
                    bestSr = cand;
                }
            }
            _cachedFallbackScrollRect = bestSr;
            return bestSr;
        }

        private void ApplyScrollPageJump(Vector2 screenPos, float pageDirection)
        {
            var targetSr = FindTargetScrollRect(screenPos);
            if (targetSr != null && targetSr.vertical && targetSr.content != null)
            {
                var vpRt = targetSr.viewport != null ? targetSr.viewport : (targetSr.transform as RectTransform);
                float vpH = vpRt != null ? vpRt.rect.height : 400f;
                float scrollableHeight = Mathf.Max(1f, targetSr.content.rect.height - vpH);
                float delta = (vpH * 0.72f * pageDirection) / scrollableHeight;
                targetSr.verticalNormalizedPosition = Mathf.Clamp01(targetSr.verticalNormalizedPosition + delta);
            }
        }

        private void ApplyRightStickScroll(Vector2 screenPos, float pixelDeltaY, float pixelDeltaX)
        {
            var targetSr = FindTargetScrollRect(screenPos);
            if (targetSr == null || targetSr.content == null) return;

            var vpRt = targetSr.viewport != null ? targetSr.viewport : (targetSr.transform as RectTransform);
            if (targetSr.vertical && Mathf.Abs(pixelDeltaY) > 0.01f)
            {
                float vpH = vpRt != null ? vpRt.rect.height : 400f;
                float scrollableHeight = Mathf.Max(1f, targetSr.content.rect.height - vpH);
                if (scrollableHeight > 2f)
                {
                    targetSr.verticalNormalizedPosition = Mathf.Clamp01(targetSr.verticalNormalizedPosition + (pixelDeltaY / scrollableHeight));
                }
            }
            if (targetSr.horizontal && Mathf.Abs(pixelDeltaX) > 0.01f)
            {
                float vpW = vpRt != null ? vpRt.rect.width : 400f;
                float scrollableWidth = Mathf.Max(1f, targetSr.content.rect.width - vpW);
                if (scrollableWidth > 2f)
                {
                    targetSr.horizontalNormalizedPosition = Mathf.Clamp01(targetSr.horizontalNormalizedPosition + (pixelDeltaX / scrollableWidth));
                }
            }
        }

        private static GamepadButton MapKeyCodeToGamepadButton(KeyCode key)
        {
            return key switch
            {
                KeyCode.JoystickButton0 => GamepadButton.A,
                KeyCode.JoystickButton1 => GamepadButton.B,
                KeyCode.JoystickButton2 => GamepadButton.X,
                KeyCode.JoystickButton3 => GamepadButton.Y,
                KeyCode.JoystickButton4 => GamepadButton.LB,
                KeyCode.JoystickButton5 => GamepadButton.RB,
                KeyCode.JoystickButton6 => GamepadButton.View,
                KeyCode.JoystickButton7 => GamepadButton.Menu,
                KeyCode.JoystickButton8 => GamepadButton.LS,
                KeyCode.JoystickButton9 => GamepadButton.RS,
                KeyCode.JoystickButton10 => GamepadButton.LT,
                KeyCode.JoystickButton11 => GamepadButton.RT,
                KeyCode.JoystickButton12 => GamepadButton.DPadUp,
                KeyCode.JoystickButton13 => GamepadButton.DPadDown,
                KeyCode.JoystickButton14 => GamepadButton.DPadLeft,
                KeyCode.JoystickButton15 => GamepadButton.DPadRight,
                _ => GamepadButton.None
            };
        }

        private bool IsActionPressed(KeyCode customKey, GamepadButton defaultButton)
        {
            var mapped = MapKeyCodeToGamepadButton(customKey);
            if (mapped != GamepadButton.None) return _gamepadState.WasPressed(mapped);
            if (customKey != KeyCode.None) return UnityEngine.Input.GetKeyDown(customKey);
            return _gamepadState.WasPressed(defaultButton);
        }

        private bool IsActionReleased(KeyCode customKey, GamepadButton defaultButton)
        {
            var mapped = MapKeyCodeToGamepadButton(customKey);
            if (mapped != GamepadButton.None) return _gamepadState.WasReleased(mapped);
            if (customKey != KeyCode.None) return UnityEngine.Input.GetKeyUp(customKey);
            return _gamepadState.WasReleased(defaultButton);
        }

        private bool IsActionHeld(KeyCode customKey, GamepadButton defaultButton)
        {
            var mapped = MapKeyCodeToGamepadButton(customKey);
            if (mapped != GamepadButton.None) return _gamepadState.IsHeld(mapped);
            if (customKey != KeyCode.None) return UnityEngine.Input.GetKey(customKey);
            return _gamepadState.IsHeld(defaultButton);
        }

        private void HandleDPadNavigation()
        {
            // 在店面营业桌面且开启「营业快捷键」模式时，十字键提供一键叫客 / 开关卷帘门 / 交易平板 / 柜台一键转移
            if (CanTriggerShopFloorShortcuts() && GamepadSettings.Instance.DPadShopMode == DPadShopMode.ShopShortcuts)
            {
                if (GamepadSettings.Instance.ActionCallNextCustomer == KeyCode.JoystickButton13 &&
                    _gamepadState.WasPressed(GamepadButton.DPadDown) &&
                    !IsButtonBoundElsewhere(GamepadButton.DPadDown))
                {
                    if (_bridge.TryCallNextCustomerOrRingBell())
                    {
                        ContextPromptBar.Instance?.ShowToast(ModEntry.IsChinese ? "摇铃呼叫下一位顾客" : "Bell Rung / Next Customer", 1.2f);
                    }
                }

                if (_gamepadState.WasPressed(GamepadButton.DPadLeft) && !IsButtonBoundElsewhere(GamepadButton.DPadLeft))
                {
                    _bridge.TryToggleNegotiationTablet();
                }

                if (_gamepadState.WasPressed(GamepadButton.DPadRight) && !IsButtonBoundElsewhere(GamepadButton.DPadRight))
                {
                    if (_bridge.TryQuickTransferCounterAll())
                    {
                        ContextPromptBar.Instance?.ShowToast(ModEntry.IsChinese ? "已转移柜台物品" : "Counter Items Transferred", 1.2f);
                    }
                }

                // 长按 十字键↑ 0.50 秒开关卷帘门，带环形进度提示防止误触早退营业
                if (_gamepadState.IsHeld(GamepadButton.DPadUp) && !IsButtonBoundElsewhere(GamepadButton.DPadUp))
                {
                    _dpadUpHoldSeconds += Time.unscaledDeltaTime;
                    if (!_dpadUpHoldTriggered)
                    {
                        float progress = Mathf.Clamp01(_dpadUpHoldSeconds / 0.50f);
                        VirtualCursorOverlay.Instance?.SetHoldProgress(progress);
                        if (_dpadUpHoldSeconds >= 0.50f)
                        {
                            _dpadUpHoldTriggered = true;
                            VirtualCursorOverlay.Instance?.SetHoldProgress(0f);
                            if (_bridge.TryToggleStoreShutter(out string? blockedMsg))
                            {
                                ContextPromptBar.Instance?.ShowToast(ModEntry.IsChinese ? "已切换卷帘门（开/关店）" : "Toggled Shop Shutter", 1.5f);
                            }
                            else if (!string.IsNullOrEmpty(blockedMsg))
                            {
                                ContextPromptBar.Instance?.ShowToast(blockedMsg!, 2.6f, isWarning: true);
                            }
                        }
                    }
                }
                else if (_dpadUpHoldSeconds > 0f || _dpadUpHoldTriggered)
                {
                    _dpadUpHoldSeconds = 0f;
                    _dpadUpHoldTriggered = false;
                    VirtualCursorOverlay.Instance?.SetHoldProgress(0f);
                }
                return;
            }

            if (_dpadUpHoldSeconds > 0f || _dpadUpHoldTriggered)
            {
                _dpadUpHoldSeconds = 0f;
                _dpadUpHoldTriggered = false;
                VirtualCursorOverlay.Instance?.SetHoldProgress(0f);
            }

            NavigationDirection? heldDir = null;
            if (_gamepadState.IsHeld(GamepadButton.DPadUp) && !IsButtonBoundElsewhere(GamepadButton.DPadUp)) heldDir = NavigationDirection.Up;
            else if (_gamepadState.IsHeld(GamepadButton.DPadDown) && !IsButtonBoundElsewhere(GamepadButton.DPadDown)) heldDir = NavigationDirection.Down;
            else if (_gamepadState.IsHeld(GamepadButton.DPadLeft) && !IsButtonBoundElsewhere(GamepadButton.DPadLeft)) heldDir = NavigationDirection.Left;
            else if (_gamepadState.IsHeld(GamepadButton.DPadRight) && !IsButtonBoundElsewhere(GamepadButton.DPadRight)) heldDir = NavigationDirection.Right;

            NavigationDirection? dir = null;
            if (heldDir.HasValue)
            {
                if (_dpadHeldDir != heldDir.Value)
                {
                    _dpadHeldDir = heldDir.Value;
                    _dpadNextRepeatTime = Time.unscaledTime + 0.32f;
                    dir = heldDir.Value;
                }
                else if (Time.unscaledTime >= _dpadNextRepeatTime)
                {
                    _dpadNextRepeatTime = Time.unscaledTime + 0.085f;
                    dir = heldDir.Value;
                }
            }
            else
            {
                _dpadHeldDir = null;
            }

            if (!dir.HasValue) return;

            // 若当前打开了原版整理菜单或物品右键菜单，使用菜单自身的多行选项跳转
            if (_bridge.IsContextOrSortMenuOpen())
            {
                var popupNodes = _bridge.CollectNavNodes();
                var nextPopup = GridNavigationSolver.FindNext(_physics.Position, dir.Value, popupNodes);
                if (nextPopup.HasValue)
                {
                    _physics.Position = nextPopup.Value.Position;
                    var nPos = new Vector2(nextPopup.Value.Position.X, nextPopup.Value.Position.Y);
                    VirtualBaseInput.VirtualPosition = nPos;
                    _hotSwitch.NotifyVirtualCursorSynced(nPos);
                }
                return;
            }

            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == null)
            {
                var first = FindClosestSelectableToPosition(_physics.Position);
                bool inMenuOrModal = !TryDetectGameWindow() || IsAnyModTerminalOpen()
                                     || (GameOptionUIManager.Instance != null && GameOptionUIManager.Instance.IsOpen);
                if (first != null && (inMenuOrModal || Vector2.Distance(GetSelectableScreenPos(first), new Vector2(_physics.Position.X, _physics.Position.Y)) <= 320f))
                {
                    first.Select();
                    eventSystem.SetSelectedGameObject(first.gameObject);
                    Vector2 fPos = GetSelectableScreenPos(first);
                    _physics.Position = new Vector2D(fPos.x, fPos.y);
                    VirtualBaseInput.VirtualPosition = fPos;
                    _hotSwitch.NotifyVirtualCursorSynced(fPos);
                    return;
                }
            }

            // 0. 若当前选中了 Slider 滑块且按了左右十字键，直接增减滑块数值
            if (eventSystem != null && eventSystem.currentSelectedGameObject != null &&
                (dir.Value == NavigationDirection.Left || dir.Value == NavigationDirection.Right))
            {
                var slider = eventSystem.currentSelectedGameObject.GetComponent<UnityEngine.UI.Slider>();
                if (slider != null && slider.isActiveAndEnabled && slider.interactable)
                {
                    float step = slider.wholeNumbers ? Math.Max(1f, (slider.maxValue - slider.minValue) * 0.05f) : Math.Max(0.01f, (slider.maxValue - slider.minValue) * 0.05f);
                    slider.value += (dir.Value == NavigationDirection.Right) ? step : -step;
                    return;
                }
            }

            // 1. 优先尝试 uGUI 菜单/选项界面离散步进导航
            if (TryNavigateUISelectables(dir.Value))
            {
                return;
            }

            // 2. 店内物品/设施/菜单项兜底几何网格步进
            var navNodes = _bridge.CollectNavNodes();
            var nextNode = GridNavigationSolver.FindNext(_physics.Position, dir.Value, navNodes);
            if (nextNode.HasValue)
            {
                _physics.Position = nextNode.Value.Position;
                var nPos = new Vector2(nextNode.Value.Position.X, nextNode.Value.Position.Y);
                VirtualBaseInput.VirtualPosition = nPos;
                _hotSwitch.NotifyVirtualCursorSynced(nPos);
                return;
            }

            // 3. 无更远节点时若位于垂直列表，温和辅助滚动
            if (dir.Value == NavigationDirection.Up || dir.Value == NavigationDirection.Down)
            {
                var vPos = new Vector2(_physics.Position.X, _physics.Position.Y);
                var sr = FindTargetScrollRect(vPos);
                if (sr != null && sr.vertical)
                {
                    ApplyRightStickScroll(vPos, dir.Value == NavigationDirection.Up ? 140f : -140f, 0f);
                }
            }
        }

        private int GetActiveTopCanvasOrder(out Canvas? topModalCanvas)
        {
            topModalCanvas = null;
            int maxMultiOrder = int.MinValue;
            int maxAnyOrder = int.MinValue;
            Canvas? multiCanvas = null;
            Canvas? anyCanvas = null;

            var selectables = UnityEngine.UI.Selectable.allSelectablesArray;
            if (selectables == null) return int.MinValue;

            var countsByCanvas = new Dictionary<int, int>();
            for (int i = 0; i < selectables.Length; i++)
            {
                var s = selectables[i];
                if (s == null || !s.isActiveAndEnabled || !s.interactable) continue;
                var c = s.GetComponentInParent<Canvas>();
                if (c == null || !c.isActiveAndEnabled || c.sortingOrder >= 31990) continue;
                int id = c.GetInstanceID();
                countsByCanvas[id] = countsByCanvas.TryGetValue(id, out int cnt) ? cnt + 1 : 1;
            }

            for (int i = 0; i < selectables.Length; i++)
            {
                var s = selectables[i];
                if (s == null || !s.isActiveAndEnabled || !s.interactable) continue;
                var c = s.GetComponentInParent<Canvas>();
                if (c == null || !c.isActiveAndEnabled || c.sortingOrder >= 31990) continue;

                if (c.sortingOrder > maxAnyOrder)
                {
                    maxAnyOrder = c.sortingOrder;
                    anyCanvas = c;
                }
                if (countsByCanvas.TryGetValue(c.GetInstanceID(), out int cnt) && cnt >= 2 && c.sortingOrder > maxMultiOrder)
                {
                    maxMultiOrder = c.sortingOrder;
                    multiCanvas = c;
                }
            }

            // 仅将含 >= 2 个交互控件的顶层画布作为焦点互斥边界，防止角落单一 HUD 小按钮屏蔽整套选项菜单
            if (maxMultiOrder != int.MinValue)
            {
                topModalCanvas = multiCanvas;
                return maxMultiOrder;
            }
            topModalCanvas = anyCanvas;
            return maxAnyOrder;
        }

        private bool IsInTopCanvas(UnityEngine.UI.Selectable s, int topOrder)
        {
            if (topOrder == int.MinValue) return true;
            var c = s.GetComponentInParent<Canvas>();
            if (c == null) return true;
            if (c.sortingOrder >= 31990) return false;
            return c.sortingOrder >= topOrder;
        }

        private bool TryNavigateUISelectables(NavigationDirection dir)
        {
            if (UnityEngine.EventSystems.EventSystem.current == null) return false;

            int topOrder = GetActiveTopCanvasOrder(out _);

            UnityEngine.UI.Selectable? current = null;
            if (UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject != null)
            {
                current = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.GetComponent<UnityEngine.UI.Selectable>();
                if (current != null && !IsInTopCanvas(current, topOrder)) current = null;
            }

            if (current == null || !current.isActiveAndEnabled || !current.interactable)
            {
                current = FindClosestSelectableToPosition(_physics.Position);
            }

            UnityEngine.UI.Selectable? target = null;
            Vector2 currentScreenPos = (current != null) ? GetSelectableScreenPos(current) : new Vector2(_physics.Position.X, _physics.Position.Y);

            if (current != null && current.navigation.mode == UnityEngine.UI.Navigation.Mode.Explicit)
            {
                target = dir switch
                {
                    NavigationDirection.Up => current.FindSelectableOnUp(),
                    NavigationDirection.Down => current.FindSelectableOnDown(),
                    NavigationDirection.Left => current.FindSelectableOnLeft(),
                    NavigationDirection.Right => current.FindSelectableOnRight(),
                    _ => null
                };
                if (target != null && !IsInTopCanvas(target, topOrder)) target = null;
            }

            // 优先采用基于屏幕真实方位的几何步进，解决动态 ScrollRect/选项布局中 Unity Automatic 导航乱跳或失效的问题
            if (target == null)
            {
                target = FindBestGeometricSelectable(currentScreenPos, dir, current, topOrder);
            }

            if (target == null && current != null)
            {
                target = dir switch
                {
                    NavigationDirection.Up => current.FindSelectableOnUp(),
                    NavigationDirection.Down => current.FindSelectableOnDown(),
                    NavigationDirection.Left => current.FindSelectableOnLeft(),
                    NavigationDirection.Right => current.FindSelectableOnRight(),
                    _ => null
                };
                if (target != null && !IsInTopCanvas(target, topOrder)) target = null;
            }

            if (target != null && target.isActiveAndEnabled && target.interactable)
            {
                target.Select();
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(target.gameObject);

                var scrollRect = target.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                if (scrollRect != null && scrollRect.content != null)
                {
                    EnsureVisibleInScrollRect(scrollRect, target.transform as RectTransform);
                }

                Vector2 targetPos = GetSelectableScreenPos(target);
                targetPos.x = Mathf.Clamp(targetPos.x, 8f, Screen.width - 8f);
                targetPos.y = Mathf.Clamp(targetPos.y, 8f, Screen.height - 8f);
                _physics.Position = new Vector2D(targetPos.x, targetPos.y);
                VirtualBaseInput.VirtualPosition = targetPos;
                _hotSwitch.NotifyVirtualCursorSynced(targetPos);

                return true;
            }

            return false;
        }

        private Vector2 GetSelectableScreenPos(UnityEngine.UI.Selectable sel)
        {
            var rt = sel.transform as RectTransform;
            if (rt == null) return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Canvas? canvas = sel.GetComponentInParent<Canvas>();
            Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
            Vector3 worldPos = rt.TransformPoint(rt.rect.center);
            Vector3 screenPoint = RectTransformUtility.WorldToScreenPoint(cam, worldPos);
            return new Vector2(screenPoint.x, screenPoint.y);
        }

        private UnityEngine.UI.Selectable? FindClosestSelectableToPosition(Vector2D pos)
        {
            var selectables = UnityEngine.UI.Selectable.allSelectablesArray;
            if (selectables == null || selectables.Length == 0) return null;

            int topOrder = GetActiveTopCanvasOrder(out _);
            UnityEngine.UI.Selectable? best = null;
            float minDist = float.MaxValue;
            Vector2 p = new Vector2(pos.X, pos.Y);

            for (int i = 0; i < selectables.Length; i++)
            {
                var s = selectables[i];
                if (s == null || !s.isActiveAndEnabled || !s.interactable || !IsInTopCanvas(s, topOrder)) continue;
                Vector2 sPos = GetSelectableScreenPos(s);
                float d = (sPos - p).sqrMagnitude;
                if (d < minDist)
                {
                    minDist = d;
                    best = s;
                }
            }
            return best;
        }

        private UnityEngine.UI.Selectable? FindBestGeometricSelectable(Vector2 currentPos, NavigationDirection dir, UnityEngine.UI.Selectable? exclude, int topOrder)
        {
            var selectables = UnityEngine.UI.Selectable.allSelectablesArray;
            if (selectables == null || selectables.Length == 0) return null;

            Vector2 dirVec = dir switch
            {
                NavigationDirection.Up => Vector2.up,
                NavigationDirection.Down => Vector2.down,
                NavigationDirection.Left => Vector2.left,
                NavigationDirection.Right => Vector2.right,
                _ => Vector2.zero
            };

            UnityEngine.UI.Selectable? best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < selectables.Length; i++)
            {
                var s = selectables[i];
                if (s == null || s == exclude || !s.isActiveAndEnabled || !s.interactable || !IsInTopCanvas(s, topOrder)) continue;

                Vector2 sPos = GetSelectableScreenPos(s);
                Vector2 diff = sPos - currentPos;
                float dist = diff.magnitude;
                if (dist < 4f) continue;

                Vector2 norm = diff / dist;
                float dot = Vector2.Dot(dirVec, norm);
                if (dot <= 0.30f) continue;

                float penalty = 1.0f + (1.0f - dot) * 2.5f;
                float score = dist * penalty;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = s;
                }
            }
            return best;
        }

        private void EnsureVisibleInScrollRect(UnityEngine.UI.ScrollRect scrollRect, RectTransform? target)
        {
            if (scrollRect == null || target == null || scrollRect.content == null || !scrollRect.vertical) return;
            Canvas.ForceUpdateCanvases();

            RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (scrollRect.transform as RectTransform)!;
            Vector3[] vpCorners = new Vector3[4];
            Vector3[] tgCorners = new Vector3[4];
            viewport.GetWorldCorners(vpCorners);
            target.GetWorldCorners(tgCorners);

            // 转换到 viewport 本地坐标系（精确抵消 CanvasScaler 缩放倍数）
            float vpMinY = viewport.InverseTransformPoint(vpCorners[0]).y;
            float vpMaxY = viewport.InverseTransformPoint(vpCorners[1]).y;
            float tgMinY = viewport.InverseTransformPoint(tgCorners[0]).y;
            float tgMaxY = viewport.InverseTransformPoint(tgCorners[1]).y;

            float vpHeight = Mathf.Max(1f, vpMaxY - vpMinY);
            float scrollableHeight = Mathf.Max(1f, scrollRect.content.rect.height - vpHeight);

            if (tgMinY < vpMinY + 12f)
            {
                float diff = (vpMinY + 18f) - tgMinY;
                scrollRect.verticalNormalizedPosition = Mathf.Clamp01(scrollRect.verticalNormalizedPosition - (diff / scrollableHeight));
                Canvas.ForceUpdateCanvases();
            }
            else if (tgMaxY > vpMaxY - 12f)
            {
                float diff = tgMaxY - (vpMaxY - 18f);
                scrollRect.verticalNormalizedPosition = Mathf.Clamp01(scrollRect.verticalNormalizedPosition + (diff / scrollableHeight));
                Canvas.ForceUpdateCanvases();
            }
        }

        private void HandleButtonEvents()
        {
            var curPointerPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
            bool uiBlockedNow = !TryDetectGameWindow() || IsAnyModTerminalOpen() || _bridge.IsPointerBlockingGameWorld(curPointerPos);

            if (TryDetectGameWindow())
            {
                _stateMachine.SetHoveringItem(_stateMachine.IsDragging || (!uiBlockedNow && _bridge.IsHoveringItem()));
            }

            if ((_stateMachine.IsDragging || _isBatchGroupDragging) &&
                IsActionHeld(GamepadSettings.Instance.ActionGrabPlace, GamepadButton.A))
            {
                var curPos = new Vector2(_physics.Position.X, _physics.Position.Y);
                if (Vector2.Distance(curPos, _grabStartedPos) >= 24f)
                {
                    _hasMovedSignificantlyWhileHoldingA = true;
                }
            }

            // 抓取 / 放置 / 批量框选与批量移动 / 引导栏拖动或隐藏 / 确认点击 / 开启桌面装置 (默认 A)
            if (IsActionPressed(GamepadSettings.Instance.ActionGrabPlace, GamepadButton.A))
            {
                var pressPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);

                // 0. 引导栏边缘快捷按钮（× 隐藏引导栏、🔒 锁定/解锁位置、左拖手或解锁空白区自由移动）
                if (!_isBatchGroupDragging && !_stateMachine.IsDragging && ContextPromptBar.Instance != null)
                {
                    if (ContextPromptBar.Instance.IsPointerOverHideButton(pressPos))
                    {
                        GamepadSettings.Instance.ShowPromptBar = false;
                        GamepadSettings.Save();
                        ContextPromptBar.Instance.SyncSettingsChanged();
                        KeyBindGamepadPatch.SyncPromptBarControlsToOpenOptions();
                        string toggleKeyName = KeyBindGamepadPatch.FormatGamepadButtonName(GamepadSettings.Instance.ActionTogglePromptBar, GamepadSettings.Instance.KeymarkStyle);
                        ContextPromptBar.Instance.ShowToast(
                            ModEntry.IsChinese ? $"引导栏已隐藏（按 {toggleKeyName} 或在设置中恢复）" : $"Prompt bar hidden (press {toggleKeyName} or restore in Options)",
                            2.4f);
                        return;
                    }
                    if (ContextPromptBar.Instance.IsPointerOverLockButton(pressPos))
                    {
                        ContextPromptBar.Instance.ToggleLock();
                        return;
                    }
                    bool overGrip = ContextPromptBar.Instance.IsPointerOverDragGrip(pressPos);
                    bool overUnlockedFreeArea = !GamepadSettings.Instance.PromptBarLocked &&
                                                !_stateMachine.IsHoveringItem &&
                                                !_bridge.IsHoveringNonDraggableItem() &&
                                                !_bridge.IsContextOrSortMenuOpen() &&
                                                !_bridge.IsPointerOverUISelectable(pressPos) &&
                                                ContextPromptBar.Instance.IsPointerOverBarBody(pressPos);
                    if (overGrip || overUnlockedFreeArea)
                    {
                        if (ContextPromptBar.Instance.BeginDrag(pressPos))
                        {
                            ContextPromptBar.Instance.ShowToast(
                                ModEntry.IsChinese ? "按住拖动引导栏位置，松开确认停靠" : "Drag to reposition prompt bar",
                                1.5f);
                        }
                        return;
                    }
                }

                // 0.5 组合快捷键：RT+A 快速放入柜台/收回背包；LT+A 快速上架展示柜/下架回背包
                if (!uiBlockedNow && !_isBatchGroupDragging && !_stateMachine.IsDragging && _stateMachine.IsHoveringItem && CanTriggerShopFloorShortcuts())
                {
                    bool ltHeld = _gamepadState.IsHeld(GamepadButton.LT);
                    bool rtHeld = _gamepadState.IsHeld(GamepadButton.RT);
                    if (ltHeld || rtHeld)
                    {
                        if (_bridge.TryQuickTransferHoveredItem(toShowcase: ltHeld))
                        {
                            return;
                        }
                    }
                }

                // 1. 若当前正批量持有框选物体，按 A 执行批量放入目标区
                if (_isBatchGroupDragging || _bridge.IsGroupDraggingItems())
                {
                    _bridge.TryEndGroupDrag(cancelled: false);
                    _isBatchGroupDragging = false;
                    _hotSwitch.NotifyNativeMouseInjected();
                    VirtualBaseInput.VirtualMouse0Held = false;
                    VirtualBaseInput.VirtualMouse0Up = true;
                    _mouse0UpActive = true;
                    Debug.Log("[GamepadAccess] BatchAction=Place");
                }
                // 2. 若当前正持有单个物品，按 A 执行入槽放置
                else if (_stateMachine.IsDragging)
                {
                    _stateMachine.HandleButtonA_Down();
                    Debug.Log("[GamepadAccess] ItemAction=Place");
                }
                // 3. 若已框选多件物品且光标位于选中物品上（未被界面/子菜单遮挡），按 A 批量抓起整组
                else if (!uiBlockedNow && _bridge.IsCursorOverMultiSelectedItem())
                {
                    var vPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
                    VirtualBaseInput.VirtualPosition = vPos;
                    _hotSwitch.NotifyVirtualCursorSynced(vPos);
                    _hotSwitch.NotifyNativeMouseInjected();
                    VirtualBaseInput.VirtualMouse0Held = true;
                    if (_bridge.TryStartGroupDrag())
                    {
                        _isBatchGroupDragging = true;
                        _grabStartedAt = Time.unscaledTime;
                        _grabStartedPos = vPos;
                        _hasMovedSignificantlyWhileHoldingA = false;
                        Debug.Log("[GamepadAccess] BatchAction=Grab");
                    }
                    else
                    {
                        VirtualBaseInput.VirtualMouse0Held = false;
                    }
                }
                // 4. 若光标正悬停在可移动单个物品上（且未被选项/子菜单/弹窗遮挡），按 A 执行单物抓取
                else if (!uiBlockedNow && _stateMachine.IsHoveringItem)
                {
                    _stateMachine.HandleButtonA_Down();
                    if (_stateMachine.IsDragging)
                    {
                        Debug.Log("[GamepadAccess] ItemAction=Grab");
                    }
                }
                // 5. 若光标悬停在固定装置（档案本 / 收音机 / 垃圾箱 / 不可拖拽展示物）上且未被菜单遮挡，直接触发开启/激活
                else if (!uiBlockedNow && _bridge.IsHoveringNonDraggableItem())
                {
                    _bridge.TryOpenOrActivateHoveredItem();
                }
                // 6. 若在网格空位上按住拖动且未被菜单遮挡，走纯托管输入触发原生区域框选
                else if (!uiBlockedNow && _bridge.IsPointerOverMultiSelectSurface())
                {
                    var vPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
                    VirtualBaseInput.VirtualPosition = vPos;
                    _hotSwitch.NotifyVirtualCursorSynced(vPos);
                    _hotSwitch.NotifyNativeMouseInjected();
                    VirtualBaseInput.VirtualMouse0Held = true;
                    VirtualBaseInput.VirtualMouse0Down = true;
                    _mouse0DownActive = true;
                    _isVirtualBoxSelecting = true;
                }
                // 7. 否则通过统一纯托管输入流单按点击 UI 控件或场景设施
                else
                {
                    var vPos = new Vector2((float)_physics.Position.X, (float)_physics.Position.Y);
                    VirtualBaseInput.VirtualPosition = vPos;
                    _hotSwitch.NotifyVirtualCursorSynced(vPos);
                    _hotSwitch.NotifyNativeMouseInjected();
                    VirtualBaseInput.VirtualMouse0Held = true;
                    VirtualBaseInput.VirtualMouse0Down = true;
                    _mouse0DownActive = true;
                    _isNativeLeftClickHeld = true;
                }
            }
            if (IsActionReleased(GamepadSettings.Instance.ActionGrabPlace, GamepadButton.A))
            {
                if (ContextPromptBar.Instance != null && ContextPromptBar.Instance.IsDraggingBar)
                {
                    ContextPromptBar.Instance.EndDrag();
                    _hasMovedSignificantlyWhileHoldingA = false;
                    return;
                }

                bool heldLongDrag = _stateMachine.Mode == DragMode.HoldToDrag
                                    || (_hasMovedSignificantlyWhileHoldingA && (Time.unscaledTime - _grabStartedAt) >= 0.28f);

                if (_isBatchGroupDragging || _bridge.IsGroupDraggingItems())
                {
                    if (heldLongDrag)
                    {
                        _bridge.TryEndGroupDrag(cancelled: false);
                        _isBatchGroupDragging = false;
                        _hotSwitch.NotifyNativeMouseInjected();
                        VirtualBaseInput.VirtualMouse0Held = false;
                        VirtualBaseInput.VirtualMouse0Up = true;
                        _mouse0UpActive = true;
                        Debug.Log("[GamepadAccess] BatchAction=ReleasePlace");
                    }
                }
                else if (_stateMachine.IsDragging)
                {
                    if (_stateMachine.Mode == DragMode.HoldToDrag)
                    {
                        _stateMachine.HandleButtonA_Up();
                    }
                    else if (_hasMovedSignificantlyWhileHoldingA && (Time.unscaledTime - _grabStartedAt) >= 0.28f)
                    {
                        // 兼容习惯“长按 A 拖拽后松手放下”的操作手感：点按快放则保持锁存，按住拖走后松开则顺手入槽
                        _stateMachine.HandleButtonA_Down();
                        Debug.Log("[GamepadAccess] ItemAction=HoldReleasePlace");
                    }
                }
                else if (_isVirtualBoxSelecting)
                {
                    _isVirtualBoxSelecting = false;
                    _hotSwitch.NotifyNativeMouseInjected();
                    VirtualBaseInput.VirtualMouse0Held = false;
                    VirtualBaseInput.VirtualMouse0Up = true;
                    _mouse0UpActive = true;
                }
                else if (_isNativeLeftClickHeld)
                {
                    _isNativeLeftClickHeld = false;
                    _hotSwitch.NotifyNativeMouseInjected();
                    VirtualBaseInput.VirtualMouse0Held = false;
                    VirtualBaseInput.VirtualMouse0Up = true;
                    _mouse0UpActive = true;
                }
                _hasMovedSignificantlyWhileHoldingA = false;
            }

            // 取消 / 返回 / 弹回 / 关窗 (默认 B)
            if (IsActionPressed(GamepadSettings.Instance.ActionCancelBack, GamepadButton.B))
            {
                if (ContextPromptBar.Instance != null && ContextPromptBar.Instance.IsDraggingBar)
                {
                    ContextPromptBar.Instance.EndDrag();
                }
                else if (_isBatchGroupDragging || _bridge.IsGroupDraggingItems())
                {
                    _bridge.TryEndGroupDrag(cancelled: true);
                    _isBatchGroupDragging = false;
                    VirtualBaseInput.VirtualMouse0Held = false;
                    VirtualBaseInput.VirtualMouse0Up = true;
                    _mouse0UpActive = true;
                    Debug.Log("[GamepadAccess] BatchAction=Cancel");
                }
                else if (_stateMachine.IsDragging)
                {
                    _stateMachine.HandleButtonB_Down();
                    Debug.Log("[GamepadAccess] ItemAction=CancelSpringBack");
                }
                else if (_bridge.CancelMultiSelectIfActive())
                {
                    _isVirtualBoxSelecting = false;
                    VirtualBaseInput.VirtualMouse0Held = false;
                    Debug.Log("[GamepadAccess] BatchAction=ClearSelection");
                }
                else
                {
                    HandleBackOrCancel(openOptionsIfIdle: false);
                }
            }

            // 顺时针旋转 / 放大镜切倍 / 议价盘问 / 双击打开物品 / 推进客户对话 (默认 X；拖拽时 LT 逆时针，RT 顺时针)
            if (IsActionPressed(GamepadSettings.Instance.ActionRotateCW, GamepadButton.X))
            {
                if (_stateMachine.IsDragging)
                {
                    _stateMachine.HandleButtonX_Down();
                }
                else if (_bridge.IsMagnifyingMode())
                {
                    _bridge.TryToggleMagnifyZoom();
                }
                else if (!_bridge.IsOptionsOpen() && !_bridge.IsPriorityConfirmOrEscapeOpen() &&
                         _bridge.IsNegotiationTabletOpen() && !_bridge.IsHoveringItem())
                {
                    _bridge.TryNegotiationInterrogate();
                }
                else if (_bridge.TryOpenOrActivateHoveredItem())
                {
                    Debug.Log("[GamepadAccess] ItemAction=DoubleClickOpen");
                }
                else if (TryDetectGameWindow() && !IsAnyModTerminalOpen() &&
                         !_bridge.IsOptionsOpen() && !_bridge.IsPriorityConfirmOrEscapeOpen())
                {
                    // 空闲未悬停物品时：一键推进对话
                    _bridge.TryAdvanceDialogueOrNegotiate();
                }
            }

            if (_stateMachine.IsDragging)
            {
                if (_gamepadState.WasPressed(GamepadButton.LT) && !IsButtonBoundElsewhere(GamepadButton.LT))
                {
                    _bridge.RotateHeldItemCCW();
                }
                if (_gamepadState.WasPressed(GamepadButton.RT) && !IsButtonBoundElsewhere(GamepadButton.RT))
                {
                    _bridge.RotateHeldItemCW();
                }
            }

            // 水平翻转（拖拽中） / 砍价议价开关（平板界面） / 开关放大镜精检模式（店内空闲）(默认 Y)
            if (IsActionPressed(GamepadSettings.Instance.ActionFlip, GamepadButton.Y))
            {
                if (_stateMachine.IsDragging)
                {
                    _stateMachine.HandleButtonY_Down();
                }
                else if (_bridge.IsMagnifyingMode())
                {
                    _bridge.ToggleMagnifyingMode();
                }
                else if (!_bridge.IsOptionsOpen() && !_bridge.IsPriorityConfirmOrEscapeOpen() &&
                         _bridge.IsNegotiationTabletOpen())
                {
                    _bridge.TryNegotiationToggleBargain();
                }
                else if (TryDetectGameWindow() && !IsAnyModTerminalOpen() &&
                         !_bridge.IsOptionsOpen() && !_bridge.IsBlockingShopModalOpen())
                {
                    _bridge.ToggleMagnifyingMode();
                }
            }
        }

        private void HandleBackOrCancel(bool openOptionsIfIdle = false)
        {
            // 0. 优先关闭原版整理菜单或物品右键菜单，以及退出放大镜模式
            if (_bridge.CloseContextOrSortMenusIfOpen())
            {
                return;
            }
            if (!openOptionsIfIdle && _bridge.ExitMagnifyingModeIfActive())
            {
                return;
            }

            // 1. 检查各大模组顶层弹窗并关闭
            if (TryCloseTopModWindow())
            {
                return;
            }

            // 2. 若官方选项界面正开启，直接关闭它
            try
            {
                if (GameOptionUIManager.Instance != null && GameOptionUIManager.Instance.IsOpen)
                {
                    GameOptionUIManager.Instance.CloseUI();
                    return;
                }
            }
            catch { }

            // 2.5 若官方子面板（砍价/平板/电话/档案本/客源/日结）正开启，按优先级逐层关闭
            if (_bridge.TryCloseTopVanillaSubPanel())
            {
                return;
            }

            // 3. 若在游戏店内且有打开的原版窗口，调用原版 ResolveEscape
            try
            {
                if (StoreUIManager.Instance != null && StoreUIManager.Instance.ResolveEscape())
                {
                    return;
                }
                if (WindowsHandler.current != null && _windowsCloseLastMethod != null &&
                    (bool)_windowsCloseLastMethod.Invoke(WindowsHandler.current, null))
                {
                    return;
                }
            }
            catch { }

            // 4. 寻找当前激活界面的通用关闭按钮 (Close / Cancel / Back / Exit) 并触发点击
            try
            {
                var allButtons = UnityEngine.UI.Selectable.allSelectablesArray;
                if (allButtons != null)
                {
                    for (int i = 0; i < allButtons.Length; i++)
                    {
                        var btn = allButtons[i] as UnityEngine.UI.Button;
                        if (btn != null && btn.isActiveAndEnabled && btn.interactable)
                        {
                            string lower = btn.name.ToLowerInvariant();
                            if (lower.Contains("close") || lower.Contains("cancel") || lower.Contains("exit") || lower == "back" || lower == "btnclose")
                            {
                                var canvas = btn.GetComponentInParent<Canvas>();
                                if (canvas != null && canvas.gameObject.activeInHierarchy)
                                {
                                    btn.onClick.Invoke();
                                    return;
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            // 5. Menu 键兜底：当前没有任何弹窗时，直接打开游戏官方设置/菜单界面
            if (openOptionsIfIdle)
            {
                try
                {
                    if (GameOptionUIManager.Instance != null && !GameOptionUIManager.Instance.IsOpen)
                    {
                        GameOptionUIManager.Instance.OpenUI();
                    }
                }
                catch { }
            }
        }

        private static bool IsVanillaGameCanvas(Canvas c)
        {
            if (c == null) return true;
            var go = c.gameObject;
            string n = go.name ?? string.Empty;
            if (n.StartsWith("Gamepad", StringComparison.Ordinal) || n.StartsWith("[DeepSpaceGamepadAccess", StringComparison.Ordinal))
            {
                return true;
            }
            if (go.GetComponentInParent<GameOptionUIManager>() != null ||
                go.GetComponentInParent<EscapeUIManager>() != null ||
                go.GetComponentInParent<GenericConfirmationUIManager>() != null ||
                go.GetComponentInParent<StoreUIManager>() != null ||
                go.GetComponentInParent<TutorialUIManager>() != null ||
                go.GetComponentInParent<DialogUIManager>() != null ||
                go.GetComponentInParent<DialoguePhoneUIManager>() != null ||
                go.GetComponentInParent<MainMenuUIController>() != null ||
                go.GetComponentInParent<RenderHandler>() != null ||
                go.GetComponentInParent<NegociationUIManager>() != null ||
                go.GetComponentInParent<BargainUIManager>() != null ||
                go.GetComponentInParent<EndOfDayUIManager>() != null ||
                go.GetComponentInParent<PhoneUIManager>() != null ||
                go.GetComponentInParent<NotebookUIManager>() != null ||
                go.GetComponentInParent<ClienteleUIManager>() != null ||
                go.GetComponentInParent<MapUIManager>() != null)
            {
                return true;
            }
            return false;
        }

        private static Canvas? FindTopModTerminalCanvas()
        {
            int frame = Time.frameCount;
            if (_cachedTopModCanvasFrame == frame)
            {
                return _cachedTopModCanvas;
            }

            Canvas? topCanvas = null;
            int bestOrder = int.MinValue;
            try
            {
                var selectables = UnityEngine.UI.Selectable.allSelectablesArray;
                if (selectables != null)
                {
                    for (int i = 0; i < selectables.Length; i++)
                    {
                        var sel = selectables[i];
                        if (sel == null || !sel.isActiveAndEnabled || !sel.interactable) continue;
                        var canvas = sel.GetComponentInParent<Canvas>();
                        if (canvas == null || !canvas.isActiveAndEnabled || !canvas.gameObject.activeInHierarchy) continue;

                        Canvas rootCanvas = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
                        int order = rootCanvas.sortingOrder;
                        if (order < 800 || order >= 31990) continue;
                        if (IsVanillaGameCanvas(rootCanvas)) continue;

                        if (order > bestOrder)
                        {
                            bestOrder = order;
                            topCanvas = rootCanvas;
                        }
                    }
                }
            }
            catch { }

            _cachedTopModCanvasFrame = frame;
            _cachedTopModCanvas = topCanvas;
            return topCanvas;
        }

        private static bool IsAnyModTerminalOpen()
        {
            return FindTopModTerminalCanvas() != null;
        }

        private static bool TryCloseTopModWindow()
        {
            try
            {
                if (_lastModCloseFrame == Time.frameCount) return true;
                var topCanvas = FindTopModTerminalCanvas();
                if (topCanvas == null) return false;

                var buttons = topCanvas.GetComponentsInChildren<UnityEngine.UI.Button>(false);
                for (int i = 0; i < buttons.Length; i++)
                {
                    var btn = buttons[i];
                    if (btn == null || !btn.isActiveAndEnabled || !btn.interactable || !btn.gameObject.activeInHierarchy) continue;
                    string lower = (btn.gameObject.name ?? string.Empty).ToLowerInvariant();
                    if (lower.Contains("close") || lower == "cancelbtn" || lower.Contains("btnclose") || lower.Contains("exit"))
                    {
                        _lastModCloseFrame = Time.frameCount;
                        btn.onClick.Invoke();
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private void HandleAnchorJumps()
        {
            if (IsActionPressed(GamepadSettings.Instance.ActionJumpPrev, GamepadButton.LB))
            {
                HandleContextualBumper(-1, StoreAnchor.MainStorage);
            }
            if (IsActionPressed(GamepadSettings.Instance.ActionJumpNext, GamepadButton.RB))
            {
                HandleContextualBumper(1, StoreAnchor.Counter);
            }
        }

        private void HandleContextualBumper(int delta, StoreAnchor shopAnchor)
        {
            if (TrySwitchModTab(delta)) return;
            if (_bridge.IsOptionsOpen() && !_stateMachine.IsDragging && !_isBatchGroupDragging)
            {
                ApplyScrollPageJump(new Vector2((float)_physics.Position.X, (float)_physics.Position.Y), delta < 0 ? +1f : -1f);
                return;
            }
            if (_bridge.IsPriorityConfirmOrEscapeOpen() || _bridge.IsContextOrSortMenuOpen())
            {
                return;
            }
            if (!_stateMachine.IsDragging && !_isBatchGroupDragging && _bridge.IsNegotiationTabletOpen())
            {
                _bridge.TryNegotiationCycleOffer(delta);
                return;
            }
            if (TryDetectGameWindow() && (_stateMachine.IsDragging || _isBatchGroupDragging || !_bridge.IsBlockingShopModalOpen()))
            {
                RadialContextWheel.JumpToAnchorAction?.Invoke(shopAnchor);
            }
        }

        private static bool TrySwitchModTab(int delta)
        {
            try
            {
                var topCanvas = FindTopModTerminalCanvas();
                if (topCanvas == null) return false;

                string targetName = delta < 0 ? "prev" : "next";
                var buttons = topCanvas.GetComponentsInChildren<UnityEngine.UI.Button>(false);
                for (int i = 0; i < buttons.Length; i++)
                {
                    var btn = buttons[i];
                    if (btn == null || !btn.isActiveAndEnabled || !btn.interactable || !btn.gameObject.activeInHierarchy) continue;
                    string lower = (btn.gameObject.name ?? string.Empty).ToLowerInvariant();
                    if (lower.Contains(targetName))
                    {
                        btn.onClick.Invoke();
                        return true;
                    }
                }

                // 若无 Prev/Next 翻页按钮，则查找 TabBar 容器并按左右方向轮循其页签按钮
                var transforms = topCanvas.GetComponentsInChildren<Transform>(false);
                for (int i = 0; i < transforms.Length; i++)
                {
                    var tr = transforms[i];
                    if (tr == null || !tr.gameObject.activeInHierarchy) continue;
                    if (string.Equals(tr.gameObject.name, "TabBar", StringComparison.OrdinalIgnoreCase))
                    {
                        var tabBtns = new List<UnityEngine.UI.Button>();
                        for (int c = 0; c < tr.childCount; c++)
                        {
                            var b = tr.GetChild(c).GetComponent<UnityEngine.UI.Button>();
                            if (b != null && b.isActiveAndEnabled && b.interactable && b.gameObject.activeInHierarchy)
                            {
                                tabBtns.Add(b);
                            }
                        }
                        if (tabBtns.Count > 1)
                        {
                            _lastModTabIdx = ((_lastModTabIdx + delta) % tabBtns.Count + tabBtns.Count) % tabBtns.Count;
                            tabBtns[_lastModTabIdx].onClick.Invoke();
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] LB/RB tab switch warning: {ex.Message}");
            }
            return false;
        }
    }
}
