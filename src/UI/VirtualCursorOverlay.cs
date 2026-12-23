using System;
using UnityEngine;
using UnityEngine.UI;
using DeepSpaceGamepadAccess.Config;
using DeepSpaceGamepadAccess.Core;
using DeepSpaceShared;

namespace DeepSpaceGamepadAccess.UI
{
    public class VirtualCursorOverlay : MonoBehaviour
    {
        public static VirtualCursorOverlay? Instance { get; private set; }

        private Canvas? _canvas;
        private RectTransform? _cursorRect;
        private Image? _cursorImage;

        private Texture2D? _texHollowCircle;
        private Texture2D? _texDiamondLock;
        private Sprite? _spHollowCircle;
        private Sprite? _spDiamondLock;

        private DragState _lastState = DragState.Idle;

        private Sprite[]? _animCursorFrames;
        private Sprite[]? _animLatchFrames;
        private Sprite? _spHoldRingIdle;
        private Sprite[]? _animHoldProgress;
        private Image? _holdRingImage;

        private float _animTimer;
        private int _currentFrame;
        private float _pulseBurstScale = 1f;
        private Vector2D _latestScreenPos = new Vector2D(960f, 540f);
        private bool _hasPosUpdate = false;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadAssets();
            BuildProceduralSprites();
            CreateUI();
        }

