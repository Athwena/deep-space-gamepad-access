using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using DeepSpaceGamepadAccess.Config;
using DeepSpaceGamepadAccess.Core;
using DeepSpaceGamepadAccess.UI;

namespace DeepSpaceGamepadAccess.Adapter
{
    /// <summary>
    /// 游戏原版按键设置系统（KeyBindHelper / GameOptionUIManager）手柄扩展补丁
    /// 1. 允许在设置面板中绑定全部手柄按键（含 ABXY / LB RB / LT RT / View Menu / LS RS / 十字键），自动去抖防误触点击瞬绑
    /// 2. 切换「手柄键标风格」时立即同步 pendingKeys、推荐预设键位、选项按钮文字、底部提示栏及教程提示文本
    /// 3. 修复点击 Apply 后旧 pendingKeys 覆盖手柄预设的隐患
    /// </summary>
    public static class KeyBindGamepadPatch
    {
        public const KeyCode ExtendedLT = KeyCode.JoystickButton10;
        public const KeyCode ExtendedRT = KeyCode.JoystickButton11;
        public const KeyCode ExtendedDPadUp = KeyCode.JoystickButton12;
        public const KeyCode ExtendedDPadDown = KeyCode.JoystickButton13;
        public const KeyCode ExtendedDPadLeft = KeyCode.JoystickButton14;
        public const KeyCode ExtendedDPadRight = KeyCode.JoystickButton15;

        public static GamepadButton LatestXInputPressedEdges { get; set; } = GamepadButton.None;
        public static bool SuppressLegacyJoystickKeysDuringCapture { get; set; } = false;
        public static Func<GamepadButton>? PollNormalizedCaptureEdges { get; set; }
        public static Func<bool>? IsNormalizedControllerConnected { get; set; }
        private static float _captureStartTime = -10f;
        private static bool _syncingOptionsUI = false;
        private static float _lastPsHintTime = -30f;

        public static bool IsChinese => ModEntry.IsChinese;

        private const string ModId = "deep_space_gamepad_access";

