using System;
using DeepSpaceGamepadAccess.Core;
using UnityEngine;

namespace DeepSpaceGamepadAccess.Input
{
    /// <summary>
    /// 合规纯托管双后端手柄聚合层（零 native / 零 DllImport）：
    /// 1. Steamworks.SteamInput 原生动作输入层（开启 Steam 输入时提供完整双摇杆、模拟 LT/RT、四向十字键、全按键与硬件品牌精准识别）
    /// 2. Unity Legacy Input 纯托管兜底层（非 Steam 启动或禁用 Steam 输入时无缝接管左摇杆、全部主按键、Xbox 四向十字键、PS/Switch 数字扳机与自定义改绑）
    /// 具备活跃手柄智能抢占与 Steam 虚拟手柄品牌反查能力。
    /// </summary>
    public class CompositeGamepadSource : IGamepadHardwareSource
    {
        private enum ActiveBackend
        {
            None,
            SteamInput,
            Legacy
        }

        private readonly SteamInputSource _steamInput = new SteamInputSource();
        private readonly LegacyInputSource _legacy = new LegacyInputSource();

        private ActiveBackend _activeBackend = ActiveBackend.None;
        private float _lastBackendSwitchTime = -10f;
        private float _lastBrandProbeTime = -10f;
        private DetectedControllerBrand _cachedBrand = DetectedControllerBrand.Unknown;

        public bool IsUsingNativeBackend =>
            _activeBackend == ActiveBackend.SteamInput ||
            (_steamInput.IsConnected && _steamInput.HasBoundOrigins);

        public DetectedControllerBrand DetectedBrand
        {
            get
            {
                if (!IsConnected) return DetectedControllerBrand.Unknown;
                if (Time.unscaledTime - _lastBrandProbeTime > 0.5f || _cachedBrand == DetectedControllerBrand.Unknown)
                {
                    _lastBrandProbeTime = Time.unscaledTime;
                    _cachedBrand = DetectControllerBrand();
                }
                return _cachedBrand;
            }
        }

        private DetectedControllerBrand DetectControllerBrand()
        {
            if (_steamInput.IsConnected && _steamInput.DetectedBrand != DetectedControllerBrand.Unknown)
            {
                return _steamInput.DetectedBrand;
            }

            // Steam 开启了传统 XInput 模拟但未使用动作清单时，仍可通过 GetControllerForGamepadIndex 识别真实硬件型号
            var emulatedBrand = _steamInput.ProbeEmulatedBrand();
            if (emulatedBrand != DetectedControllerBrand.Unknown)
            {
                return emulatedBrand;
            }

            if (_legacy.IsConnected)
            {
                var nameBrand = ControllerProfileNormalizer.ClassifyBrandFromName(_legacy.DeviceName);
                if (nameBrand != DetectedControllerBrand.Unknown && nameBrand != DetectedControllerBrand.Xbox)
                {
                    return nameBrand;
                }

                try
                {
                    var envBrand = ControllerProfileNormalizer.ClassifyBrandFromName(Environment.GetEnvironmentVariable("SDL_GAMECONTROLLERCONFIG"));
                    if (envBrand != DetectedControllerBrand.Unknown && envBrand != DetectedControllerBrand.Xbox)
                        return envBrand;

                    var virtBrand = ControllerProfileNormalizer.ClassifyBrandFromName(Environment.GetEnvironmentVariable("SteamVirtualGamepadInfo"));
                    if (virtBrand != DetectedControllerBrand.Unknown && virtBrand != DetectedControllerBrand.Xbox)
                        return virtBrand;
                }
                catch { }

                if (nameBrand != DetectedControllerBrand.Unknown)
                {
                    return nameBrand;
                }
            }

            return DetectedControllerBrand.Unknown;
        }

        public bool IsConnected =>
            (_steamInput.IsConnected && _steamInput.HasBoundOrigins) ||
            _legacy.HasKnownGamepadName ||
            _legacy.IsConnected;