        private void LoadAssets()
        {
            try
            {
                const string modDir = "";
                var idleFrames = SharedAssetLoader.LoadSpriteFrames(modDir, "anim_cursor_pointer_f", 4);
                if (idleFrames != null && idleFrames.Length > 0)
                {
                    _animCursorFrames = idleFrames;
                }

                var latchFrames = SharedAssetLoader.LoadSpriteFrames(modDir, "anim_cursor_latch_f", 4);
                if (latchFrames != null && latchFrames.Length > 0)
                {
                    _animLatchFrames = latchFrames;
                }

                _spHoldRingIdle = SharedAssetLoader.LoadSprite(modDir, "key_hold_ring_idle.png");
                _animHoldProgress = SharedAssetLoader.LoadSpriteFrames(modDir, "anim_key_hold_progress_f", 3);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] Cursor asset load warning: {ex.Message}");
            }
        }

        private void BuildProceduralSprites()
        {
            _texHollowCircle = CreateCircleTexture(32, 11, 14, Color.white);
            _spHollowCircle = Sprite.Create(_texHollowCircle, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));

            _texDiamondLock = CreateDiamondTexture(32, Color.white);
            _spDiamondLock = Sprite.Create(_texDiamondLock, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
        }

        private static Texture2D CreateCircleTexture(int size, int innerR, int outerR, Color color)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            float center = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center));
                    if (dist >= innerR && dist <= outerR) tex.SetPixel(x, y, color);
                    else if (dist >= innerR - 1 && dist <= outerR + 1) tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0.75f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateDiamondTexture(int size, Color color)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            float center = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Math.Abs(x + 0.5f - center) + Math.Abs(y + 0.5f - center);
                    if (manhattan <= 10) tex.SetPixel(x, y, color);
                    else if (manhattan <= 12) tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0.85f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private void CreateUI()
        {
            var canvasObj = new GameObject("GamepadVirtualCursorCanvas");
            canvasObj.transform.SetParent(transform);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32010;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var cg = canvasObj.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var cursorObj = new GameObject("VirtualCursor");
            cursorObj.transform.SetParent(canvasObj.transform, false);
            _cursorRect = cursorObj.AddComponent<RectTransform>();
            _cursorRect.sizeDelta = new Vector2(42, 42);

            _cursorImage = cursorObj.AddComponent<Image>();
            _cursorImage.sprite = (_animCursorFrames != null && _animCursorFrames.Length > 0) ? _animCursorFrames[0] : _spHollowCircle;
            _cursorImage.color = Color.white;
            _cursorImage.preserveAspect = true;
            _cursorImage.raycastTarget = false;

            var holdObj = new GameObject("HoldProgressRing");
            holdObj.transform.SetParent(cursorObj.transform, false);
            var holdRt = holdObj.AddComponent<RectTransform>();
            holdRt.sizeDelta = new Vector2(54, 54);
            _holdRingImage = holdObj.AddComponent<Image>();
            _holdRingImage.sprite = _spHoldRingIdle;
            _holdRingImage.preserveAspect = true;
            _holdRingImage.raycastTarget = false;
            holdObj.SetActive(false);

            cursorObj.SetActive(false);
        }

        public void SetHoldProgress(float progress)
        {
            if (_holdRingImage == null) return;
            if (progress <= 0.05f)
            {
                _holdRingImage.gameObject.SetActive(false);
                return;
            }

            _holdRingImage.gameObject.SetActive(true);
            if (_animHoldProgress != null && _animHoldProgress.Length > 0)
            {
                int frameIdx = Mathf.Clamp((int)(progress * _animHoldProgress.Length), 0, _animHoldProgress.Length - 1);
                _holdRingImage.sprite = _animHoldProgress[frameIdx];
            }
            else if (_spHoldRingIdle != null)
            {
                _holdRingImage.sprite = _spHoldRingIdle;
            }
        }

        public void SetVisible(bool visible)
        {
            if (_cursorRect != null)
            {
                bool wasActive = _cursorRect.gameObject.activeSelf;
                _cursorRect.gameObject.SetActive(visible);
                if (_cursorImage != null) _cursorImage.enabled = visible;
                if (visible && !wasActive) _pulseBurstScale = 1.18f;
            }
        }

        public bool IsVisible => _cursorRect != null && _cursorRect.gameObject.activeSelf;

        private void Update()
        {
            if (_cursorImage == null || _cursorRect == null || !_cursorRect.gameObject.activeSelf) return;

            float dt = Time.unscaledDeltaTime;
            if (_pulseBurstScale > 1.0f)
            {
                _pulseBurstScale = Mathf.MoveTowards(_pulseBurstScale, 1.0f, dt * 1.4f);
            }

            if (_lastState == DragState.LatchedDragging)
            {
                if (_animLatchFrames != null && _animLatchFrames.Length > 0)
                {
                    _animTimer += dt;
                    if (_animTimer >= 0.11f)
                    {
                        _animTimer = 0f;
                        _currentFrame = (_currentFrame + 1) % _animLatchFrames.Length;
                        _cursorImage.sprite = _animLatchFrames[_currentFrame];
                    }
                }
            }
            else if (_animCursorFrames != null && _animCursorFrames.Length > 0)
            {
                float interval = _lastState == DragState.HoveringItem ? 0.08f : 0.13f;
                _animTimer += dt;
                if (_animTimer >= interval)
                {
                    _animTimer = 0f;
                    _currentFrame = (_currentFrame + 1) % _animCursorFrames.Length;
                    _cursorImage.sprite = _animCursorFrames[_currentFrame];
                }
            }
        }

        private void LateUpdate()
        {
            if (_hasPosUpdate && _cursorRect != null && _cursorRect.gameObject.activeSelf)
            {
                ApplyRectPosition(_latestScreenPos);
            }
        }

        private void ApplyRectPosition(Vector2D screenPos)
        {
            if (_cursorRect == null) return;
            if (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay && _canvas.worldCamera != null)
            {
                var canvasRt = _canvas.transform as RectTransform;
                if (canvasRt != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    canvasRt, new Vector2(screenPos.X, screenPos.Y), _canvas.worldCamera, out Vector3 worldPos))
                {
                    _cursorRect.position = worldPos;
                }
                else
                {
                    _cursorRect.position = new Vector3(screenPos.X, screenPos.Y, 0f);
                }
            }
            else
            {
                _cursorRect.position = new Vector3(screenPos.X, screenPos.Y, 0f);
            }
        }

        public void UpdateCursor(Vector2D screenPos, DragState state)
        {
            if (_cursorRect == null || _cursorImage == null) return;

            if (!_cursorRect.gameObject.activeSelf)
            {
                _cursorRect.gameObject.SetActive(true);
            }
            if (!_cursorImage.enabled)
            {
                _cursorImage.enabled = true;
            }

            _latestScreenPos = screenPos;
            _hasPosUpdate = true;
            ApplyRectPosition(screenPos);

            float userScale = Mathf.Clamp(GamepadSettings.Instance.CursorScale, 0.75f, 1.25f);
            float breath = state == DragState.HoveringItem
                ? 1.0f + 0.06f * Mathf.Sin(Time.unscaledTime * 7.5f)
                : (state == DragState.LatchedDragging ? 1.04f + 0.04f * Mathf.Sin(Time.unscaledTime * 8.5f) : 1.0f);
            float finalScale = userScale * breath * _pulseBurstScale;
            _cursorRect.localScale = new Vector3(finalScale, finalScale, 1f);

            if (state != _lastState)
            {
                _lastState = state;
                _currentFrame = 0;
                _animTimer = 0f;
                _pulseBurstScale = 1.15f;

                int preset = GamepadSettings.Instance.CursorColorPreset;
                switch (state)
                {
                    case DragState.LatchedDragging:
                        _cursorImage.sprite = (_animLatchFrames != null && _animLatchFrames.Length > 0)
                            ? _animLatchFrames[0]
                            : _spDiamondLock;
                        _cursorImage.color = Color.white;
                        _cursorRect.sizeDelta = new Vector2(46, 46);
                        break;

                    case DragState.HoveringItem:
                        _cursorImage.sprite = (_animCursorFrames != null && _animCursorFrames.Length > 0)
                            ? _animCursorFrames[0]
                            : _spHollowCircle;
                        _cursorImage.color = new Color(1.0f, 0.96f, 0.72f, 1.0f);
                        _cursorRect.sizeDelta = new Vector2(46, 46);
                        break;

                    default:
                        _cursorImage.sprite = (_animCursorFrames != null && _animCursorFrames.Length > 0)
                            ? _animCursorFrames[0]
                            : _spHollowCircle;
                        _cursorImage.color = preset == 0 ? Color.white : GamepadSettings.Instance.GetCursorColor();
                        _cursorRect.sizeDelta = new Vector2(42, 42);
                        break;
                }
            }
        }
    }
}
