using System;

namespace DeepSpaceGamepadAccess.Core
{
    public enum RawDirectInputLayout
    {
        StandardXbox = 0,
        SonyDirectInput = 1,
        NintendoDirectInput = 2
    }

    /// <summary>
    /// 轴静息基线防护：DirectInput 手柄的第 6/7 根轴常映射左右扳机且静息值固定在 -1.0 或 +1.0。
    /// 在轴从未回到中立区 (|v| &lt; 0.25) 前持续抑制输出，防止一接入手柄就触发十字键卡死或列表狂滚。
    /// </summary>
    public struct AxisBaselineGuard
    {
        private bool _initialized;
        private bool _wasRestPinned;

        public void Reset()
        {
            _initialized = false;
            _wasRestPinned = false;
        }

        public float Filter(float rawValue)
        {
            if (!_initialized)
            {
                _initialized = true;
                _wasRestPinned = Math.Abs(rawValue) > 0.75f;
            }

            if (_wasRestPinned)
            {
                if (Math.Abs(rawValue) < 0.25f)
                {
                    _wasRestPinned = false;
                }
                else
                {
                    return 0f;
                }
            }

            return rawValue;
        }
    }

    /// <summary>
    /// 纯托管手柄品牌识别、DirectInput 按键标准化与 Steam Input 硬件类型映射（无 UnityEngine / Steamworks 依赖，可直接单测）。
    /// </summary>
    public static class ControllerProfileNormalizer
    {
        public static DetectedControllerBrand ClassifyBrandFromName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return DetectedControllerBrand.Unknown;
            }

            if (ContainsIgnoreCase(name, "Xbox") ||
                ContainsIgnoreCase(name, "XInput") ||
                ContainsIgnoreCase(name, "GameSir") ||
                ContainsIgnoreCase(name, "Flydigi"))
            {
                return DetectedControllerBrand.Xbox;
            }

            if (ContainsIgnoreCase(name, "Sony") ||
                ContainsIgnoreCase(name, "DualSense") ||
                ContainsIgnoreCase(name, "DualShock") ||
                ContainsIgnoreCase(name, "Wireless Controller") ||
                ContainsIgnoreCase(name, "PlayStation") ||
                ContainsIgnoreCase(name, "PS3") ||
                ContainsIgnoreCase(name, "PS4") ||
                ContainsIgnoreCase(name, "PS5") ||
                ContainsIgnoreCase(name, "054c") ||
                ContainsIgnoreCase(name, "4c05") ||
                ContainsIgnoreCase(name, "type=ps"))
            {
                return DetectedControllerBrand.PlayStation;
            }

            if (ContainsIgnoreCase(name, "Nintendo") ||
                ContainsIgnoreCase(name, "Pro Controller") ||
                ContainsIgnoreCase(name, "Joy-Con") ||
                ContainsIgnoreCase(name, "HORI") ||
                ContainsIgnoreCase(name, "057e") ||
                ContainsIgnoreCase(name, "7e05") ||
                ContainsIgnoreCase(name, "type=switch"))
            {
                return DetectedControllerBrand.NintendoSwitch;
            }

            if (ContainsIgnoreCase(name, "8BitDo") ||
                ContainsIgnoreCase(name, "Steam") ||
                ContainsIgnoreCase(name, "Gamepad") ||
                ContainsIgnoreCase(name, "Controller"))
            {
                return DetectedControllerBrand.Xbox;
            }