        public string DeviceName => _activeBackend switch
        {
            ActiveBackend.SteamInput when _steamInput.IsConnected => _steamInput.DeviceName,
            ActiveBackend.Legacy when _legacy.IsConnected => _legacy.DeviceName,
            _ => (_steamInput.IsConnected && _steamInput.HasBoundOrigins)
                ? _steamInput.DeviceName
                : (_legacy.IsConnected ? _legacy.DeviceName : "None")
        };

        public bool TryOpenSteamBindingPanel() => _steamInput.TryOpenBindingPanel();

        private static bool HasMeaningfulInput(GamepadButton buttons, Vector2D ls, Vector2D rs, float lt, float rt)
        {
            return buttons != GamepadButton.None || ls.Magnitude > 0.16f || rs.Magnitude > 0.16f || lt > 0.18f || rt > 0.18f;
        }

        public void Poll(out GamepadButton heldButtons, out Vector2D leftStick, out Vector2D rightStick, out float lt, out float rt)
        {
            heldButtons = GamepadButton.None;
            leftStick = Vector2D.Zero;
            rightStick = Vector2D.Zero;
            lt = 0f;
            rt = 0f;

            // 1. 优先轮询 Steam Input 原生通道（若活跃并已绑定本地清单）
            _steamInput.Poll(out var sBtns, out var sLs, out var sRs, out float sLt, out float sRt);
            bool steamReady = _steamInput.IsConnected && _steamInput.HasBoundOrigins;
            bool steamActive = steamReady && HasMeaningfulInput(sBtns, sLs, sRs, sLt, sRt);

            // 2. 轮询纯托管 Unity Legacy 通道（兼容非 Steam 或未启用 Steam 输入的玩家，以及双持独立手柄）
            _legacy.Poll(out var lBtns, out var lLs, out var lRs, out float lLt, out float lRt);
            bool legacyReady = _legacy.IsConnected;
            bool legacyActive = legacyReady && HasMeaningfulInput(lBtns, lLs, lRs, lLt, lRt);

            if (steamActive)
            {
                if (_activeBackend != ActiveBackend.SteamInput)
                {
                    _activeBackend = ActiveBackend.SteamInput;
                    _lastBackendSwitchTime = Time.unscaledTime;
                    Debug.Log($"[GamepadAccess] 活跃手柄切换为: {_steamInput.DeviceName}");
                }
                heldButtons = sBtns;
                leftStick = sLs;
                rightStick = sRs;
                lt = sLt;
                rt = sRt;
                return;
            }

            // 当 Steam Input 就绪且物理名称显示是同款 Xbox 手柄时，避免 SteamInput Idle 时被 Legacy 抖动抢权；
            // 仅当未走 SteamInput 或独立外接第二支手柄产生真实操作并满足防抖时才切入 Legacy
            if (legacyActive && (!steamReady || Time.unscaledTime - _lastBackendSwitchTime > 0.30f))
            {
                if (_activeBackend != ActiveBackend.Legacy)
                {
                    _activeBackend = ActiveBackend.Legacy;
                    _lastBackendSwitchTime = Time.unscaledTime;
                    Debug.Log($"[GamepadAccess] 活跃手柄切换为: {_legacy.DeviceName}");
                }
                heldButtons = lBtns;
                leftStick = lLs;
                rightStick = lRs;
                lt = lLt;
                rt = lRt;
                return;
            }

            if (steamReady)
            {
                _activeBackend = ActiveBackend.SteamInput;
                heldButtons = sBtns;
                leftStick = sLs;
                rightStick = sRs;
                lt = sLt;
                rt = sRt;
                return;
            }

            if (legacyReady)
            {
                _activeBackend = ActiveBackend.Legacy;
                heldButtons = lBtns;
                leftStick = lLs;
                rightStick = lRs;
                lt = lLt;
                rt = lRt;
                return;
            }

            _cachedBrand = DetectedControllerBrand.Unknown;
            _activeBackend = ActiveBackend.None;
        }
    }
}
