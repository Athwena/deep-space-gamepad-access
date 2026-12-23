using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Adapter
{
    public class SafetyReleaseWatcher : MonoBehaviour
    {
        public static SafetyReleaseWatcher? Instance { get; private set; }
        public DragLatchStateMachine? StateMachine { get; set; }
        public Action? OnSafetyReleaseAction { get; set; }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
        }

        private void OnSceneChanged(Scene oldScene, Scene newScene)
        {
            TriggerSafetyRelease("SceneChanged: " + newScene.name);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                TriggerSafetyRelease("ApplicationLostFocus");
            }
        }

        public void TriggerSafetyRelease(string reason)
        {
            try
            {
                Debug.Log($"[GamepadAccess] TriggerSafetyRelease invoked: {reason}");
                OnSafetyReleaseAction?.Invoke();
                StateMachine?.ForceSafetyRelease();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] SafetyRelease error: {ex.Message}");
            }
        }
    }
}
