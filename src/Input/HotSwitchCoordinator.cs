using System;
using UnityEngine;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Input
{
    public class HotSwitchCoordinator
    {
        public bool IsGamepadMode { get; private set; } = false;

        public Action<bool>? OnModeChanged { get; set; }

        private Vector3 _lastPhysicalMousePos;
        private float _lastSwitchTime = 0f;
        private float _lastGamepadActiveTime = -10f;
        private float _lastVirtualSyncTime = -10f;
        private float _lastInjectedClickTime = -10f;
        private int _consecutiveMouseMoveFrames = 0;

        /// <summary>
        /// 当手柄正在模拟左键点击或锁存拖拽时，屏蔽自身注入产生的物理鼠标按下状态与微小位移回弹
        /// </summary>
        public bool SuppressNativeMouseCheck { get; set; } = false;

        public void NotifyNativeMouseInjected()
        {
            _lastInjectedClickTime = Time.unscaledTime;
            _lastPhysicalMousePos = VirtualBaseInput.PhysicalMousePosition;
            _consecutiveMouseMoveFrames = 0;
        }

        public HotSwitchCoordinator()
        {
            _lastPhysicalMousePos = VirtualBaseInput.PhysicalMousePosition;
        }

        public void ForceGamepadMode()
        {
            _consecutiveMouseMoveFrames = 0;
            _lastGamepadActiveTime = Time.unscaledTime;
            if (!IsGamepadMode)
            {
                SwitchToGamepad();
            }
        }

        public void ForceMouseMode()
        {
            _consecutiveMouseMoveFrames = 0;
            if (IsGamepadMode)
            {
                SwitchToMouse();
            }
        }

        public bool IsTyping()
        {
            try
            {
                if (StoreUIManager.IsAnyTyping()) return true;
                if (KeyBindHelper.SuppressHotkeys) return true;
            }
            catch { }
            return false;
        }

        public void NotifyVirtualCursorSynced(Vector2 pos)
        {
            _lastVirtualSyncTime = Time.unscaledTime;
            _lastPhysicalMousePos = VirtualBaseInput.PhysicalMousePosition;
            _consecutiveMouseMoveFrames = 0;
        }

        public void CheckSwitch(Vector2D rawStick, GamepadButton buttons, float deadzone)
        {
            CheckSwitch(rawStick, Vector2D.Zero, buttons, deadzone);
        }

        public void CheckSwitch(Vector2D leftStick, Vector2D rightStick, GamepadButton buttons, float deadzone)
        {
            if (IsTyping())
            {
                if (IsGamepadMode)
                {
                    SwitchToMouse();
                }
                return;
            }

            bool gamepadActive =
                leftStick.Magnitude > deadzone ||
                rightStick.Magnitude > deadzone ||
                buttons != GamepadButton.None;

            if (gamepadActive)
            {
                _lastGamepadActiveTime = Time.unscaledTime;
                _consecutiveMouseMoveFrames = 0;
                _lastPhysicalMousePos = VirtualBaseInput.PhysicalMousePosition;
                if (!IsGamepadMode && (Time.unscaledTime - _lastSwitchTime > 0.2f))
                {
                    SwitchToGamepad();
                }
                return;
            }

            Vector3 currentPhysicalMouse = VirtualBaseInput.PhysicalMousePosition;
            float mouseDeltaSqr = (currentPhysicalMouse - _lastPhysicalMousePos).sqrMagnitude;
            _lastPhysicalMousePos = currentPhysicalMouse;

            // 忽略虚拟跳区同步、虚拟点击后 160ms 内、以及真实手柄操作后 450ms 内的键鼠回波，严防 Steam 桌面模板或松杆回跳误切回键鼠隐藏引导栏
            bool inPostSyncGrace = (Time.unscaledTime - _lastVirtualSyncTime) < 0.16f;
            bool inClickGrace = (Time.unscaledTime - _lastInjectedClickTime) < 0.16f;
            bool inGamepadActivityGrace = (Time.unscaledTime - _lastGamepadActiveTime) < 0.45f;
            float moveThresholdSqr = SuppressNativeMouseCheck ? 900f : 400f;

            if (inPostSyncGrace || inClickGrace || inGamepadActivityGrace || SuppressNativeMouseCheck)
            {
                _consecutiveMouseMoveFrames = 0;
            }
            else if (mouseDeltaSqr > moveThresholdSqr)
            {
                _consecutiveMouseMoveFrames++;
            }
            else
            {
                _consecutiveMouseMoveFrames = 0;
            }

            bool mouseClick = !SuppressNativeMouseCheck && !inClickGrace && !inGamepadActivityGrace &&
                              (VirtualBaseInput.PhysicalGetMouseButton(0) || VirtualBaseInput.PhysicalGetMouseButton(1));
            bool sustainedMouseMove = !inPostSyncGrace && !inClickGrace && !inGamepadActivityGrace && _consecutiveMouseMoveFrames >= 3;
            bool physicalMouseActive = sustainedMouseMove || mouseClick;

            if (physicalMouseActive && IsGamepadMode && (Time.unscaledTime - _lastSwitchTime > 0.25f))
            {
                _consecutiveMouseMoveFrames = 0;
                SwitchToMouse();
            }
        }

        private void SwitchToGamepad()
        {
            IsGamepadMode = true;
            _lastSwitchTime = Time.unscaledTime;
            VirtualBaseInput.IsGamepadActive = true;
            OnModeChanged?.Invoke(true);
        }

        private void SwitchToMouse()
        {
            IsGamepadMode = false;
            _lastSwitchTime = Time.unscaledTime;
            VirtualBaseInput.IsGamepadActive = false;
            OnModeChanged?.Invoke(false);
        }
    }
}
