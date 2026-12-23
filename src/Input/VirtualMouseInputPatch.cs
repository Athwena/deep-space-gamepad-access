using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Input
{
    public class VirtualBaseInput : BaseInput
    {
        public static VirtualBaseInput? Instance { get; private set; }

        public static Vector2 VirtualPosition { get; set; } = new Vector2(960f, 540f);
        public static Vector2 VirtualScrollDelta { get; set; } = Vector2.zero;

        public static bool VirtualMouse0Held { get; set; } = false;
        public static bool VirtualMouse0Down { get; set; } = false;
        public static bool VirtualMouse0Up { get; set; } = false;

        public static bool VirtualMouse1Held { get; set; } = false;
        public static bool VirtualMouse1Down { get; set; } = false;
        public static bool VirtualMouse1Up { get; set; } = false;

        public static bool IsGamepadActive { get; set; } = false;
        public static Vector3 PhysicalMousePosition
        {
            get
            {
                if (Instance == null)
                {
                    bool prev = VirtualMouseInputPatch.BypassMousePatch;
                    VirtualMouseInputPatch.BypassMousePatch = true;
                    try { return UnityEngine.Input.mousePosition; }
                    finally { VirtualMouseInputPatch.BypassMousePatch = prev; }
                }
                return Instance.PhysicalMousePositionInternal;
            }
        }

        private Vector3 PhysicalMousePositionInternal
        {
            get
            {
                bool prev = VirtualMouseInputPatch.BypassMousePatch;
                VirtualMouseInputPatch.BypassMousePatch = true;
                try { return base.mousePosition; }
                finally { VirtualMouseInputPatch.BypassMousePatch = prev; }
            }
        }

        public static bool PhysicalGetMouseButton(int button)
        {
            if (Instance != null) return Instance.GetPhysicalMouseButton(button);
            bool prev = VirtualMouseInputPatch.BypassMousePatch;
            VirtualMouseInputPatch.BypassMousePatch = true;
            try { return UnityEngine.Input.GetMouseButton(button); }
            finally { VirtualMouseInputPatch.BypassMousePatch = prev; }
        }

        private bool GetPhysicalMouseButton(int button)
        {
            bool prev = VirtualMouseInputPatch.BypassMousePatch;
            VirtualMouseInputPatch.BypassMousePatch = true;
            try
            {
                return button switch
                {
                    0 => base.GetMouseButton(0),
                    1 => base.GetMouseButton(1),
                    _ => false
                };
            }
            finally { VirtualMouseInputPatch.BypassMousePatch = prev; }
        }

        public VirtualBaseInput()
        {
            Instance = this;
        }

        public override bool mousePresent => true;

        public override Vector2 mousePosition
        {
            get
            {
                if (IsGamepadActive) return VirtualPosition;
                return base.mousePosition;
            }
        }

        public override Vector2 mouseScrollDelta
        {
            get
            {
                if (IsGamepadActive && VirtualScrollDelta.sqrMagnitude > 1e-4f)
                    return VirtualScrollDelta;
                return base.mouseScrollDelta;
            }
        }

        public override bool GetMouseButton(int button)
        {
            if (IsGamepadActive)
            {
                if (button == 0) return VirtualMouse0Held;
                if (button == 1) return VirtualMouse1Held;
            }
            return base.GetMouseButton(button);
        }

        public override bool GetMouseButtonDown(int button)
        {
            if (IsGamepadActive)
            {
                if (button == 0) return VirtualMouse0Down;
                if (button == 1) return VirtualMouse1Down;
            }
            return base.GetMouseButtonDown(button);
        }

        public override bool GetMouseButtonUp(int button)
        {
            if (IsGamepadActive)
            {
                if (button == 0) return VirtualMouse0Up;
                if (button == 1) return VirtualMouse1Up;
            }
            return base.GetMouseButtonUp(button);
        }
    }

    /// <summary>
    /// Harmony 补丁：重定向柜台物体拾取射线与全局鼠标静态调用，确保 100% 覆盖柜台 2D 物体与场景设施
    /// </summary>
    public static class VirtualMouseInputPatch
    {
        private static Harmony? _harmony;
        public static bool BypassMousePatch { get; set; } = false;

        public static void ApplyPatches()
        {
            if (_harmony != null) return;
            _harmony = new Harmony("com.athwena.deep_space_gamepad_access.input");
            int patchedCount = 0;

            bool TryPatchPrefix(System.Reflection.MethodBase? target, string prefixName)
            {
                if (target == null) return false;
                if ((target.GetMethodImplementationFlags() & System.Reflection.MethodImplAttributes.InternalCall) != 0)
                {
                    return false;
                }
                try
                {
                    _harmony?.Patch(target, prefix: new HarmonyMethod(typeof(VirtualMouseInputPatch), prefixName));
                    patchedCount++;
                    return true;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[GamepadAccess] Patch skipped ({target.DeclaringType?.Name}.{target.Name}): {ex.Message}");
                    return false;
                }
            }

            // 1. 重定向 UnityEngine.Input 托管包装方法（跳过 InternalCall 方法，避免 MonoMod 抛异常阻断后续射线补丁）
            TryPatchPrefix(AccessTools.PropertyGetter(typeof(UnityEngine.Input), nameof(UnityEngine.Input.mousePosition)), nameof(Prefix_GetMousePosition));
            TryPatchPrefix(AccessTools.PropertyGetter(typeof(UnityEngine.Input), nameof(UnityEngine.Input.mouseScrollDelta)), nameof(Prefix_GetMouseScrollDelta));
            TryPatchPrefix(AccessTools.Method(typeof(UnityEngine.Input), "GetKey", new[] { typeof(KeyCode) }), nameof(Prefix_GetKey));
            TryPatchPrefix(AccessTools.Method(typeof(UnityEngine.Input), "GetKeyDown", new[] { typeof(KeyCode) }), nameof(Prefix_GetKeyDown));
            TryPatchPrefix(AccessTools.Method(typeof(UnityEngine.Input), "GetKeyUp", new[] { typeof(KeyCode) }), nameof(Prefix_GetKeyUp));

            // 1.5 重定向 InputActionManager 的托管鼠标键检测（解决 Unity InternalCall GetMouseButtonDown 无法直接拦截的问题）
            TryPatchPrefix(AccessTools.Method(typeof(InputActionManager), "GetMouseKeyDown", new[] { typeof(KeyCode) }), nameof(Prefix_InputActionGetMouseKeyDown));
            TryPatchPrefix(AccessTools.Method(typeof(InputActionManager), "GetMouseKeyUp", new[] { typeof(KeyCode) }), nameof(Prefix_InputActionGetMouseKeyUp));

            // 2. 机器页签 / 垃圾桶投放区射线同步（RenderHandler.RaycastElement 泛型方法本身通过已劫持的 Input.mousePosition 传参，
            //    不对 MakeGenericMethod<T>(Vector2) 使用 ref __0 前置补丁以免 Mono Harmony 破坏值类型参数传递！）
            TryPatchPrefix(AccessTools.Method(typeof(MachineryTabs), "FindTabAt"), nameof(Prefix_RaycastElement));

            // 3. 纯托管替代方案：接管 CustomEventHandler.GetButtonDown 与 StoreMagnifyingWindow.Update，消除 user32.dll mouse_event 依赖
            TryPatchPrefix(typeof(CustomEventHandler).GetMethod("GetButtonDown", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic),
                nameof(Prefix_CustomEventGetButtonDown));
            var magUpdate = typeof(StoreMagnifyingWindow).GetMethod("Update", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (magUpdate != null)
            {
                try
                {
                    _harmony?.Patch(magUpdate, postfix: new HarmonyMethod(typeof(VirtualMouseInputPatch), nameof(Postfix_StoreMagnifyingUpdate)));
                    patchedCount++;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[GamepadAccess] Patch skipped (StoreMagnifyingWindow.Update): {ex.Message}");
                }
            }

            Debug.Log($"[GamepadAccess] Safe item raycast & unified virtual input patches enabled ({patchedCount} targets).");
        }

        public static void RemovePatches()
        {
            try
            {
                _harmony?.UnpatchAll("com.athwena.deep_space_gamepad_access.input");
                _harmony = null;
            }
            catch { }
        }

        public static void Prefix_RaycastElement(ref Vector2 __0)
        {
            if (VirtualBaseInput.IsGamepadActive)
            {
                __0 = VirtualBaseInput.VirtualPosition;
            }
        }

        public static void Prefix_RaycastFindParentElement(ref Vector2 __0)
        {
            if (VirtualBaseInput.IsGamepadActive)
            {
                __0 = VirtualBaseInput.VirtualPosition;
            }
        }

        public static bool Prefix_GetMousePosition(ref Vector3 __result)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive)
            {
                __result = new Vector3(VirtualBaseInput.VirtualPosition.x, VirtualBaseInput.VirtualPosition.y, 0f);
                return false; // 拦截原生读取，返回手柄虚拟光标位置
            }
            return true;
        }

        public static bool Prefix_GetMouseScrollDelta(ref Vector2 __result)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive)
            {
                __result = VirtualBaseInput.VirtualScrollDelta;
                return false;
            }
            return true;
        }

        public static bool Prefix_GetKey(ref bool __result, KeyCode key)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive && (key == KeyCode.Mouse0 || key == KeyCode.Mouse1))
            {
                __result = key == KeyCode.Mouse0 ? VirtualBaseInput.VirtualMouse0Held : VirtualBaseInput.VirtualMouse1Held;
                return false;
            }
            return true;
        }

        public static bool Prefix_GetKeyDown(ref bool __result, KeyCode key)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive && (key == KeyCode.Mouse0 || key == KeyCode.Mouse1))
            {
                __result = key == KeyCode.Mouse0 ? VirtualBaseInput.VirtualMouse0Down : VirtualBaseInput.VirtualMouse1Down;
                return false;
            }
            return true;
        }

        public static bool Prefix_GetKeyUp(ref bool __result, KeyCode key)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive && (key == KeyCode.Mouse0 || key == KeyCode.Mouse1))
            {
                __result = key == KeyCode.Mouse0 ? VirtualBaseInput.VirtualMouse0Up : VirtualBaseInput.VirtualMouse1Up;
                return false;
            }
            return true;
        }

        public static bool Prefix_InputActionGetMouseKeyDown(ref bool __result, KeyCode code)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive && (code == KeyCode.Mouse0 || code == KeyCode.Mouse1))
            {
                __result = code == KeyCode.Mouse0 ? VirtualBaseInput.VirtualMouse0Down : VirtualBaseInput.VirtualMouse1Down;
                return false;
            }
            return true;
        }

        public static bool Prefix_InputActionGetMouseKeyUp(ref bool __result, KeyCode code)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive && (code == KeyCode.Mouse0 || code == KeyCode.Mouse1))
            {
                __result = code == KeyCode.Mouse0 ? VirtualBaseInput.VirtualMouse0Up : VirtualBaseInput.VirtualMouse1Up;
                return false;
            }
            return true;
        }

        public static bool Prefix_CustomEventGetButtonDown(ref PointerEventData.InputButton __result)
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive)
            {
                if (VirtualBaseInput.VirtualMouse0Down)
                {
                    __result = PointerEventData.InputButton.Left;
                    return false;
                }
                if (VirtualBaseInput.VirtualMouse1Down)
                {
                    __result = PointerEventData.InputButton.Right;
                    return false;
                }
            }
            return true;
        }

        public static void Postfix_StoreMagnifyingUpdate()
        {
            if (!BypassMousePatch && VirtualBaseInput.IsGamepadActive && VirtualBaseInput.VirtualMouse0Down)
            {
                var ui = StoreUIManager.Instance;
                if (ui != null && ui.isMagnifyingMode && !ui.hoveringStoreUI)
                {
                    ui.ToggleMagnifyZoom();
                }
            }
        }

        private static StandaloneInputModule? _cachedInputModule;

        public static void EnsureBaseInputInjected()
        {
            if (EventSystem.current == null) return;
            var currentModule = EventSystem.current.currentInputModule as StandaloneInputModule;
            if (currentModule == null) return;
            if (currentModule == _cachedInputModule && currentModule.inputOverride is VirtualBaseInput) return;

            _cachedInputModule = currentModule;
            var virtualInput = EventSystem.current.gameObject.GetComponent<VirtualBaseInput>()
                               ?? EventSystem.current.gameObject.AddComponent<VirtualBaseInput>();
            currentModule.inputOverride = virtualInput;
        }
    }
}