            return DetectedControllerBrand.Unknown;
        }

        public static bool IsLikelyGamepadName(string? name)
        {
            return ClassifyBrandFromName(name) != DetectedControllerBrand.Unknown;
        }

        public static int SelectPreferredJoystickSlot(string?[]? joystickNames, int currentActiveSlot, int activeInputSlot)
        {
            if (joystickNames == null || joystickNames.Length == 0) return -1;
            int limit = Math.Min(8, joystickNames.Length);

            if (activeInputSlot >= 0 && activeInputSlot < limit && !string.IsNullOrWhiteSpace(joystickNames[activeInputSlot]))
            {
                return activeInputSlot;
            }

            int firstKnownSlot = -1;
            int firstNonEmptySlot = -1;
            for (int i = 0; i < limit; i++)
            {
                string? name = joystickNames[i];
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (firstNonEmptySlot < 0) firstNonEmptySlot = i;
                if (firstKnownSlot < 0 && IsLikelyGamepadName(name)) firstKnownSlot = i;
            }

            if (currentActiveSlot >= 0 && currentActiveSlot < limit && !string.IsNullOrWhiteSpace(joystickNames[currentActiveSlot]))
            {
                if (IsLikelyGamepadName(joystickNames[currentActiveSlot]) || firstKnownSlot < 0)
                {
                    return currentActiveSlot;
                }
            }

            return firstKnownSlot >= 0 ? firstKnownSlot : firstNonEmptySlot;
        }

        public static DetectedControllerBrand ClassifyBrandFromSteamInputType(int steamInputType)
        {
            return steamInputType switch
            {
                5 or 12 or 13 => DetectedControllerBrand.PlayStation,      // PS4 / PS3 / PS5
                8 or 9 or 10 => DetectedControllerBrand.NintendoSwitch,    // JoyConPair / JoyConSingle / SwitchPro
                1 or 2 or 3 or 4 or 14 => DetectedControllerBrand.Xbox,    // Steam / Xbox360 / XboxOne / Generic / SteamDeck
                _ => DetectedControllerBrand.Unknown
            };
        }

        public static RawDirectInputLayout ResolveRawLayout(string? joystickName)
        {
            if (!string.IsNullOrWhiteSpace(joystickName) &&
                (ContainsIgnoreCase(joystickName, "Xbox") || ContainsIgnoreCase(joystickName, "XInput")))
            {
                // Steam Input / DS4Windows 虚拟出的 Xbox 控制器已按 XInput 序对齐，严禁再次重映射
                return RawDirectInputLayout.StandardXbox;
            }

            return ClassifyBrandFromName(joystickName) switch
            {
                DetectedControllerBrand.PlayStation => RawDirectInputLayout.SonyDirectInput,
                DetectedControllerBrand.NintendoSwitch => RawDirectInputLayout.NintendoDirectInput,
                _ => RawDirectInputLayout.StandardXbox
            };
        }

        public static void MapRawJoystickButtons(
            RawDirectInputLayout layout,
            uint rawButtonMask20,
            out GamepadButton buttons,
            out bool digitalLt,
            out bool digitalRt)
        {
            buttons = GamepadButton.None;
            digitalLt = false;
            digitalRt = false;

            bool HasBit(int idx) => (rawButtonMask20 & (1u << idx)) != 0;

            switch (layout)
            {
                case RawDirectInputLayout.SonyDirectInput:
                    if (HasBit(1)) buttons |= GamepadButton.A;
                    if (HasBit(2)) buttons |= GamepadButton.B;
                    if (HasBit(0)) buttons |= GamepadButton.X;
                    if (HasBit(3)) buttons |= GamepadButton.Y;
                    if (HasBit(4)) buttons |= GamepadButton.LB;
                    if (HasBit(5)) buttons |= GamepadButton.RB;
                    if (HasBit(6)) { buttons |= GamepadButton.LT; digitalLt = true; }
                    if (HasBit(7)) { buttons |= GamepadButton.RT; digitalRt = true; }
                    if (HasBit(8) || HasBit(13)) buttons |= GamepadButton.View; // Share / Touchpad Click
                    if (HasBit(9)) buttons |= GamepadButton.Menu;
                    if (HasBit(10)) buttons |= GamepadButton.LS;
                    if (HasBit(11)) buttons |= GamepadButton.RS;
                    if (HasBit(16)) buttons |= GamepadButton.DPadUp;
                    if (HasBit(17)) buttons |= GamepadButton.DPadDown;
                    if (HasBit(18)) buttons |= GamepadButton.DPadLeft;
                    if (HasBit(19)) buttons |= GamepadButton.DPadRight;
                    break;

                case RawDirectInputLayout.NintendoDirectInput:
                    // Windows DirectInput 下的 Switch Pro：Bit0=物理下(B), Bit1=物理右(A), Bit2=物理左(Y), Bit3=物理上(X)
                    // 映射到统一的 Xbox 物理方位：A=下(Bit0), B=右(Bit1), X=左(Bit2), Y=上(Bit3)，再交由 KeymarkStyle=NintendoSwitch 默认槽位适配
                    if (HasBit(0)) buttons |= GamepadButton.A;
                    if (HasBit(1)) buttons |= GamepadButton.B;
                    if (HasBit(2)) buttons |= GamepadButton.X;
                    if (HasBit(3)) buttons |= GamepadButton.Y;
                    if (HasBit(4)) buttons |= GamepadButton.LB;  // L
                    if (HasBit(5)) buttons |= GamepadButton.RB;  // R
                    if (HasBit(6)) { buttons |= GamepadButton.LT; digitalLt = true; } // ZL
                    if (HasBit(7)) { buttons |= GamepadButton.RT; digitalRt = true; } // ZR
                    if (HasBit(8) || HasBit(13)) buttons |= GamepadButton.View;       // Minus / Capture
                    if (HasBit(9)) buttons |= GamepadButton.Menu;                     // Plus
                    if (HasBit(10)) buttons |= GamepadButton.LS;                      // L3
                    if (HasBit(11)) buttons |= GamepadButton.RS;                      // R3
                    if (HasBit(16)) buttons |= GamepadButton.DPadUp;
                    if (HasBit(17)) buttons |= GamepadButton.DPadDown;
                    if (HasBit(18)) buttons |= GamepadButton.DPadLeft;
                    if (HasBit(19)) buttons |= GamepadButton.DPadRight;
                    break;

                case RawDirectInputLayout.StandardXbox:
                default:
                    if (HasBit(0)) buttons |= GamepadButton.A;
                    if (HasBit(1)) buttons |= GamepadButton.B;
                    if (HasBit(2)) buttons |= GamepadButton.X;
                    if (HasBit(3)) buttons |= GamepadButton.Y;
                    if (HasBit(4)) buttons |= GamepadButton.LB;
                    if (HasBit(5)) buttons |= GamepadButton.RB;
                    if (HasBit(6)) buttons |= GamepadButton.View;
                    if (HasBit(7)) buttons |= GamepadButton.Menu;
                    if (HasBit(8)) buttons |= GamepadButton.LS;
                    if (HasBit(9)) buttons |= GamepadButton.RS;
                    if (HasBit(10)) { buttons |= GamepadButton.LT; digitalLt = true; }
                    if (HasBit(11)) { buttons |= GamepadButton.RT; digitalRt = true; }
                    if (HasBit(12) || HasBit(16)) buttons |= GamepadButton.DPadUp;
                    if (HasBit(13) || HasBit(17)) buttons |= GamepadButton.DPadDown;
                    if (HasBit(14) || HasBit(18)) buttons |= GamepadButton.DPadLeft;
                    if (HasBit(15) || HasBit(19)) buttons |= GamepadButton.DPadRight;
                    break;
            }
        }

        private static bool ContainsIgnoreCase(string? source, string value)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
