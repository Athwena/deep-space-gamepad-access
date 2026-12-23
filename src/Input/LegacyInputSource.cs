using System;
using UnityEngine;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Input
{
    /// <summary>
    /// 零 native 权限的纯托管 Unity Input 后端（用于非 Steam 环境、关闭 Steam 输入或跨平台兜底）：
    /// 1. 使用 globalgamemanagers 内置真实轴（左摇杆 Horizontal/Vertical，Xbox 十字键 Debug Horizontal/Vertical）
    /// 2. 自动屏蔽键盘 WASD / 方向键对内置共享轴的干扰
    /// 3. 对第 6/7 根轴执行静息基线校准，防止 DirectInput 扳机静息 -1.0 造成十字键或摇杆卡死
    /// 4. 统一标准化 Xbox / Sony DirectInput / Nintendo Switch Pro DirectInput 物理按键位序
    /// </summary>
    public class LegacyInputSource : IGamepadHardwareSource
    {
        public bool IsConnected { get; private set; }
        public string DeviceName { get; private set; } = "None";

        private float _lastCheckTime = -10f;
        private Vector2D _leftStickFilter;
        private Vector2D _rightStickFilter;
        private AxisBaselineGuard _axis6Guard;
        private AxisBaselineGuard _axis7Guard;
        private string _lastKnownName = string.Empty;
        private string[] _joystickNames = Array.Empty<string>();
        private int _activeSlot = -1;

        public LegacyInputSource()
        {
            CheckConnection();
        }

        private void CheckConnection()
        {
            _joystickNames = UnityEngine.Input.GetJoystickNames() ?? Array.Empty<string>();
            int chosen = ControllerProfileNormalizer.SelectPreferredJoystickSlot(_joystickNames, _activeSlot, -1);
            bool found = chosen >= 0;
            string foundName = found ? _joystickNames[chosen] : "None";

            if (!found || chosen != _activeSlot || !string.Equals(foundName, _lastKnownName, StringComparison.Ordinal))
            {
                _axis6Guard.Reset();
                _axis7Guard.Reset();
                _activeSlot = chosen;
                _lastKnownName = found ? foundName : string.Empty;
            }

            IsConnected = found;
            DeviceName = foundName;
        }

        public DetectedControllerBrand DetectedBrand =>
            IsConnected ? ControllerProfileNormalizer.ClassifyBrandFromName(DeviceName) : DetectedControllerBrand.Unknown;

        public bool IsSonyController => DetectedBrand == DetectedControllerBrand.PlayStation;
        public bool IsNintendoController => DetectedBrand == DetectedControllerBrand.NintendoSwitch;

        public bool HasKnownGamepadName =>
            IsConnected && ControllerProfileNormalizer.IsLikelyGamepadName(DeviceName);

        public void RefreshConnectionThrottled()
        {
            if (Time.unscaledTime - _lastCheckTime > 0.5f)
            {
                _lastCheckTime = Time.unscaledTime;
                CheckConnection();
            }
        }

        private static uint ReadSlotButtonMask(int slotIndex)
        {
            int baseCode = (int)KeyCode.Joystick1Button0 + (slotIndex * 20);
            uint mask = 0;
            for (int b = 0; b < 20; b++)
            {
                if (UnityEngine.Input.GetKey((KeyCode)(baseCode + b)))
                {
                    mask |= (1u << b);
                }
            }
            return mask;
        }

        public void Poll(out GamepadButton heldButtons, out Vector2D leftStick, out Vector2D rightStick, out float lt, out float rt)
        {
            RefreshConnectionThrottled();

            heldButtons = GamepadButton.None;
            leftStick = Vector2D.Zero;
            rightStick = Vector2D.Zero;
            lt = 0f;
            rt = 0f;

            if (_joystickNames.Length == 0)
            {
                IsConnected = false;
                DeviceName = "None";
                _activeSlot = -1;
                return;
            }

            // 1. 按槽位独立读取并标准化每个接入设备（最多 8 个槽位），杜绝空槽/虚拟外设/双品牌共存互相串位
            int maxSlots = Math.Min(8, _joystickNames.Length);
            int activeInputSlot = -1;
            GamepadButton activeButtons = GamepadButton.None;
            bool activeDigLt = false;
            bool activeDigRt = false;

            for (int s = 0; s < maxSlots; s++)
            {
                string? slotName = _joystickNames[s];
                if (string.IsNullOrWhiteSpace(slotName)) continue;

                uint slotMask = ReadSlotButtonMask(s);
                if (slotMask == 0) continue;

                var slotLayout = ControllerProfileNormalizer.ResolveRawLayout(slotName);
                ControllerProfileNormalizer.MapRawJoystickButtons(slotLayout, slotMask, out var sBtns, out bool sLt, out bool sRt);
                if (sBtns != GamepadButton.None && (activeInputSlot < 0 || s == _activeSlot))
                {
                    activeInputSlot = s;
                    activeButtons = sBtns;
                    activeDigLt = sLt;
                    activeDigRt = sRt;
                }
            }

            int chosenSlot = ControllerProfileNormalizer.SelectPreferredJoystickSlot(_joystickNames, _activeSlot, activeInputSlot);
            if (chosenSlot < 0)
            {
                IsConnected = false;
                DeviceName = "None";
                _activeSlot = -1;
                _lastKnownName = string.Empty;
                return;
            }

            string chosenName = _joystickNames[chosenSlot];
            if (chosenSlot != _activeSlot || !string.Equals(chosenName, _lastKnownName, StringComparison.Ordinal))
            {
                _axis6Guard.Reset();
                _axis7Guard.Reset();
                _activeSlot = chosenSlot;
                _lastKnownName = chosenName;
            }
            IsConnected = true;
            DeviceName = chosenName;

            var rawLayout = ControllerProfileNormalizer.ResolveRawLayout(chosenName);
            if (chosenSlot == activeInputSlot)
            {
                heldButtons = activeButtons;
                if (activeDigLt) lt = 1.0f;
                if (activeDigRt) rt = 1.0f;
            }
            else
            {
                uint mask = ReadSlotButtonMask(chosenSlot);
                ControllerProfileNormalizer.MapRawJoystickButtons(rawLayout, mask, out heldButtons, out bool digLt, out bool digRt);
                if (digLt) lt = 1.0f;
                if (digRt) rt = 1.0f;
            }

            // 2. 左摇杆：Unity Horizontal / Vertical 同名注册了键盘 (WASD/方向键) 与手柄摇杆；
            //    按键按住期间屏蔽共享轴读数，严防键盘移动键被误识别为手柄推杆
            bool kbX = UnityEngine.Input.GetKey(KeyCode.A) || UnityEngine.Input.GetKey(KeyCode.D) ||
                       UnityEngine.Input.GetKey(KeyCode.LeftArrow) || UnityEngine.Input.GetKey(KeyCode.RightArrow);
            bool kbY = UnityEngine.Input.GetKey(KeyCode.W) || UnityEngine.Input.GetKey(KeyCode.S) ||
                       UnityEngine.Input.GetKey(KeyCode.UpArrow) || UnityEngine.Input.GetKey(KeyCode.DownArrow);

            float lx = kbX ? 0f : NormalizeStickAxis(SafeReadAxis("Horizontal"));
            float ly = kbY ? 0f : NormalizeStickAxis(SafeReadAxis("Vertical"));
            leftStick = ApplyStickFilter(_leftStickFilter, lx, ly, out _leftStickFilter);

            // 3. 第 6/7 根手柄轴（globalgamemanagers 中名为 Debug Horizontal / Debug Vertical）
            //    同样屏蔽键盘方向键，并经由 AxisBaselineGuard 过滤 DirectInput 扳机静息偏置
            bool arrowX = UnityEngine.Input.GetKey(KeyCode.LeftArrow) || UnityEngine.Input.GetKey(KeyCode.RightArrow);
            bool arrowY = UnityEngine.Input.GetKey(KeyCode.UpArrow) || UnityEngine.Input.GetKey(KeyCode.DownArrow);
            float axis6 = _axis6Guard.Filter(arrowX ? 0f : NormalizeStickAxis(SafeReadAxis("Debug Horizontal")));
            float axis7 = _axis7Guard.Filter(arrowY ? 0f : NormalizeStickAxis(SafeReadAxis("Debug Vertical")));

            // 4. 按设备真实 HID 布局解析第 6/7 根内置轴：
            //    - StandardXbox (含 Steam Input 虚拟 Xbox): 6/7 轴固定为十字键 X / Y
            //    - SonyDirectInput (未经过 Steam Input 的原生 PS USB/蓝牙): 第 6 轴为右摇杆 Y，第 7 轴为十字键 X
            if (rawLayout == RawDirectInputLayout.StandardXbox)
            {
                if (axis6 < -0.55f) heldButtons |= GamepadButton.DPadLeft;
                else if (axis6 > 0.55f) heldButtons |= GamepadButton.DPadRight;

                if (axis7 > 0.55f) heldButtons |= GamepadButton.DPadUp;
                else if (axis7 < -0.55f) heldButtons |= GamepadButton.DPadDown;

                rightStick = ApplyStickFilter(_rightStickFilter, 0f, 0f, out _rightStickFilter);
            }
            else if (rawLayout == RawDirectInputLayout.SonyDirectInput)
            {
                float ry = Math.Abs(axis6) > 0.08f ? -axis6 : 0f;
                rightStick = ApplyStickFilter(_rightStickFilter, 0f, ry, out _rightStickFilter);

                if (axis7 < -0.55f) heldButtons |= GamepadButton.DPadLeft;
                else if (axis7 > 0.55f) heldButtons |= GamepadButton.DPadRight;
            }
            else
            {
                rightStick = ApplyStickFilter(_rightStickFilter, 0f, 0f, out _rightStickFilter);
            }
        }

        private static float SafeReadAxis(string axisName)
        {
            try
            {
                return UnityEngine.Input.GetAxisRaw(axisName);
            }
            catch (ArgumentException)
            {
                return 0f;
            }
        }

        private static float NormalizeStickAxis(float value)
        {
            if (!float.IsFinite(value)) return 0f;
            if (Math.Abs(value) < 0.0001f) return 0f;
            return Math.Max(-1f, Math.Min(1f, value));
        }

        private static Vector2D ApplyStickFilter(Vector2D previous, float x, float y, out Vector2D filtered)
        {
            const float smoothing = 0.40f;
            filtered = new Vector2D(
                previous.X + (x - previous.X) * smoothing,
                previous.Y + (y - previous.Y) * smoothing);
            return filtered;
        }
    }

    public class GamepadDiagnosticController : MonoBehaviour
    {
        private readonly IGamepadHardwareSource _source = new CompositeGamepadSource();
        private float _nextLogTime;

        private void Update()
        {
            if (Time.unscaledTime < _nextLogTime) return;
            _nextLogTime = Time.unscaledTime + 2f;
            _source.Poll(out var buttons, out var left, out var right, out float lt, out float rt);
            Debug.Log($"[GamepadDiagnostic] Connected={_source.IsConnected}; Device={_source.DeviceName}; Joysticks={UnityEngine.Input.GetJoystickNames().Length}; Left={left.X:0.000},{left.Y:0.000}; Right={right.X:0.000},{right.Y:0.000}; LT={lt:0.000}; RT={rt:0.000}; Buttons={buttons}");
        }
    }
}
