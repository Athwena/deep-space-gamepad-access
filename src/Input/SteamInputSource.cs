using System;
using System.IO;
using Steamworks;
using UnityEngine;
using DeepSpaceGamepadAccess.Config;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Input
{
    /// <summary>
    /// 基于游戏内置 Steamworks.SteamInput 的零 native 权限满血手柄后端：
    /// 1. 仅调用 Steamworks.SteamInput 命名空间，绝不触碰 ModLoader 禁止的 SteamManager / SteamAPI 守卫类型
    /// 2. 加载随模组打包的 SteamInput/steam_input_manifest.vdf，完整读取双摇杆、模拟 LT/RT、四向十字键、全部按键与 PS 触控板
    /// 3. 直接按 ESteamInputType 精准识别 Xbox / PS4 / PS5 / Switch / Steam Deck，避免双驱动冲突与轴错位
    /// </summary>
    public class SteamInputSource : IGamepadHardwareSource
    {
        private const string ModId = "deep_space_gamepad_access";
        private const int MaxControllers = 16;
        private const int MaxOrigins = 8;

        private bool _initialized;
        private bool _manifestLoaded;
        private bool _loggedUnavailable;
        private float _nextInitAttemptTime = -10f;
        private float _nextHandleRefreshTime = -10f;

        private readonly InputHandle_t[] _handles = new InputHandle_t[MaxControllers];
        private readonly EInputActionOrigin[] _originScratch = new EInputActionOrigin[MaxOrigins];
        private int _connectedCount;
        private InputHandle_t _activeHandle;

        private InputActionSetHandle_t _defaultSet;
        private InputAnalogActionHandle_t _analogMoveCursor;
        private InputAnalogActionHandle_t _analogScrollFine;
        private InputAnalogActionHandle_t _analogLt;
        private InputAnalogActionHandle_t _analogRt;

        private InputDigitalActionHandle_t _btnSouth;
        private InputDigitalActionHandle_t _btnEast;
        private InputDigitalActionHandle_t _btnWest;
        private InputDigitalActionHandle_t _btnNorth;
        private InputDigitalActionHandle_t _bumperL;
        private InputDigitalActionHandle_t _bumperR;
        private InputDigitalActionHandle_t _triggerL;
        private InputDigitalActionHandle_t _triggerR;
        private InputDigitalActionHandle_t _btnView;
        private InputDigitalActionHandle_t _btnMenu;
        private InputDigitalActionHandle_t _stickLClick;
        private InputDigitalActionHandle_t _stickRClick;
        private InputDigitalActionHandle_t _dpadUp;
        private InputDigitalActionHandle_t _dpadDown;
        private InputDigitalActionHandle_t _dpadLeft;
        private InputDigitalActionHandle_t _dpadRight;

        public bool IsConnected { get; private set; }
        public bool HasBoundOrigins { get; private set; }
        public string DeviceName { get; private set; } = "None";
        public DetectedControllerBrand DetectedBrand { get; private set; } = DetectedControllerBrand.Unknown;

        private bool EnsureInitialized()
        {
            if (_initialized) return true;
            if (Time.unscaledTime < _nextInitAttemptTime) return false;
            _nextInitAttemptTime = Time.unscaledTime + 2.0f;

            try
            {
                if (!SteamInput.Init(true))
                {
                    return false;
                }

                TryLoadActionManifest();
                SteamInput.RunFrame();
                RefreshHandlesIfNeeded(force: true);

                _initialized = true;
                return true;
            }
            catch (Exception ex)
            {
                if (!_loggedUnavailable)
                {
                    _loggedUnavailable = true;
                    Debug.Log($"[GamepadAccess] SteamInput unavailable, using managed fallback: {ex.Message}");
                }
                return false;
            }
        }

        private void TryLoadActionManifest()
        {
            if (_manifestLoaded) return;
            string modFolder = ModHelper.GetModFolder(ModId);
            if (string.IsNullOrEmpty(modFolder)) return;

            string manifestPath = Path.GetFullPath(Path.Combine(modFolder, "SteamInput", "steam_input_manifest.vdf"));
            _manifestLoaded = SteamInput.SetInputActionManifestFilePath(manifestPath);
            if (_manifestLoaded)
            {
                Debug.Log($"[GamepadAccess] SteamInput manifest loaded: {manifestPath}");
            }
            else
            {
                Debug.LogWarning($"[GamepadAccess] SteamInput SetInputActionManifestFilePath returned false: {manifestPath}");
            }
        }

        private void RefreshHandlesIfNeeded(bool force = false)
        {
            if (!_manifestLoaded)
            {
                string prevModFolder = ModHelper.GetModFolder(ModId);
                if (!string.IsNullOrEmpty(prevModFolder))
                {
                    TryLoadActionManifest();
                    if (_manifestLoaded) force = true;
                }
            }

            bool missingHandles =
                _defaultSet.m_InputActionSetHandle == 0 ||
                _btnSouth.m_InputDigitalActionHandle == 0 ||
                _analogMoveCursor.m_InputAnalogActionHandle == 0;
            if (!force && (!missingHandles || Time.unscaledTime < _nextHandleRefreshTime))
            {
                return;
            }

            _nextHandleRefreshTime = Time.unscaledTime + 0.25f;

            _defaultSet = SteamInput.GetActionSetHandle("Default");
            _analogMoveCursor = SteamInput.GetAnalogActionHandle("MoveCursor");
            _analogScrollFine = SteamInput.GetAnalogActionHandle("ScrollAndFine");
            _analogLt = SteamInput.GetAnalogActionHandle("LeftTriggerAnalog");
            _analogRt = SteamInput.GetAnalogActionHandle("RightTriggerAnalog");

            _btnSouth = SteamInput.GetDigitalActionHandle("BtnSouth");
            _btnEast = SteamInput.GetDigitalActionHandle("BtnEast");
            _btnWest = SteamInput.GetDigitalActionHandle("BtnWest");
            _btnNorth = SteamInput.GetDigitalActionHandle("BtnNorth");
            _bumperL = SteamInput.GetDigitalActionHandle("BumperL");
            _bumperR = SteamInput.GetDigitalActionHandle("BumperR");
            _triggerL = SteamInput.GetDigitalActionHandle("TriggerL");
            _triggerR = SteamInput.GetDigitalActionHandle("TriggerR");
            _btnView = SteamInput.GetDigitalActionHandle("BtnView");
            _btnMenu = SteamInput.GetDigitalActionHandle("BtnMenu");
            _stickLClick = SteamInput.GetDigitalActionHandle("StickLClick");
            _stickRClick = SteamInput.GetDigitalActionHandle("StickRClick");
            _dpadUp = SteamInput.GetDigitalActionHandle("DPadUp");
            _dpadDown = SteamInput.GetDigitalActionHandle("DPadDown");
            _dpadLeft = SteamInput.GetDigitalActionHandle("DPadLeft");
            _dpadRight = SteamInput.GetDigitalActionHandle("DPadRight");
        }

        public DetectedControllerBrand ProbeEmulatedBrand()
        {
            if (!GamepadSettings.Instance.EnableSteamInputNative || !EnsureInitialized())
            {
                return DetectedControllerBrand.Unknown;
            }

            try
            {
                SteamInput.RunFrame();
                for (int idx = 0; idx < 4; idx++)
                {
                    var handle = SteamInput.GetControllerForGamepadIndex(idx);
                    if (handle.m_InputHandle == 0) continue;

                    var brand = ControllerProfileNormalizer.ClassifyBrandFromSteamInputType((int)SteamInput.GetInputTypeForHandle(handle));
                    if (brand != DetectedControllerBrand.Unknown) return brand;
                }

                int cnt = SteamInput.GetConnectedControllers(_handles);
                for (int i = 0; i < cnt; i++)
                {
                    var h = _handles[i];
                    if (h.m_InputHandle == 0) continue;
                    var brand = ControllerProfileNormalizer.ClassifyBrandFromSteamInputType((int)SteamInput.GetInputTypeForHandle(h));
                    if (brand != DetectedControllerBrand.Unknown) return brand;
                }

                return DetectedControllerBrand.Unknown;
            }
            catch
            {
                return DetectedControllerBrand.Unknown;
            }
        }

        public bool TryOpenBindingPanel()
        {
            if (!_initialized || _activeHandle.m_InputHandle == 0) return false;
            try
            {
                return SteamInput.ShowBindingPanel(_activeHandle);
            }
            catch
            {
                return false;
            }
        }

        public void Poll(out GamepadButton heldButtons, out Vector2D leftStick, out Vector2D rightStick, out float lt, out float rt)
        {
            heldButtons = GamepadButton.None;
            leftStick = Vector2D.Zero;
            rightStick = Vector2D.Zero;
            lt = 0f;
            rt = 0f;

            if (!GamepadSettings.Instance.EnableSteamInputNative || !EnsureInitialized())
            {
                ResetState();
                return;
            }

            try
            {
                SteamInput.RunFrame();
                RefreshHandlesIfNeeded();
                _connectedCount = SteamInput.GetConnectedControllers(_handles);
                if (_connectedCount <= 0)
                {
                    ResetState();
                    return;
                }

                // 优先保留当前活跃句柄；多手柄共存时，谁产生输入谁立刻接管
                int selectedIdx = -1;
                GamepadButton chosenBtns = GamepadButton.None;
                Vector2D chosenLs = Vector2D.Zero;
                Vector2D chosenRs = Vector2D.Zero;
                float chosenLt = 0f;
                float chosenRt = 0f;
                bool anyBound = false;

                for (int i = 0; i < _connectedCount; i++)
                {
                    var h = _handles[i];
                    if (h.m_InputHandle == 0) continue;

                    if (_defaultSet.m_InputActionSetHandle != 0)
                    {
                        SteamInput.ActivateActionSet(h, _defaultSet);
                    }

                    bool hasOrigins = CheckHasBoundOrigins(h);
                    if (!hasOrigins) continue;

                    anyBound = true;
                    ReadControllerState(h, out var b, out var ls, out var rs, out float cLt, out float cRt);
                    bool activeNow = b != GamepadButton.None || ls.Magnitude > 0.16f || rs.Magnitude > 0.16f || cLt > 0.18f || cRt > 0.18f;

                    if (activeNow || selectedIdx < 0 || h == _activeHandle)
                    {
                        selectedIdx = i;
                        chosenBtns = b;
                        chosenLs = ls;
                        chosenRs = rs;
                        chosenLt = cLt;
                        chosenRt = cRt;
                        if (activeNow) break;
                    }
                }

                HasBoundOrigins = anyBound;
                if (selectedIdx < 0)
                {
                    IsConnected = false;
                    _activeHandle = default;
                    DeviceName = "None";
                    DetectedBrand = DetectedControllerBrand.Unknown;
                    return;
                }

                _activeHandle = _handles[selectedIdx];
                IsConnected = true;
                var inputType = SteamInput.GetInputTypeForHandle(_activeHandle);
                DetectedBrand = ControllerProfileNormalizer.ClassifyBrandFromSteamInputType((int)inputType);
                DeviceName = $"SteamInput ({FormatInputTypeName(inputType)})";

                heldButtons = chosenBtns;
                leftStick = chosenLs;
                rightStick = chosenRs;
                lt = chosenLt;
                rt = chosenRt;
            }
            catch
            {
                ResetState();
            }
        }

        private void ResetState()
        {
            IsConnected = false;
            HasBoundOrigins = false;
            _connectedCount = 0;
            _activeHandle = default;
            DeviceName = "None";
            DetectedBrand = DetectedControllerBrand.Unknown;
        }

        private bool CheckHasBoundOrigins(InputHandle_t handle)
        {
            if (_defaultSet.m_InputActionSetHandle == 0) return false;
            if (_btnSouth.m_InputDigitalActionHandle != 0 &&
                SteamInput.GetDigitalActionOrigins(handle, _defaultSet, _btnSouth, _originScratch) > 0)
            {
                return true;
            }
            if (_analogMoveCursor.m_InputAnalogActionHandle != 0 &&
                SteamInput.GetAnalogActionOrigins(handle, _defaultSet, _analogMoveCursor, _originScratch) > 0)
            {
                return true;
            }
            return false;
        }

        private void ReadControllerState(
            InputHandle_t h,
            out GamepadButton buttons,
            out Vector2D ls,
            out Vector2D rs,
            out float lt,
            out float rt)
        {
            buttons = GamepadButton.None;

            var moveData = SteamInput.GetAnalogActionData(h, _analogMoveCursor);
            ls = moveData.bActive != 0 ? ClampStick(moveData.x, moveData.y) : Vector2D.Zero;

            var scrollData = SteamInput.GetAnalogActionData(h, _analogScrollFine);
            rs = scrollData.bActive != 0 ? ClampStick(scrollData.x, scrollData.y) : Vector2D.Zero;

            var ltData = SteamInput.GetAnalogActionData(h, _analogLt);
            var rtData = SteamInput.GetAnalogActionData(h, _analogRt);
            lt = ltData.bActive != 0 ? Mathf.Clamp01(ltData.x) : 0f;
            rt = rtData.bActive != 0 ? Mathf.Clamp01(rtData.x) : 0f;

            if (IsDigitalDown(h, _btnSouth)) buttons |= GamepadButton.A;
            if (IsDigitalDown(h, _btnEast)) buttons |= GamepadButton.B;
            if (IsDigitalDown(h, _btnWest)) buttons |= GamepadButton.X;
            if (IsDigitalDown(h, _btnNorth)) buttons |= GamepadButton.Y;
            if (IsDigitalDown(h, _bumperL)) buttons |= GamepadButton.LB;
            if (IsDigitalDown(h, _bumperR)) buttons |= GamepadButton.RB;
            if (IsDigitalDown(h, _triggerL)) { buttons |= GamepadButton.LT; if (lt < 1f) lt = 1f; }
            if (IsDigitalDown(h, _triggerR)) { buttons |= GamepadButton.RT; if (rt < 1f) rt = 1f; }
            if (IsDigitalDown(h, _btnView)) buttons |= GamepadButton.View;
            if (IsDigitalDown(h, _btnMenu)) buttons |= GamepadButton.Menu;
            if (IsDigitalDown(h, _stickLClick)) buttons |= GamepadButton.LS;
            if (IsDigitalDown(h, _stickRClick)) buttons |= GamepadButton.RS;
            if (IsDigitalDown(h, _dpadUp)) buttons |= GamepadButton.DPadUp;
            if (IsDigitalDown(h, _dpadDown)) buttons |= GamepadButton.DPadDown;
            if (IsDigitalDown(h, _dpadLeft)) buttons |= GamepadButton.DPadLeft;
            if (IsDigitalDown(h, _dpadRight)) buttons |= GamepadButton.DPadRight;

            if (lt > 0.25f) buttons |= GamepadButton.LT;
            if (rt > 0.25f) buttons |= GamepadButton.RT;
        }

        private static bool IsDigitalDown(InputHandle_t h, InputDigitalActionHandle_t action)
        {
            if (action.m_InputDigitalActionHandle == 0) return false;
            var data = SteamInput.GetDigitalActionData(h, action);
            return data.bActive != 0 && data.bState != 0;
        }

        private static Vector2D ClampStick(float x, float y)
        {
            if (!float.IsFinite(x)) x = 0f;
            if (!float.IsFinite(y)) y = 0f;
            return new Vector2D(Mathf.Clamp(x, -1f, 1f), Mathf.Clamp(y, -1f, 1f));
        }

        private static string FormatInputTypeName(ESteamInputType type)
        {
            return type switch
            {
                ESteamInputType.k_ESteamInputType_XBox360Controller => "Xbox 360",
                ESteamInputType.k_ESteamInputType_XBoxOneController => "Xbox One/Series",
                ESteamInputType.k_ESteamInputType_PS4Controller => "PS4 DualShock 4",
                ESteamInputType.k_ESteamInputType_PS5Controller => "PS5 DualSense",
                ESteamInputType.k_ESteamInputType_PS3Controller => "PS3 DualShock 3",
                ESteamInputType.k_ESteamInputType_SwitchProController => "Nintendo Switch Pro",
                ESteamInputType.k_ESteamInputType_SwitchJoyConPair => "Nintendo Joy-Con",
                ESteamInputType.k_ESteamInputType_SteamDeckController => "Steam Deck",
                ESteamInputType.k_ESteamInputType_SteamController => "Steam Controller",
                ESteamInputType.k_ESteamInputType_GenericGamepad => "Generic Gamepad",
                _ => type.ToString()
            };
        }
    }
}
