using System;
using System.Runtime.Serialization;
using UnityEngine;
using Newtonsoft.Json;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Config
{
    public enum PromptBarDockPreset
    {
        BottomCenter = 0,
        TopCenter = 1,
        TopLeft = 2,
        TopRight = 3,
        BottomLeft = 4,
        BottomRight = 5,
        Custom = 6
    }

    public enum DPadShopMode
    {
        ShopShortcuts = 0, // 店内默认启用营业快捷键（↓呼叫下一位 / 长按↑开关店 / ←平板 / →一键收货），菜单与弹窗中自动恢复方向导航
        GridNavigation = 1 // 仅十字键网格/UI步进导航
    }

    public class GamepadSettings
    {
        private const string PREF_KEY = "DSGA_SETTINGS_GLOBAL";
        private static GamepadSettings? _instance;
        public static GamepadSettings Instance
        {
            get
            {
                if (_instance == null) _instance = Load();
                return _instance;
            }
        }

        // 基础参数
        public int ConfigSchemaVersion { get; set; } = 5;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            // 若旧版 JSON 缺少 ConfigSchemaVersion 字段，先归零以确保能稳定触发版本迁移
            ConfigSchemaVersion = 0;
        }
        public float BaseSpeed { get; set; } = 650f;
        public float Deadzone { get; set; } = 0.16f;
        public float SnapStrength { get; set; } = 0.00f;
        public float CursorScale { get; set; } = 1.0f;

        // 配色与外观
        public int CursorColorPreset { get; set; } = 0; // 0: 薄荷绿, 1: 琥珀黄, 2: 高对比纯白带黑描边
        public KeymarkStyle KeymarkStyle { get; set; } = KeymarkStyle.Xbox;
        public bool HasUserSelectedKeymarkStyle { get; set; } = false;

        // 交互逻辑
        public DragMode DragMode { get; set; } = DragMode.TapToLatch;
        public ControlProfile Profile { get; set; } = ControlProfile.Standard;
        public bool TogglePrecision { get; set; } = false;
        public bool ToggleBoxSelect { get; set; } = false;

        // 手柄自定义核心按键绑定 (支持在游戏设置菜单随时自由改键)
        public KeyCode ActionGrabPlace { get; set; } = KeyCode.JoystickButton0; // 默认 A (Xbox) / X (PS)
        public KeyCode ActionCancelBack { get; set; } = KeyCode.JoystickButton1; // 默认 B (Xbox) / O (PS)
        public KeyCode ActionRotateCW { get; set; } = KeyCode.JoystickButton2;   // 默认 X (Xbox) / 方块 (PS)
        public KeyCode ActionFlip { get; set; } = KeyCode.JoystickButton3;       // 默认 Y (Xbox) / 三角 (PS)
        public KeyCode ActionJumpPrev { get; set; } = KeyCode.JoystickButton4;   // 默认 LB
        public KeyCode ActionJumpNext { get; set; } = KeyCode.JoystickButton5;   // 默认 RB
        public KeyCode ActionRadialWheel { get; set; } = KeyCode.JoystickButton8; // 默认 LS 下压 (L3)

        /// <summary>
        /// 切换手柄风格时，自动应用该机型的推荐按键预设
        /// </summary>
        public void ApplyLayoutPreset(KeymarkStyle style)
        {
            KeymarkStyle = style;
            switch (style)
            {
                case KeymarkStyle.NintendoSwitch:
                    // 任天堂 Switch 掌机习惯：右键 (Button1) 为 A 确认抓取，下键 (Button0) 为 B 取消返回
                    // 左键 (Button2) 为 Y 顺转，上键 (Button3) 为 X 翻转
                    ActionGrabPlace = KeyCode.JoystickButton1;
                    ActionCancelBack = KeyCode.JoystickButton0;
                    ActionRotateCW = KeyCode.JoystickButton2;
                    ActionFlip = KeyCode.JoystickButton3;
                    break;

                case KeymarkStyle.PlayStationCircleConfirm:
                    // PlayStation 经典日系习惯：右键 (Button1) 为 ○ 确认抓取，下键 (Button0) 为 × 取消返回
                    // 左键 (Button2) 为 □ 旋转，上键 (Button3) 为 △ 翻转
                    ActionGrabPlace = KeyCode.JoystickButton1;
                    ActionCancelBack = KeyCode.JoystickButton0;
                    ActionRotateCW = KeyCode.JoystickButton2;
                    ActionFlip = KeyCode.JoystickButton3;
                    break;

                case KeymarkStyle.PlayStation:
                    // PlayStation 标准习惯：下键 (Button0) 为 × 确认抓取，右键 (Button1) 为 ○ 取消返回
                    // 左键 (Button2) 为 □ 旋转，上键 (Button3) 为 △ 翻转
                    ActionGrabPlace = KeyCode.JoystickButton0;
                    ActionCancelBack = KeyCode.JoystickButton1;
                    ActionRotateCW = KeyCode.JoystickButton2;
                    ActionFlip = KeyCode.JoystickButton3;
                    break;

                case KeymarkStyle.Xbox:
                default:
                    // Xbox 标准习惯：下键 (Button0) 为 A 抓取，右键 (Button1) 为 B 取消
                    // 左键 (Button2) 为 X 旋转，上键 (Button3) 为 Y 翻转
                    ActionGrabPlace = KeyCode.JoystickButton0;
                    ActionCancelBack = KeyCode.JoystickButton1;
                    ActionRotateCW = KeyCode.JoystickButton2;
                    ActionFlip = KeyCode.JoystickButton3;
                    break;
            }
            ActionJumpPrev = KeyCode.JoystickButton4;
            ActionJumpNext = KeyCode.JoystickButton5;
            ActionRadialWheel = KeyCode.JoystickButton8;
            ActionTogglePromptBar = KeyCode.JoystickButton6;
            ActionCallNextCustomer = KeyCode.JoystickButton13;
        }

        // 8向情景轮盘绑定的 4 个第三方 MOD 热键 (默认配合 F5ForceSave, BatchSelect, TabbedStorage, BetterPerformance)
        public KeyCode ModCustomKey1 { get; set; } = KeyCode.F5;       // F5ForceSave 快速存档
        public KeyCode ModCustomKey2 { get; set; } = KeyCode.F8;       // F5ForceSave 快速读档
        public KeyCode ModCustomKey3 { get; set; } = KeyCode.Space;    // BatchSelect 批量选框
        public KeyCode ModCustomKey4 { get; set; } = KeyCode.Tab;      // TabbedStorage 容器切页

        // 快捷开关 & Steam Input & 引导栏个性化
        public bool EnableSteamInputNative { get; set; } = true;
        public KeyCode ToggleModKey { get; set; } = KeyCode.F2;
        public KeyCode ActionTogglePromptBar { get; set; } = KeyCode.JoystickButton6; // 默认 View / Share / - (零冲突独立切换引导栏)
        public KeyCode ActionCallNextCustomer { get; set; } = KeyCode.JoystickButton13; // 默认 十字键下 (DPadDown)
        public DPadShopMode DPadShopMode { get; set; } = DPadShopMode.ShopShortcuts;

        public bool ShowPromptBar { get; set; } = true;
        public bool PromptBarLocked { get; set; } = false;
        public float PromptBarOpacity { get; set; } = 0.95f;
        public float PromptBarScale { get; set; } = 1.00f;
        public PromptBarDockPreset PromptBarPosition { get; set; } = PromptBarDockPreset.BottomCenter;
        public float PromptBarCustomX { get; set; } = 0.50f;
        public float PromptBarCustomY { get; set; } = 0.038f;

        public static GamepadSettings Load()
        {
            try
            {
                if (PlayerPrefs.HasKey(PREF_KEY))
                {
                    string json = PlayerPrefs.GetString(PREF_KEY);
                    if (!string.IsNullOrEmpty(json))
                    {
                        var loaded = JsonConvert.DeserializeObject<GamepadSettings>(json);
                        if (loaded != null)
                        {
                            bool migrated = false;
                            if (loaded.ConfigSchemaVersion < 3)
                            {
                                // 迁移旧版默认键位：让所有动作初始即按推荐键位绑定（LS/L3 专司 8 向轮盘，View/Share 专司显隐引导栏）
                                if (loaded.ActionRadialWheel == KeyCode.JoystickButton6 || loaded.ActionRadialWheel == KeyCode.None)
                                {
                                    loaded.ActionRadialWheel = KeyCode.JoystickButton8;
                                }
                                if (loaded.ActionTogglePromptBar == KeyCode.None || loaded.ActionTogglePromptBar == loaded.ActionRadialWheel)
                                {
                                    loaded.ActionTogglePromptBar = KeyCode.JoystickButton6;
                                }
                                if (loaded.ActionJumpPrev == KeyCode.None) loaded.ActionJumpPrev = KeyCode.JoystickButton4;
                                if (loaded.ActionJumpNext == KeyCode.None) loaded.ActionJumpNext = KeyCode.JoystickButton5;
                                if (loaded.ActionCallNextCustomer == KeyCode.None) loaded.ActionCallNextCustomer = KeyCode.JoystickButton13;
                                if (Mathf.Approximately(loaded.Deadzone, 0.20f)) loaded.Deadzone = 0.16f;
                                if (Mathf.Approximately(loaded.BaseSpeed, 620f) || Mathf.Approximately(loaded.BaseSpeed, 760f)) loaded.BaseSpeed = 650f;
                                if (loaded.KeymarkStyle != KeymarkStyle.Xbox) loaded.HasUserSelectedKeymarkStyle = true;
                                loaded.ConfigSchemaVersion = 5;
                                migrated = true;
                            }
                            else if (loaded.ConfigSchemaVersion < 5)
                            {
                                if (loaded.ConfigSchemaVersion < 4 &&
                                    (Mathf.Approximately(loaded.BaseSpeed, 620f) || Mathf.Approximately(loaded.BaseSpeed, 760f)))
                                {
                                    loaded.BaseSpeed = 650f;
                                }
                                if (loaded.KeymarkStyle != KeymarkStyle.Xbox) loaded.HasUserSelectedKeymarkStyle = true;
                                loaded.ConfigSchemaVersion = 5;
                                migrated = true;
                            }
                            if (!Enum.IsDefined(typeof(KeymarkStyle), loaded.KeymarkStyle))
                                loaded.KeymarkStyle = KeymarkStyle.Xbox;
                            loaded.CursorScale = Mathf.Clamp(loaded.CursorScale, 0.75f, 1.25f);
                            loaded.Deadzone = Mathf.Clamp(loaded.Deadzone, 0.05f, 0.40f);
                            loaded.BaseSpeed = Mathf.Clamp(loaded.BaseSpeed, 200f, 2000f);
                            loaded.SnapStrength = Mathf.Clamp(loaded.SnapStrength, 0f, 0.35f);
                            loaded.PromptBarOpacity = Mathf.Clamp(loaded.PromptBarOpacity, 0.20f, 1.00f);
                            loaded.PromptBarScale = Mathf.Clamp(loaded.PromptBarScale, 0.75f, 1.25f);
                            loaded.PromptBarCustomX = Mathf.Clamp(loaded.PromptBarCustomX, 0.05f, 0.95f);
                            loaded.PromptBarCustomY = Mathf.Clamp(loaded.PromptBarCustomY, 0.02f, 0.98f);
                            if (!Enum.IsDefined(typeof(PromptBarDockPreset), loaded.PromptBarPosition))
                                loaded.PromptBarPosition = PromptBarDockPreset.BottomCenter;
                            if (!Enum.IsDefined(typeof(DPadShopMode), loaded.DPadShopMode))
                                loaded.DPadShopMode = DPadShopMode.ShopShortcuts;
                            if (migrated)
                            {
                                try
                                {
                                    PlayerPrefs.SetString(PREF_KEY, JsonConvert.SerializeObject(loaded));
                                    PlayerPrefs.Save();
                                }
                                catch { }
                            }
                            return loaded;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] Load settings failed: {ex.Message}");
            }
            return new GamepadSettings();
        }

        public static void Save()
        {
            try
            {
                var json = JsonConvert.SerializeObject(Instance);
                PlayerPrefs.SetString(PREF_KEY, json);
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] Save settings failed: {ex.Message}");
            }
        }

        public Color GetCursorColor()
        {
            return CursorColorPreset switch
            {
                0 => new Color(0.35f, 0.95f, 0.70f, 1.0f), // 原版薄荷绿
                1 => new Color(0.98f, 0.76f, 0.22f, 1.0f), // 原版琥珀黄
                2 => new Color(1.00f, 1.00f, 1.00f, 1.0f), // 高对比纯白
                _ => new Color(0.35f, 0.95f, 0.70f, 1.0f)
            };
        }
    }
}