        private static readonly FieldInfo? _optionWindowField =
            typeof(GameOptionUIManager).GetField("window", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _optionPendingKeysField =
            typeof(GameOptionUIManager).GetField("pendingKeys", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _refreshKeyBindButtonMethod =
            typeof(GameOptionUIManager).GetMethod("RefreshKeyBindButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _windowElementsField =
            typeof(CustomUIWindow).GetField("elements", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static CustomUIElement? TryGetRawElement(CustomUIWindow? win, string exactId)
        {
            if (win == null || string.IsNullOrEmpty(exactId)) return null;
            try
            {
                if (_windowElementsField?.GetValue(win) is Dictionary<string, CustomUIElement> dict)
                {
                    return dict.TryGetValue(exactId, out var elem) ? elem : null;
                }
            }
            catch { }
            return win.Get(exactId);
        }

        private static CustomUIElement? TryGetWindowElement(CustomUIWindow? win, string id)
        {
            if (win == null || string.IsNullOrEmpty(id)) return null;
            return TryGetRawElement(win, ModId + ":" + id) ?? TryGetRawElement(win, id);
        }

        public static string GetShortButtonLabel(KeyCode key, KeymarkStyle style)
        {
            if (key < KeyCode.JoystickButton0 || key > KeyCode.JoystickButton19)
            {
                return key.ToString();
            }

            int index = key - KeyCode.JoystickButton0;
            if (ControlProfileMapper.IsPlayStationStyle(style))
            {
                return index switch
                {
                    0 => "×",
                    1 => "○",
                    2 => "□",
                    3 => "△",
                    4 => "L1",
                    5 => "R1",
                    6 => "Share",
                    7 => "Options",
                    8 => "L3",
                    9 => "R3",
                    10 => "L2",
                    11 => "R2",
                    12 => "↑",
                    13 => "↓",
                    14 => "←",
                    15 => "→",
                    _ => $"P{index}"
                };
            }

            if (style == KeymarkStyle.NintendoSwitch)
            {
                return index switch
                {
                    0 => "B",
                    1 => "A",
                    2 => "Y",
                    3 => "X",
                    4 => "L",
                    5 => "R",
                    6 => "-",
                    7 => "+",
                    8 => "LS",
                    9 => "RS",
                    10 => "ZL",
                    11 => "ZR",
                    12 => "↑",
                    13 => "↓",
                    14 => "←",
                    15 => "→",
                    _ => $"P{index}"
                };
            }

            return index switch
            {
                0 => "A",
                1 => "B",
                2 => "X",
                3 => "Y",
                4 => "LB",
                5 => "RB",
                6 => "View",
                7 => "Menu",
                8 => "LS",
                9 => "RS",
                10 => "LT",
                11 => "RT",
                12 => "↑",
                13 => "↓",
                14 => "←",
                15 => "→",
                _ => $"P{index}"
            };
        }

        public static string GetActionChipIconKey(KeyCode key, KeymarkStyle style)
        {
            if (key < KeyCode.JoystickButton0 || key > KeyCode.JoystickButton19)
            {
                return key.ToString().ToLowerInvariant();
            }

            int index = key - KeyCode.JoystickButton0;
            if (ControlProfileMapper.IsPlayStationStyle(style))
            {
                return index switch
                {
                    0 => "ps_cross",
                    1 => "ps_circle",
                    2 => "ps_square",
                    3 => "ps_triangle",
                    4 => "ps_l1",
                    5 => "ps_r1",
                    6 => "ps_share",
                    7 => "ps_options",
                    8 => "ps_l3",
                    9 => "ps_r3",
                    10 => "ps_l2r2",
                    11 => "ps_l2r2",
                    12 => "dpad_up",
                    13 => "dpad_down",
                    14 => "dpad_left",
                    15 => "dpad_right",
                    _ => $"pad{index}"
                };
            }

            if (style == KeymarkStyle.NintendoSwitch)
            {
                return index switch
                {
                    0 => "button_b",
                    1 => "button_a",
                    2 => "button_y",
                    3 => "button_x",
                    4 => "ns_lb",
                    5 => "ns_rb",
                    6 => "ns_minus",
                    7 => "ns_plus",
                    8 => "stick_l_press",
                    9 => "stick_r_press",
                    10 => "ns_zlzr",
                    11 => "ns_zlzr",
                    12 => "dpad_up",
                    13 => "dpad_down",
                    14 => "dpad_left",
                    15 => "dpad_right",
                    _ => $"pad{index}"
                };
            }

            return index switch
            {
                0 => "button_a",
                1 => "button_b",
                2 => "button_x",
                3 => "button_y",
                4 => "bumper_lb",
                5 => "bumper_rb",
                6 => "button_view",
                7 => "button_menu",
                8 => "stick_l_press",
                9 => "stick_r_press",
                10 => "trigger_lt",
                11 => "trigger_rt",
                12 => "dpad_up",
                13 => "dpad_down",
                14 => "dpad_left",
                15 => "dpad_right",
                _ => $"pad{index}"
            };
        }

        public static string FormatGamepadButtonName(KeyCode key, KeymarkStyle style)
        {
            if (key < KeyCode.JoystickButton0 || key > KeyCode.JoystickButton19)
            {
                return key.ToString();
            }

            int index = key - KeyCode.JoystickButton0;
            bool isZh = IsChinese;

            switch (style)
            {
                case KeymarkStyle.PlayStation:
                case KeymarkStyle.PlayStationCircleConfirm:
                    return index switch
                    {
                        0 => "[×]",
                        1 => "[○]",
                        2 => isZh ? "[□ 方块]" : "[Square]",
                        3 => isZh ? "[△ 三角]" : "[Triangle]",
                        4 => "[L1]",
                        5 => "[R1]",
                        6 => isZh ? "[Share / 触控板]" : "[Share / Touchpad]",
                        7 => "[Options]",
                        8 => isZh ? "[L3 下压]" : "[L3]",
                        9 => isZh ? "[R3 下压]" : "[R3]",
                        10 => "[L2]",
                        11 => "[R2]",
                        12 => isZh ? "[十字键上]" : "[D-Up]",
                        13 => isZh ? "[十字键下]" : "[D-Down]",
                        14 => isZh ? "[十字键左]" : "[D-Left]",
                        15 => isZh ? "[十字键右]" : "[D-Right]",
                        _ => isZh ? $"[手柄{index}]" : $"[Pad{index}]"
                    };

                case KeymarkStyle.NintendoSwitch:
                    return index switch
                    {
                        0 => "[B]",
                        1 => "[A]",
                        2 => "[Y]",
                        3 => "[X]",
                        4 => "[L]",
                        5 => "[R]",
                        6 => "[-]",
                        7 => "[+]",
                        8 => isZh ? "[LS 下压]" : "[LS]",
                        9 => isZh ? "[RS 下压]" : "[RS]",
                        10 => "[ZL]",
                        11 => "[ZR]",
                        12 => isZh ? "[十字键上]" : "[D-Up]",
                        13 => isZh ? "[十字键下]" : "[D-Down]",
                        14 => isZh ? "[十字键左]" : "[D-Left]",
                        15 => isZh ? "[十字键右]" : "[D-Right]",
                        _ => isZh ? $"[手柄{index}]" : $"[Pad{index}]"
                    };

                case KeymarkStyle.Xbox:
                default:
                    return index switch
                    {
                        0 => isZh ? "[A] 键" : "[A]",
                        1 => isZh ? "[B] 键" : "[B]",
                        2 => isZh ? "[X] 键" : "[X]",
                        3 => isZh ? "[Y] 键" : "[Y]",
                        4 => "[LB]",
                        5 => "[RB]",
                        6 => "[View]",
                        7 => "[Menu]",
                        8 => isZh ? "[LS 下压]" : "[LS]",
                        9 => isZh ? "[RS 下压]" : "[RS]",
                        10 => "[LT]",
                        11 => "[RT]",
                        12 => isZh ? "[十字键上]" : "[D-Up]",
                        13 => isZh ? "[十字键下]" : "[D-Down]",
                        14 => isZh ? "[十字键左]" : "[D-Left]",
                        15 => isZh ? "[十字键右]" : "[D-Right]",
                        _ => isZh ? $"[手柄{index}]" : $"[Pad{index}]"
                    };
            }
        }

        internal static void SyncOptionsUIFromStyle(GameOptionUIManager mgr, KeymarkStyle newStyle, bool applyPreset)
        {
            if (_syncingOptionsUI || mgr == null || !mgr.IsOpen) return;
            _syncingOptionsUI = true;
            try
            {
                if (applyPreset)
                {
                    GamepadSettings.Instance.ApplyLayoutPreset(newStyle);
                    GamepadSettings.Save();
                }

                var win = _optionWindowField?.GetValue(mgr) as CustomUIWindow;
                var pendingKeys = _optionPendingKeysField?.GetValue(mgr) as Dictionary<string, KeyCode>;
                var section = GameOptionRegistry.FindSection(ModId + ":gamepad_section") ?? GameOptionRegistry.FindSection("gamepad_section");

                if (section != null && win != null)
                {
                    foreach (var entry in section.entries)
                    {
                        if (entry == null) continue;

                        if (pendingKeys != null && entry.getKey != null && pendingKeys.ContainsKey(entry.id))
                        {
                            if (applyPreset)
                            {
                                try { pendingKeys[entry.id] = entry.getKey(); } catch { }
                            }
                            _refreshKeyBindButtonMethod?.Invoke(mgr, new object[] { entry.id });
                        }

                        var lblElem = TryGetRawElement(win, "label_" + entry.id);
                        if (lblElem != null && entry.label != null)
                        {
                            try
                            {
                                string lbl = entry.label();
                                lblElem.SetText($"{lbl} <link=\"gameopt:{entry.id}\"><sprite name=\"info\" tint=1></link>");
                            }
                            catch { }
                        }
                    }
                }

                ContextPromptBar.Instance?.RefreshImmediate();
                AdaptivePromptManager.Instance?.RefreshPromptsImmediate();
                RadialContextWheel.Instance?.RefreshLocalizedLabels();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] SyncOptionsUIFromStyle warning: {ex.Message}");
            }
            finally
            {
                _syncingOptionsUI = false;
            }
        }

        internal static void SyncPromptBarControlsToOpenOptions()
        {
            var mgr = GameOptionUIManager.Instance;
            if (mgr == null || !mgr.IsOpen) return;
            try
            {
                var win = _optionWindowField?.GetValue(mgr) as CustomUIWindow;
                if (win == null) return;

                var vis = TryGetWindowElement(win, "prompt_bar_visible");
                if (vis != null && vis.IsAlive) vis.SetBool(GamepadSettings.Instance.ShowPromptBar, false);

                var dock = TryGetWindowElement(win, "prompt_bar_position");
                if (dock != null && dock.IsAlive) dock.SetIndex((int)GamepadSettings.Instance.PromptBarPosition, false);

                var lockEl = TryGetWindowElement(win, "prompt_bar_locked");
                if (lockEl != null && lockEl.IsAlive) lockEl.SetBool(GamepadSettings.Instance.PromptBarLocked, false);

                var op = TryGetWindowElement(win, "prompt_bar_opacity");
                if (op != null && op.IsAlive) op.SetFloat(Mathf.Round((1f - Mathf.Clamp(GamepadSettings.Instance.PromptBarOpacity, 0.20f, 1.00f)) * 100f), false);

                var sc = TryGetWindowElement(win, "prompt_bar_scale");
                if (sc != null && sc.IsAlive) sc.SetFloat(GamepadSettings.Instance.PromptBarScale * 100f, false);
            }
            catch { }
        }

        internal static void NotifyPlayStationSteamHint(GameOptionUIManager? mgr = null)
        {
            if (Time.unscaledTime - _lastPsHintTime < 8f) return;
            _lastPsHintTime = Time.unscaledTime;

            string msg = IsChinese
                ? "未检测到 PS 手柄实体输入：若只有右摇杆/R2 有效，说明 Steam 套用了桌面键鼠模板\n请在 Steam 库右键游戏 → 属性 → 控制器 → 设为「启用 Steam 输入」并在 Shift+Tab 选「手柄」布局"
                : "No PS controller signal detected: if only R-Stick & R2 work, Steam mapped gamepad to Mouse+WASD\nSet Steam Properties -> Controller -> Enable Steam Input, then pick Gamepad layout in Shift+Tab";
            ContextPromptBar.Instance?.ShowToast(msg, 7.5f, isWarning: true);
            try
            {
                if (mgr != null)
                {
                    var setStatus = typeof(GameOptionUIManager).GetMethod("SetKeyBindStatus", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    setStatus?.Invoke(mgr, new object[] { msg.Replace("\n", " | ") });
                }
            }
            catch { }
            Debug.LogWarning($"[GamepadAccess] {msg}");
        }

        [HarmonyPatch(typeof(GameOptionUIManager), "RefreshRules")]
        public static class GameOptionRefreshRulesPatch
        {
            public static void Postfix(GameOptionUIManager __instance)
            {
                if (_syncingOptionsUI || __instance == null || !__instance.IsOpen) return;
                try
                {
                    var win = _optionWindowField?.GetValue(__instance) as CustomUIWindow;
                    if (win == null) return;

                    var dd = TryGetWindowElement(win, "keymark_style");
                    if (dd != null && dd.IsAlive)
                    {
                        int idx = dd.GetIndex();
                        if (Enum.IsDefined(typeof(KeymarkStyle), idx))
                        {
                            var selectedStyle = (KeymarkStyle)idx;
                            if (selectedStyle != GamepadSettings.Instance.KeymarkStyle)
                            {
                                GamepadSettings.Instance.HasUserSelectedKeymarkStyle = true;
                                SyncOptionsUIFromStyle(__instance, selectedStyle, applyPreset: true);
                                if (ControlProfileMapper.IsPlayStationStyle(selectedStyle) && !GamepadController.IsHardwareConnected)
                                {
                                    NotifyPlayStationSteamHint(__instance);
                                }
                            }
                        }
                    }

                    // 实时预览引导栏开关、锁定状态、透明度、缩放与停靠位置（未点应用前不写死，关闭取消时自动还原）
                    var visElem = TryGetWindowElement(win, "prompt_bar_visible");
                    var lockElem = TryGetWindowElement(win, "prompt_bar_locked");
                    var opElem = TryGetWindowElement(win, "prompt_bar_opacity");
                    var scElem = TryGetWindowElement(win, "prompt_bar_scale");
                    var dockElem = TryGetWindowElement(win, "prompt_bar_position");
                    bool pShow = (visElem != null && visElem.IsAlive) ? visElem.GetBool() : GamepadSettings.Instance.ShowPromptBar;
                    bool pLocked = (lockElem != null && lockElem.IsAlive) ? lockElem.GetBool() : GamepadSettings.Instance.PromptBarLocked;
                    float pOpacity = (opElem != null && opElem.IsAlive)
                        ? Mathf.Clamp(1f - (opElem.GetFloat() / 100f), 0.20f, 1.00f)
                        : GamepadSettings.Instance.PromptBarOpacity;
                    float pScale = (scElem != null && scElem.IsAlive) ? Mathf.Clamp(scElem.GetFloat() / 100f, 0.75f, 1.25f) : GamepadSettings.Instance.PromptBarScale;
                    PromptBarDockPreset pDock = (dockElem != null && dockElem.IsAlive && Enum.IsDefined(typeof(PromptBarDockPreset), dockElem.GetIndex()))
                        ? (PromptBarDockPreset)dockElem.GetIndex()
                        : GamepadSettings.Instance.PromptBarPosition;
                    ContextPromptBar.Instance?.SetPreviewOverride(pShow, pOpacity, pScale, pDock, pLocked);
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(GameOptionUIManager), "OnApplySetting")]
        public static class GameOptionOnApplyPatch
        {
            public static void Prefix(GameOptionUIManager __instance)
            {
                if (__instance == null || !__instance.IsOpen) return;
                try
                {
                    var win = _optionWindowField?.GetValue(__instance) as CustomUIWindow;
                    var dd = TryGetWindowElement(win, "keymark_style");
                    if (dd != null && dd.IsAlive)
                    {
                        int idx = dd.GetIndex();
                        if (Enum.IsDefined(typeof(KeymarkStyle), idx) && (KeymarkStyle)idx != GamepadSettings.Instance.KeymarkStyle)
                        {
                            GamepadSettings.Instance.HasUserSelectedKeymarkStyle = true;
                            SyncOptionsUIFromStyle(__instance, (KeymarkStyle)idx, applyPreset: true);
                        }
                    }
                }
                catch { }
            }

            public static void Postfix(GameOptionUIManager __instance)
            {
                if (__instance == null || !__instance.IsOpen) return;
                ContextPromptBar.Instance?.ClearPreviewOverride();
                SyncOptionsUIFromStyle(__instance, GamepadSettings.Instance.KeymarkStyle, applyPreset: false);
                ContextPromptBar.Instance?.SyncSettingsChanged(snapPositionImmediately: true);
                CheckAndNotifyKeybindConflicts(__instance);
            }
        }

        internal static void CheckAndNotifyKeybindConflicts(GameOptionUIManager? mgr = null)
        {
            var s = GamepadSettings.Instance;
            var entries = new List<KeybindEntry>
            {
                new KeybindEntry("ActionGrabPlace", "点按抓取/放置", "Grab / Place", (int)s.ActionGrabPlace, KeybindScope.Global),
                new KeybindEntry("ActionCancelBack", "取消与返回", "Cancel / Back", (int)s.ActionCancelBack, KeybindScope.Global),
                new KeybindEntry("ActionRotateCW", "顺转/检查/推进对话", "Rotate / Inspect / Advance", (int)s.ActionRotateCW, KeybindScope.Global),
                new KeybindEntry("ActionFlip", "翻转/开关放大镜/砍价", "Flip / Magnifier / Bargain", (int)s.ActionFlip, KeybindScope.Global),
                new KeybindEntry("ActionJumpPrev", "区域前切 / 上一页", "Jump Prev / Prev Tab", (int)s.ActionJumpPrev, KeybindScope.Global),
                new KeybindEntry("ActionJumpNext", "区域后切 / 下一页", "Jump Next / Next Tab", (int)s.ActionJumpNext, KeybindScope.Global),
                new KeybindEntry("ActionRadialWheel", "8向情景轮盘", "8-Way Radial Wheel", (int)s.ActionRadialWheel, KeybindScope.ShopFloor),
                new KeybindEntry("ActionTogglePromptBar", "开关按键引导栏", "Toggle Prompt Bar", (int)s.ActionTogglePromptBar, KeybindScope.Global),
                new KeybindEntry("ActionCallNextCustomer", "呼叫下一位顾客", "Call Next Customer", (int)s.ActionCallNextCustomer, KeybindScope.ShopFloor),
                new KeybindEntry("ToggleModKey", "手柄接管开关热键", "Gamepad Toggle", (int)s.ToggleModKey, KeybindScope.Global),

                // 系统固定核心功能键：用于提示改键撞车导致固定功能让位
                new KeybindEntry("FixedRS", "RS 整理/吸附", "RS Sort / Snap", (int)KeyCode.JoystickButton9, KeybindScope.ShopFloor, isFixedSystem: true),
                new KeybindEntry("FixedMenu", "Menu 暂停/选项", "Menu Pause/Options", (int)KeyCode.JoystickButton7, KeybindScope.Global, isFixedSystem: true),
                new KeybindEntry("FixedLT", "LT 精确减速/逆转/翻页", "LT Precision/Rotate/Page", (int)ExtendedLT, KeybindScope.Global, isFixedSystem: true),
                new KeybindEntry("FixedRT", "RT 加速/顺转/翻页", "RT Boost/Rotate/Page", (int)ExtendedRT, KeybindScope.Global, isFixedSystem: true)
            };

            if (s.DPadShopMode == DPadShopMode.ShopShortcuts)
            {
                entries.Add(new KeybindEntry("FixedDPadUp", "十字键↑ 开关卷帘门", "D-Up Shutter", (int)ExtendedDPadUp, KeybindScope.ShopFloor, isFixedSystem: true));
                entries.Add(new KeybindEntry("FixedDPadLeft", "十字键← 开关平板", "D-Left Tablet", (int)ExtendedDPadLeft, KeybindScope.ShopFloor, isFixedSystem: true));
                entries.Add(new KeybindEntry("FixedDPadRight", "十字键→ 转移柜台", "D-Right Transfer", (int)ExtendedDPadRight, KeybindScope.ShopFloor, isFixedSystem: true));
            }

            var conflicts = KeybindConflictDetector.Detect(entries);
            if (conflicts.Count == 0) return;

            bool zh = IsChinese;
            var style = s.KeymarkStyle;
            var first = conflicts[0];
            string keyLabel = FormatGamepadButtonName((KeyCode)first.SharedKeyCodeInt, style);
            string aName = zh ? first.First.ZhLabel : first.First.EnLabel;
            string bName = zh ? first.Second.ZhLabel : first.Second.EnLabel;

            string msg = conflicts.Count == 1
                ? (zh
                    ? $"按键冲突提示：[{aName}] 与 [{bName}] 均绑定为 {keyLabel}，同场景下原功能已失效"
                    : $"Key Conflict: [{aName}] and [{bName}] share {keyLabel}; original binding shadowed")
                : (zh
                    ? $"检测到 {conflicts.Count} 处按键冲突：[{aName}] 与 [{bName}] 同占 {keyLabel} 等，建议调整以免原功能失效"
                    : $"{conflicts.Count} Key Conflicts: [{aName}] & [{bName}] share {keyLabel}; rebind to avoid shadowed actions");

            ContextPromptBar.Instance?.ShowToast(msg, 5.5f, isWarning: true);
            try { StoreUIManager.Instance?.Notify(msg, "sec"); } catch { }
            try
            {
                if (mgr != null)
                {
                    var setStatus = typeof(GameOptionUIManager).GetMethod("SetKeyBindStatus", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    setStatus?.Invoke(mgr, new object[] { msg });
                }
            }
            catch { }
            Debug.LogWarning($"[GamepadAccess] {msg}");
        }

        [HarmonyPatch(typeof(GameOptionUIManager), "CloseUI")]
        public static class GameOptionClosePatch
        {
            public static void Postfix()
            {
                ContextPromptBar.Instance?.ClearPreviewOverride();
            }
        }

        [HarmonyPatch(typeof(KeyBindHelper), "StartCapture")]
        public static class StartCapturePatch
        {
            public static void Postfix()
            {
                _captureStartTime = Time.unscaledTime;
            }
        }

        [HarmonyPatch(typeof(KeyBindHelper), "KeyName")]
        public static class KeyNamePatch
        {
            public static bool Prefix(KeyCode key, ref string __result)
            {
                if (key >= KeyCode.JoystickButton0 && key <= KeyCode.JoystickButton19)
                {
                    __result = FormatGamepadButtonName(key, GamepadSettings.Instance.KeymarkStyle);
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(KeyBindHelper), "PollCapture")]
        public static class PollCapturePatch
        {
            public static bool Prefix(ref KeyCode key, ref KeyBindHelper.CaptureResult __result)
            {
                // 去抖保护窗口：点击绑定按钮触发的当帧 A 键/Mouse0 绝不能立刻自绑定
                if (Time.unscaledTime - _captureStartTime < 0.22f)
                {
                    key = KeyCode.None;
                    __result = KeyBindHelper.CaptureResult.None;
                    return false;
                }

                // 1. 优先支持标准化手柄输入（Steam Input 与规范化 DirectInput 槽位），并在脚本执行序落后时同步补采一帧
                var edges = LatestXInputPressedEdges;
                if (edges == GamepadButton.None && PollNormalizedCaptureEdges != null)
                {
                    edges = PollNormalizedCaptureEdges();
                }
                if (edges != GamepadButton.None)
                {
                    KeyCode? xKey = null;
                    if ((edges & GamepadButton.LT) != 0) xKey = ExtendedLT;
                    else if ((edges & GamepadButton.RT) != 0) xKey = ExtendedRT;
                    else if ((edges & GamepadButton.DPadUp) != 0) xKey = ExtendedDPadUp;
                    else if ((edges & GamepadButton.DPadDown) != 0) xKey = ExtendedDPadDown;
                    else if ((edges & GamepadButton.DPadLeft) != 0) xKey = ExtendedDPadLeft;
                    else if ((edges & GamepadButton.DPadRight) != 0) xKey = ExtendedDPadRight;
                    else if ((edges & GamepadButton.A) != 0) xKey = KeyCode.JoystickButton0;
                    else if ((edges & GamepadButton.B) != 0) xKey = KeyCode.JoystickButton1;
                    else if ((edges & GamepadButton.X) != 0) xKey = KeyCode.JoystickButton2;
                    else if ((edges & GamepadButton.Y) != 0) xKey = KeyCode.JoystickButton3;
                    else if ((edges & GamepadButton.LB) != 0) xKey = KeyCode.JoystickButton4;
                    else if ((edges & GamepadButton.RB) != 0) xKey = KeyCode.JoystickButton5;
                    else if ((edges & GamepadButton.View) != 0) xKey = KeyCode.JoystickButton6;
                    else if ((edges & GamepadButton.Menu) != 0) xKey = KeyCode.JoystickButton7;
                    else if ((edges & GamepadButton.LS) != 0) xKey = KeyCode.JoystickButton8;
                    else if ((edges & GamepadButton.RS) != 0) xKey = KeyCode.JoystickButton9;

                    if (xKey.HasValue)
                    {
                        LatestXInputPressedEdges = GamepadButton.None;
                        key = xKey.Value;
                        __result = KeyBindHelper.CaptureResult.Key;
                        Debug.Log($"[GamepadAccess] 成功捕获手柄绑定: {key} -> {FormatGamepadButtonName(key, GamepadSettings.Instance.KeymarkStyle)}");
                        return false;
                    }
                }

                // 仅当标准化手柄后端未连接任何控制器时，才允许原生 Unity JoystickButton0..19 兜底，严防 Sony/Switch DirectInput 错位串号抢跑
                bool suppressRaw = SuppressLegacyJoystickKeysDuringCapture || (IsNormalizedControllerConnected?.Invoke() ?? false);
                if (!suppressRaw)
                {
                    for (int i = 0; i <= 19; i++)
                    {
                        KeyCode jKey = (KeyCode)((int)KeyCode.JoystickButton0 + i);
                        if (UnityEngine.Input.GetKeyDown(jKey))
                        {
                            key = jKey;
                            __result = KeyBindHelper.CaptureResult.Key;
                            Debug.Log($"[GamepadAccess] 成功捕获通用手柄按键绑定: {jKey} -> {FormatGamepadButtonName(jKey, GamepadSettings.Instance.KeymarkStyle)}");
                            return false;
                        }
                    }
                }
                return true;
            }
        }
    }
}
