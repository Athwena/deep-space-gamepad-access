using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DeepSpaceGamepadAccess.Adapter;
using DeepSpaceGamepadAccess.Config;
using DeepSpaceGamepadAccess.Core;
using DeepSpaceGamepadAccess.Input;
using DeepSpaceShared;

namespace DeepSpaceGamepadAccess.UI
{
    /// <summary>
    /// 手柄情景化 HUD 提示条（纯 UGUI + TextMeshPro + Flow 赛博朋克金属 CRT 9-slice 外框）
    /// 还原《深空当铺》复古工业微光与点阵像素风格，支持 Xbox/PS/Switch 图形化按键、中英文切换与入场平滑动效
    /// </summary>
    public class ContextPromptBar : MonoBehaviour
    {
        public static ContextPromptBar? Instance { get; private set; }

        private Canvas? _canvas;
        private GameObject? _barContainer;
        private RectTransform? _barRect;
        private GameObject? _chipsContainer;
        private CanvasGroup? _canvasGroup;
        private Image? _ledDot;
        private RectTransform? _gripRect;
        private Image? _gripImg;
        private GameObject? _lockBtnObj;
        private RectTransform? _lockRect;
        private Image? _lockImg;
        private GameObject? _hideBtnObj;
        private RectTransform? _hideRect;
        private Image? _hideImg;
        private Sprite? _spGrip;
        private Sprite? _spLockClosed;
        private Sprite? _spLockOpen;
        private Sprite? _spCloseCross;
        private float _lockFlashTimer = 0f;

        private GameObject? _toastObj;
        private RectTransform? _toastRect;
        private Image? _toastBgImg;
        private Image? _toastIconImg;
        private TextMeshProUGUI? _toastText;
        private LayoutElement? _toastTextLayout;
        private CanvasGroup? _toastCg;
        private float _toastRemaining = 0f;
        private float _toastPopScale = 1f;

        private readonly Dictionary<string, Sprite> _buttonSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private Sprite? _spHudBezel;
        private Sprite? _spToastBezel;
        private Sprite? _spToastInfo;
        private Sprite? _spToastWarn;
        private readonly List<GameObject> _activeChips = new List<GameObject>();

        private PromptContext _lastContext = PromptContext.ShopFloor;
        private DragState _lastState = DragState.Idle;
        private KeymarkStyle _lastStyle = KeymarkStyle.Xbox;
        private DragMode _lastDragMode = DragMode.TapToLatch;
        private DPadShopMode _lastShopMode = DPadShopMode.ShopShortcuts;
        private bool _lastIsChinese = true;
        private int _lastBatchCount = 0;
        private bool _lastHoveringBatch = false;
        private bool _lastCanBoxSelect = false;
        private bool _lastHasScrollable = false;
        private bool _lastLocked = false;
        private KeyCode _lastGrabKey = KeyCode.None;
        private KeyCode _lastCancelKey = KeyCode.None;
        private KeyCode _lastRotateKey = KeyCode.None;
        private KeyCode _lastFlipKey = KeyCode.None;
        private bool _modeVisible = false;
        private float _popScale = 1f;
        private float _lastChipRebuildTime = -10f;

        private bool _isDraggingBar = false;
        private Vector2 _dragOffsetScreen;
        private bool _hasPreviewOverride = false;
        private bool _previewVisible = true;
        private float _previewOpacity = 0.95f;
        private float _previewScale = 1.0f;
        private PromptBarDockPreset _previewDock = PromptBarDockPreset.BottomCenter;
        private bool _previewLocked = false;

        public bool IsDraggingBar => _isDraggingBar;
        public bool IsActuallyVisible => _barContainer != null && _barContainer.activeSelf && EffectiveShowBar;

        private bool EffectiveShowBar => _hasPreviewOverride ? _previewVisible : GamepadSettings.Instance.ShowPromptBar;
        private float EffectiveOpacity => _hasPreviewOverride ? _previewOpacity : GamepadSettings.Instance.PromptBarOpacity;
        private float EffectiveScale => _hasPreviewOverride ? _previewScale : GamepadSettings.Instance.PromptBarScale;
        private PromptBarDockPreset EffectiveDock => _hasPreviewOverride ? _previewDock : GamepadSettings.Instance.PromptBarPosition;
        private bool EffectiveLocked => _hasPreviewOverride ? _previewLocked : GamepadSettings.Instance.PromptBarLocked;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadButtonSprites();
            CreateUI();
        }

        private void Start()
        {
            EnsureFontsUpToDate();
        }

        private void EnsureFontsUpToDate()
        {
            var cjk = SharedAssetLoader.GetChineseFont();
            if (cjk != null && _toastText != null && _toastText.font != cjk)
            {
                _toastText.font = cjk;
            }
        }

        private void LoadButtonSprites()
        {
            try
            {
                const string modDirectory = "";
                _spHudBezel = SharedAssetLoader.LoadSprite(modDirectory, "hud_bezel.png", new Vector4(36, 36, 36, 36));
                _spToastBezel = SharedAssetLoader.LoadSprite(modDirectory, "toast_bezel.png", new Vector4(26, 26, 26, 26));
                _spToastInfo = SharedAssetLoader.LoadSprite(modDirectory, "icon_toast_info.png");
                _spToastWarn = SharedAssetLoader.LoadSprite(modDirectory, "icon_toast_warn.png");

                string[] buttonFiles = new[]
                {
                    "button_a.png", "button_b.png", "button_x.png", "button_y.png",
                    "bumper_lb.png", "bumper_rb.png", "trigger_lt.png", "trigger_rt.png",
                    "button_view.png", "button_menu.png", "stick_l_press.png", "stick_r_press.png",
                    "dpad_up.png", "dpad_down.png", "dpad_left.png", "dpad_right.png"
                };

                foreach (var f in buttonFiles)
                {
                    var sp = SharedAssetLoader.LoadSprite(modDirectory, f);
                    if (sp != null)
                    {
                        string key = f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                            ? f.Substring(0, f.Length - 4).ToLowerInvariant()
                            : f.ToLowerInvariant();
                        _buttonSprites[key] = sp;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] ContextPromptBar sprite load warning: {ex.Message}");
            }

            _spGrip = BuildGripSprite();
            _spLockClosed = BuildLockSprite(locked: true);
            _spLockOpen = BuildLockSprite(locked: false);
            _spCloseCross = BuildCloseCrossSprite();
            _buttonSprites["ps_cross"] = BuildPlayStationButtonSprite("cross", new Color32(110, 185, 255, 255));
            _buttonSprites["ps_circle"] = BuildPlayStationButtonSprite("circle", new Color32(255, 115, 128, 255));
            _buttonSprites["ps_square"] = BuildPlayStationButtonSprite("square", new Color32(235, 145, 255, 255));
            _buttonSprites["ps_triangle"] = BuildPlayStationButtonSprite("triangle", new Color32(95, 238, 178, 255));
        }

        private static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax;
            float dy = by - ay;
            float lenSq = dx * dx + dy * dy;
            if (lenSq <= 1e-5f) return Mathf.Sqrt((px - ax) * (px - ax) + (py - ay) * (py - ay));
            float t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / lenSq);
            float cx = ax + t * dx;
            float cy = ay + t * dy;
            return Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        }

        private static Sprite BuildPlayStationButtonSprite(string shape, Color32 glyphColor)
        {
            const int size = 28;
            const float center = 14f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float dx = px - center;
                    float dy = py - center;
                    float radial = Mathf.Sqrt(dx * dx + dy * dy);

                    if (radial > 13.0f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float rimAlpha = radial > 12.0f ? Mathf.Clamp01(13.0f - radial) : 1.0f;
                    Color baseCol = radial >= 10.6f
                        ? new Color(0.24f, 0.34f, 0.42f, 0.96f * rimAlpha)
                        : (py > center
                            ? new Color(0.11f, 0.145f, 0.195f, 0.98f)
                            : new Color(0.08f, 0.105f, 0.145f, 0.98f));

                    float dist = shape switch
                    {
                        "cross" => Mathf.Min(
                            DistanceToSegment(dx, dy, -4.6f, -4.6f, 4.6f, 4.6f),
                            DistanceToSegment(dx, dy, -4.6f, 4.6f, 4.6f, -4.6f)),
                        "circle" => Mathf.Abs(radial - 5.2f),
                        "square" => Mathf.Min(
                            Mathf.Min(DistanceToSegment(dx, dy, -4.5f, -4.5f, 4.5f, -4.5f),
                                      DistanceToSegment(dx, dy, -4.5f, 4.5f, 4.5f, 4.5f)),
                            Mathf.Min(DistanceToSegment(dx, dy, -4.5f, -4.5f, -4.5f, 4.5f),
                                      DistanceToSegment(dx, dy, 4.5f, -4.5f, 4.5f, 4.5f))),
                        "triangle" => Mathf.Min(
                            DistanceToSegment(dx, dy, 0f, 5.4f, -5.0f, -3.6f),
                            Mathf.Min(DistanceToSegment(dx, dy, 0f, 5.4f, 5.0f, -3.6f),
                                      DistanceToSegment(dx, dy, -5.0f, -3.6f, 5.0f, -3.6f))),
                        _ => 99f
                    };

                    if (dist < 1.55f)
                    {
                        float blend = Mathf.Clamp01(1.55f - dist);
                        Color fg = glyphColor;
                        baseCol = Color.Lerp(baseCol, new Color(fg.r, fg.g, fg.b, 1f), blend);
                    }

                    tex.SetPixel(x, y, baseCol);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildGripSprite()
        {
            var tex = new Texture2D(12, 18, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var clear = new Color32[12 * 18];
            tex.SetPixels32(clear);
            var c = new Color32(235, 250, 255, 255);
            int[] xs = { 2, 7 };
            int[] ys = { 2, 7, 12 };
            foreach (int x0 in xs)
            {
                foreach (int y0 in ys)
                {
                    for (int dx = 0; dx < 3; dx++)
                        for (int dy = 0; dy < 3; dy++)
                            tex.SetPixel(x0 + dx, y0 + dy, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 12, 18), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildLockSprite(bool locked)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var clear = new Color32[16 * 16];
            tex.SetPixels32(clear);
            var fg = new Color32(255, 255, 255, 255);
            var hole = new Color32(20, 28, 36, 220);

            // 锁体矩形 x=3..12, y=2..8
            for (int x = 3; x <= 12; x++)
                for (int y = 2; y <= 8; y++)
                    tex.SetPixel(x, y, fg);

            // 中央锁孔
            tex.SetPixel(7, 5, hole);
            tex.SetPixel(8, 5, hole);
            tex.SetPixel(7, 4, hole);
            tex.SetPixel(8, 4, hole);
            tex.SetPixel(7, 3, hole);

            if (locked)
            {
                // 闭合锁梁: x=5..10 y=13..14，左柱 x=4..5 y=9..13，右柱 x=10..11 y=9..13
                for (int x = 5; x <= 10; x++) { tex.SetPixel(x, 13, fg); tex.SetPixel(x, 14, fg); }
                for (int y = 9; y <= 13; y++) { tex.SetPixel(4, y, fg); tex.SetPixel(5, y, fg); tex.SetPixel(10, y, fg); tex.SetPixel(11, y, fg); }
            }
            else
            {
                // 打开锁梁：左柱固定在 x=4..5，顶梁偏高至 y=14..15，右柱悬空
                for (int x = 5; x <= 10; x++) { tex.SetPixel(x, 14, fg); tex.SetPixel(x, 15, fg); }
                for (int y = 9; y <= 14; y++) { tex.SetPixel(4, y, fg); tex.SetPixel(5, y, fg); }
                for (int y = 12; y <= 14; y++) { tex.SetPixel(10, y, fg); tex.SetPixel(11, y, fg); }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildCloseCrossSprite()
        {
            var tex = new Texture2D(14, 14, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixels32(new Color32[14 * 14]);
            var fg = new Color32(255, 255, 255, 255);
            for (int i = 3; i <= 10; i++)
            {
                tex.SetPixel(i, i, fg);
                tex.SetPixel(i, 13 - i, fg);
                if (i < 10)
                {
                    tex.SetPixel(i + 1, i, fg);
                    tex.SetPixel(i + 1, 13 - i, fg);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 14, 14), new Vector2(0.5f, 0.5f), 100f);
        }

        private void CreateUI()
        {
            var canvasObj = new GameObject("GamepadContextPromptCanvas");
            canvasObj.transform.SetParent(transform);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 31999;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _barContainer = new GameObject("PromptBar");
            _barContainer.transform.SetParent(canvasObj.transform, false);

            _barRect = _barContainer.AddComponent<RectTransform>();
            _barRect.anchorMin = Vector2.zero;
            _barRect.anchorMax = Vector2.zero;
            _barRect.pivot = new Vector2(0.5f, 0.5f);
            _barRect.anchoredPosition = new Vector2(960f, 44f);
            _barRect.sizeDelta = new Vector2(680f, 52f);

            var bgImg = _barContainer.AddComponent<Image>();
            if (_spHudBezel != null)
            {
                bgImg.sprite = _spHudBezel;
                bgImg.type = Image.Type.Sliced;
                bgImg.pixelsPerUnitMultiplier = 2.0f;
                bgImg.color = new Color(0.96f, 0.99f, 1.0f, 0.96f);
            }
            else
            {
                bgImg.color = new Color(0.075f, 0.095f, 0.135f, 0.94f);
                var outline = _barContainer.AddComponent<Outline>();
                outline.effectColor = new Color(0.32f, 0.66f, 0.65f, 0.92f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            bgImg.raycastTarget = false;

            _canvasGroup = _barContainer.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            var csf = _barContainer.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var barHlg = _barContainer.AddComponent<HorizontalLayoutGroup>();
            barHlg.padding = new RectOffset(18, 16, 10, 10);
            barHlg.spacing = 14f;
            barHlg.childAlignment = TextAnchor.MiddleCenter;
            barHlg.childForceExpandWidth = false;
            barHlg.childForceExpandHeight = false;
            barHlg.childControlWidth = true;
            barHlg.childControlHeight = true;

            _chipsContainer = _barContainer;

            // 左侧可拖动滑块 + 状态灯珠 + 位置锁定切换钮 (Grab Grip + Telemetry LED + Lock Toggle)
            var gripObj = new GameObject("DragGrip");
            gripObj.transform.SetParent(_barContainer.transform, false);
            _gripRect = gripObj.AddComponent<RectTransform>();
            _gripRect.sizeDelta = new Vector2(28f, 28f);
            var gripLe = gripObj.AddComponent<LayoutElement>();
            gripLe.minWidth = 28f;
            gripLe.preferredWidth = 28f;
            gripLe.minHeight = 28f;
            gripLe.preferredHeight = 28f;
            gripLe.flexibleWidth = 0f;
            var gripHlg = gripObj.AddComponent<HorizontalLayoutGroup>();
            gripHlg.spacing = 4f;
            gripHlg.childAlignment = TextAnchor.MiddleCenter;
            gripHlg.childControlWidth = false;
            gripHlg.childControlHeight = false;

            var gripIconGo = new GameObject("GripDots");
            gripIconGo.transform.SetParent(gripObj.transform, false);
            var gripIconRt = gripIconGo.AddComponent<RectTransform>();
            gripIconRt.sizeDelta = new Vector2(12f, 18f);
            _gripImg = gripIconGo.AddComponent<Image>();
            _gripImg.sprite = _spGrip;
            _gripImg.preserveAspect = true;
            _gripImg.color = new Color(0.55f, 0.78f, 0.84f, 0.88f);
            _gripImg.raycastTarget = false;

            var ledObj = new GameObject("TelemetryLed");
            ledObj.transform.SetParent(gripObj.transform, false);
            var ledRt = ledObj.AddComponent<RectTransform>();
            ledRt.sizeDelta = new Vector2(7f, 7f);
            _ledDot = ledObj.AddComponent<Image>();
            _ledDot.color = new Color(0.35f, 0.95f, 0.70f, 1f);
            _ledDot.raycastTarget = false;

            _lockBtnObj = new GameObject("LockButton");
            _lockBtnObj.transform.SetParent(_barContainer.transform, false);
            _lockRect = _lockBtnObj.AddComponent<RectTransform>();
            _lockRect.sizeDelta = new Vector2(22f, 24f);
            var lockLe = _lockBtnObj.AddComponent<LayoutElement>();
            lockLe.minWidth = 22f;
            lockLe.preferredWidth = 22f;
            lockLe.minHeight = 24f;
            lockLe.preferredHeight = 24f;
            lockLe.flexibleWidth = 0f;
            _lockImg = _lockBtnObj.AddComponent<Image>();
            _lockImg.sprite = GamepadSettings.Instance.PromptBarLocked ? _spLockClosed : _spLockOpen;
            _lockImg.preserveAspect = true;
            _lockImg.color = new Color(0.45f, 0.90f, 0.78f, 0.88f);
            _lockImg.raycastTarget = false;

            // 右侧快捷隐藏按钮 (像素 ×)
            _hideBtnObj = new GameObject("HideButton");
            _hideBtnObj.transform.SetParent(_barContainer.transform, false);
            _hideRect = _hideBtnObj.AddComponent<RectTransform>();
            _hideRect.sizeDelta = new Vector2(22f, 24f);
            var hideLe = _hideBtnObj.AddComponent<LayoutElement>();
            hideLe.minWidth = 22f;
            hideLe.preferredWidth = 22f;
            hideLe.minHeight = 24f;
            hideLe.preferredHeight = 24f;
            hideLe.flexibleWidth = 0f;
            _hideImg = _hideBtnObj.AddComponent<Image>();
            _hideImg.sprite = _spCloseCross;
            _hideImg.preserveAspect = true;
            _hideImg.color = new Color(0.62f, 0.70f, 0.78f, 0.75f);
            _hideImg.raycastTarget = false;

            // 赛博朋克 CRT 信息提示条 (Google Flow toast_bezel + 状态图标 + 防顶栏重叠动态避让)
            _toastObj = new GameObject("PromptToast");
            _toastObj.transform.SetParent(canvasObj.transform, false);
            _toastRect = _toastObj.AddComponent<RectTransform>();
            _toastRect.anchorMin = new Vector2(0.5f, 1.0f);
            _toastRect.anchorMax = new Vector2(0.5f, 1.0f);
            _toastRect.pivot = new Vector2(0.5f, 1.0f);
            _toastRect.anchoredPosition = new Vector2(0f, -18f);
            _toastRect.sizeDelta = new Vector2(540f, 44f);
            _toastBgImg = _toastObj.AddComponent<Image>();
            if (_spToastBezel != null)
            {
                _toastBgImg.sprite = _spToastBezel;
                _toastBgImg.type = Image.Type.Sliced;
                _toastBgImg.pixelsPerUnitMultiplier = 2.0f;
                _toastBgImg.color = new Color(0.95f, 0.99f, 1.0f, 0.97f);
            }
            else
            {
                _toastBgImg.color = new Color(0.06f, 0.09f, 0.13f, 0.92f);
                var toastOut = _toastObj.AddComponent<Outline>();
                toastOut.effectColor = new Color(0.32f, 0.75f, 0.72f, 0.85f);
                toastOut.effectDistance = new Vector2(1.5f, -1.5f);
            }
            _toastBgImg.raycastTarget = false;
            _toastCg = _toastObj.AddComponent<CanvasGroup>();
            _toastCg.alpha = 0f;
            _toastCg.blocksRaycasts = false;
            _toastCg.interactable = false;

            var toastHlg = _toastObj.AddComponent<HorizontalLayoutGroup>();
            toastHlg.padding = new RectOffset(18, 20, 8, 8);
            toastHlg.spacing = 10f;
            toastHlg.childAlignment = TextAnchor.MiddleCenter;
            toastHlg.childForceExpandWidth = false;
            toastHlg.childForceExpandHeight = false;
            toastHlg.childControlWidth = true;
            toastHlg.childControlHeight = true;

            var toastIconGo = new GameObject("Badge");
            toastIconGo.transform.SetParent(_toastObj.transform, false);
            var tiRt = toastIconGo.AddComponent<RectTransform>();
            tiRt.sizeDelta = new Vector2(24f, 24f);
            var tiLe = toastIconGo.AddComponent<LayoutElement>();
            tiLe.minWidth = 24f;
            tiLe.preferredWidth = 24f;
            tiLe.minHeight = 24f;
            tiLe.preferredHeight = 24f;
            _toastIconImg = toastIconGo.AddComponent<Image>();
            _toastIconImg.sprite = _spToastInfo;
            _toastIconImg.preserveAspect = true;
            _toastIconImg.raycastTarget = false;
            toastIconGo.SetActive(_spToastInfo != null);

            var toastTxtGo = new GameObject("Text");
            toastTxtGo.transform.SetParent(_toastObj.transform, false);
            var ttLe = toastTxtGo.AddComponent<LayoutElement>();
            ttLe.preferredHeight = 26f;
            ttLe.flexibleWidth = 1f;
            _toastTextLayout = ttLe;
            _toastText = toastTxtGo.AddComponent<TextMeshProUGUI>();
            _toastText.font = SharedAssetLoader.GetChineseFont();
            _toastText.fontSize = 15.5f;
            _toastText.color = new Color(0.86f, 0.98f, 0.95f, 1f);
            _toastText.alignment = TextAlignmentOptions.MidlineLeft;
            _toastText.enableWordWrapping = false;
            _toastText.overflowMode = TextOverflowModes.Overflow;
            _toastText.raycastTarget = false;
            _toastObj.SetActive(false);

            _barContainer.SetActive(false);
        }

        private float ComputeNonOverlappingToastY()
        {
            if (IsActuallyVisible && _barRect != null && _canvas != null)
            {
                var canvasRt = _canvas.transform as RectTransform;
                float ch = canvasRt != null ? Mathf.Max(200f, canvasRt.rect.height) : 1080f;
                // 若浮动引导栏停靠/拖动至画面顶部（上半部 20% 内），将提示条下移避开，绝不重叠遮挡
                if (_barRect.anchoredPosition.y > ch * 0.78f)
                {
                    float barBottomFromTop = ch - (_barRect.anchoredPosition.y - (_barRect.rect.height * EffectiveScale * 0.5f));
                    return -(barBottomFromTop + 14f);
                }
            }
            return -18f;
        }

        public void ShowToast(string message, float duration = 1.8f, bool isWarning = false)
        {
            if (_toastObj == null || _toastText == null || _toastCg == null || _toastRect == null) return;
            EnsureFontsUpToDate();
            _toastText.text = message;
            _toastText.color = isWarning
                ? new Color(1.00f, 0.88f, 0.58f, 1f)
                : new Color(0.86f, 0.98f, 0.95f, 1f);

            if (_toastBgImg != null)
            {
                _toastBgImg.color = isWarning
                    ? new Color(1.00f, 0.82f, 0.62f, 0.98f)
                    : new Color(0.95f, 0.99f, 1.00f, 0.97f);
            }

            if (_toastIconImg != null)
            {
                Sprite? badge = isWarning ? (_spToastWarn ?? _spToastInfo) : _spToastInfo;
                _toastIconImg.sprite = badge;
                _toastIconImg.gameObject.SetActive(badge != null);
            }

            bool multiLine = message.IndexOf('\n') >= 0;
            if (_toastTextLayout != null)
            {
                _toastTextLayout.preferredHeight = multiLine ? 48f : 26f;
            }
            float textW = _toastText.GetPreferredValues(message).x;
            float iconPad = (_toastIconImg != null && _toastIconImg.gameObject.activeSelf) ? 36f : 0f;
            float w = Mathf.Clamp(textW + iconPad + 56f, 240f, 1360f);
            float h = multiLine ? 68f : 44f;
            _toastRect.sizeDelta = new Vector2(w, h);
            _toastRect.anchoredPosition = new Vector2(0f, ComputeNonOverlappingToastY());
            _toastRemaining = duration;
            _toastPopScale = 0.92f;
            _toastRect.localScale = new Vector3(_toastPopScale, _toastPopScale, 1f);
            _toastObj.SetActive(true);
            _toastCg.alpha = 1f;
        }

        public void SetPreviewOverride(bool showBar, float opacity, float scale, PromptBarDockPreset dock, bool locked)
        {
            _hasPreviewOverride = true;
            _previewVisible = showBar;
            _previewOpacity = Mathf.Clamp(opacity, 0.20f, 1.00f);
            _previewScale = Mathf.Clamp(scale, 0.75f, 1.25f);
            _previewDock = dock;
            _previewLocked = locked;
            SyncActiveState();
        }

        public void ClearPreviewOverride()
        {
            if (!_hasPreviewOverride) return;
            _hasPreviewOverride = false;
            SyncActiveState();
        }

        private void SyncActiveState()
        {
            if (_barContainer == null || _canvasGroup == null) return;
            bool shouldShow = (_modeVisible || _hasPreviewOverride) && EffectiveShowBar;
            if (shouldShow)
            {
                if (_activeChips.Count == 0)
                {
                    UpdatePrompt(PromptContext.OptionsMenu, forceRebuild: true);
                }
                if (!_barContainer.activeSelf)
                {
                    _barContainer.SetActive(true);
                    _canvasGroup.alpha = _hasPreviewOverride ? EffectiveOpacity : 0f;
                    _popScale = 0.94f;
                    SnapToTargetPositionImmediate();
                }
            }
            else
            {
                _isDraggingBar = false;
                _canvasGroup.alpha = 0f;
                _barContainer.SetActive(false);
            }
        }

        public void SetVisible(bool visible)
        {
            _modeVisible = visible;
            SyncActiveState();
        }

        public void SyncSettingsChanged(bool snapPositionImmediately = false)
        {
            SyncActiveState();
            if (snapPositionImmediately)
            {
                SnapToTargetPositionImmediate();
            }
            RefreshImmediate();
        }

        public bool IsPointerOverDragGrip(Vector2 screenPos)
        {
            if (!IsActuallyVisible || _gripRect == null) return false;
            Camera? cam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_gripRect, screenPos, cam);
        }

        public bool IsPointerOverLockButton(Vector2 screenPos)
        {
            if (!IsActuallyVisible || _lockRect == null) return false;
            Camera? cam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_lockRect, screenPos, cam);
        }

        public bool IsPointerOverHideButton(Vector2 screenPos)
        {
            if (!IsActuallyVisible || _hideRect == null) return false;
            Camera? cam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_hideRect, screenPos, cam);
        }

        public bool IsPointerOverBarBody(Vector2 screenPos)
        {
            if (!IsActuallyVisible || _barRect == null) return false;
            Camera? cam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_barRect, screenPos, cam);
        }

        public void ToggleLock()
        {
            bool nextLocked = !GamepadSettings.Instance.PromptBarLocked;
            GamepadSettings.Instance.PromptBarLocked = nextLocked;
            _hasPreviewOverride = false;
            GamepadSettings.Save();
            DeepSpaceGamepadAccess.Adapter.KeyBindGamepadPatch.SyncPromptBarControlsToOpenOptions();
            _lockFlashTimer = 0.35f;
            if (nextLocked && _isDraggingBar)
            {
                _isDraggingBar = false;
            }
            ShowToast(nextLocked
                ? (ModEntry.IsChinese ? "引导栏位置已锁定（点左锁图标或到设置解锁）" : "Prompt Bar Locked")
                : (ModEntry.IsChinese ? "引导栏已解锁：按住引导栏左侧拖手或空白处可自由移动" : "Prompt Bar Unlocked: drag grip to move"),
                2.0f);
            RefreshImmediate();
        }

        public bool BeginDrag(Vector2 screenPos)
        {
            if (!IsActuallyVisible || _barRect == null || _canvas == null) return false;
            if (EffectiveLocked)
            {
                _lockFlashTimer = 0.65f;
                ShowToast(ModEntry.IsChinese ? "位置已锁定：请先点击锁图标或到设置中解锁" : "Locked: click lock icon or unlock in Options", 1.8f);
                return false;
            }
            if (!ScreenToCanvasPoint(screenPos, out Vector2 canvasPt)) return false;
            _isDraggingBar = true;
            _dragOffsetScreen = _barRect.anchoredPosition - canvasPt;
            return true;
        }

        public void UpdateDrag(Vector2 screenPos)
        {
            if (!_isDraggingBar || _barRect == null || _canvas == null) return;
            if (!ScreenToCanvasPoint(screenPos, out Vector2 canvasPt)) return;

            var canvasRt = _canvas.transform as RectTransform;
            float cw = canvasRt != null ? Mathf.Max(320f, canvasRt.rect.width) : 1920f;
            float ch = canvasRt != null ? Mathf.Max(200f, canvasRt.rect.height) : 1080f;
            Vector2 desired = ClampToSafeCanvas(canvasPt + _dragOffsetScreen, cw, ch);
            _barRect.anchoredPosition = desired;

            GamepadSettings.Instance.PromptBarPosition = PromptBarDockPreset.Custom;
            GamepadSettings.Instance.PromptBarCustomX = Mathf.Clamp(desired.x / cw, 0.05f, 0.95f);
            GamepadSettings.Instance.PromptBarCustomY = Mathf.Clamp(desired.y / ch, 0.02f, 0.98f);
            _hasPreviewOverride = false;
        }

        public void EndDrag()
        {
            if (!_isDraggingBar) return;
            _isDraggingBar = false;
            GamepadSettings.Save();
            DeepSpaceGamepadAccess.Adapter.KeyBindGamepadPatch.SyncPromptBarControlsToOpenOptions();
        }

        private bool ScreenToCanvasPoint(Vector2 screenPos, out Vector2 canvasPos)
        {
            canvasPos = Vector2.zero;
            if (_canvas == null) return false;
            var canvasRt = _canvas.transform as RectTransform;
            if (canvasRt == null) return false;
            Camera? cam = (_canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPos, cam, out Vector2 local))
            {
                // canvas pivot is (0.5, 0.5), bar anchor is bottom-left (0, 0)
                canvasPos = local + new Vector2(canvasRt.rect.width * 0.5f, canvasRt.rect.height * 0.5f);
                return true;
            }
            return false;
        }

        private Vector2 ClampToSafeCanvas(Vector2 desiredCenter, float cw, float ch)
        {
            float scale = EffectiveScale;
            float barW = _barRect != null ? Mathf.Max(140f, _barRect.rect.width) * scale : 520f;
            float barH = _barRect != null ? Mathf.Max(32f, _barRect.rect.height) * scale : 50f;
            float minX = Mathf.Min(cw * 0.5f, barW * 0.5f + 12f);
            float maxX = Mathf.Max(cw * 0.5f, cw - barW * 0.5f - 12f);
            float minY = Mathf.Min(ch * 0.5f, barH * 0.5f + 6f);
            float maxY = Mathf.Max(ch * 0.5f, ch - barH * 0.5f - 6f);
            return new Vector2(Mathf.Clamp(desiredCenter.x, minX, maxX), Mathf.Clamp(desiredCenter.y, minY, maxY));
        }

        private Vector2 ComputeTargetCanvasPosition()
        {
            var canvasRt = _canvas != null ? (_canvas.transform as RectTransform) : null;
            float cw = canvasRt != null ? Mathf.Max(320f, canvasRt.rect.width) : 1920f;
            float ch = canvasRt != null ? Mathf.Max(200f, canvasRt.rect.height) : 1080f;

            float scale = EffectiveScale;
            float barW = _barRect != null ? Mathf.Max(140f, _barRect.rect.width) * scale : 520f;
            float barH = _barRect != null ? Mathf.Max(32f, _barRect.rect.height) * scale : 50f;

            Vector2 desired = EffectiveDock switch
            {
                PromptBarDockPreset.TopCenter => new Vector2(cw * 0.5f, ch - barH * 0.5f - 10f),
                PromptBarDockPreset.TopLeft => new Vector2(barW * 0.5f + 16f, ch - barH * 0.5f - 10f),
                PromptBarDockPreset.TopRight => new Vector2(cw - barW * 0.5f - 16f, ch - barH * 0.5f - 10f),
                PromptBarDockPreset.BottomLeft => new Vector2(barW * 0.5f + 16f, barH * 0.5f + 8f),
                PromptBarDockPreset.BottomRight => new Vector2(cw - barW * 0.5f - 16f, barH * 0.5f + 8f),
                PromptBarDockPreset.Custom => new Vector2(cw * GamepadSettings.Instance.PromptBarCustomX, ch * GamepadSettings.Instance.PromptBarCustomY),
                _ => new Vector2(cw * 0.5f, barH * 0.5f + 8f)
            };

            return ClampToSafeCanvas(desired, cw, ch);
        }

        private void SnapToTargetPositionImmediate()
        {
            if (_barRect == null) return;
            _barRect.anchoredPosition = ComputeTargetCanvasPosition();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_toastObj != null && _toastObj.activeSelf && _toastCg != null)
            {
                if (_toastRect != null)
                {
                    _toastPopScale = Mathf.MoveTowards(_toastPopScale, 1.0f, dt * 1.8f);
                    _toastRect.localScale = new Vector3(_toastPopScale, _toastPopScale, 1f);
                    float targetToastY = ComputeNonOverlappingToastY();
                    float curY = _toastRect.anchoredPosition.y;
                    if (Mathf.Abs(curY - targetToastY) > 0.5f)
                    {
                        _toastRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(curY, targetToastY, Mathf.Clamp01(dt * 14f)));
                    }
                }
                _toastRemaining -= dt;
                if (_toastRemaining <= 0f)
                {
                    _toastCg.alpha = Mathf.MoveTowards(_toastCg.alpha, 0f, dt * 4f);
                    if (_toastCg.alpha <= 0.01f)
                    {
                        _toastObj.SetActive(false);
                    }
                }
            }

            if ((!_modeVisible && !_hasPreviewOverride) || !EffectiveShowBar || _barContainer == null || !_barContainer.activeSelf || _canvasGroup == null || _barRect == null)
            {
                return;
            }

            float targetAlpha = _isDraggingBar ? Mathf.Max(0.88f, EffectiveOpacity) : EffectiveOpacity;
            _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, targetAlpha, dt * 8f);

            _popScale = Mathf.MoveTowards(_popScale, 1.0f, dt * 1.8f);
            float scale = EffectiveScale * _popScale;
            _barRect.localScale = new Vector3(scale, scale, 1f);

            if (!_isDraggingBar)
            {
                Vector2 targetPos = ComputeTargetCanvasPosition();
                Vector2 curPos = _barRect.anchoredPosition;
                if ((curPos - targetPos).sqrMagnitude > 0.25f)
                {
                    _barRect.anchoredPosition = Vector2.Lerp(curPos, targetPos, Mathf.Clamp01(dt * 14f));
                }
            }

            if (_lockFlashTimer > 0f)
            {
                _lockFlashTimer = Mathf.Max(0f, _lockFlashTimer - dt);
            }

            bool locked = EffectiveLocked;
            if (_gripImg != null)
            {
                bool hoverGrip = !locked && (_isDraggingBar || IsPointerOverDragGrip(VirtualBaseInput.VirtualPosition));
                _gripImg.color = locked
                    ? new Color(0.42f, 0.48f, 0.54f, 0.45f)
                    : (hoverGrip ? new Color(0.55f, 0.98f, 0.95f, 1f) : new Color(0.50f, 0.74f, 0.80f, 0.85f));
            }
            if (_lockImg != null)
            {
                Sprite? wantLockSp = locked ? _spLockClosed : _spLockOpen;
                if (wantLockSp != null && _lockImg.sprite != wantLockSp) _lockImg.sprite = wantLockSp;
                bool hoverLock = IsPointerOverLockButton(VirtualBaseInput.VirtualPosition);
                if (_lockFlashTimer > 0f)
                {
                    float f = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 28f);
                    _lockImg.color = new Color(1.0f, 0.52f * f, 0.30f, 1.0f);
                }
                else if (hoverLock)
                {
                    _lockImg.color = locked ? new Color(1.00f, 0.84f, 0.35f, 1f) : new Color(0.48f, 1.00f, 0.90f, 1f);
                }
                else
                {
                    _lockImg.color = locked ? new Color(0.95f, 0.72f, 0.28f, 0.95f) : new Color(0.45f, 0.86f, 0.76f, 0.85f);
                }
            }
            if (_hideImg != null)
            {
                bool hoverHide = IsPointerOverHideButton(VirtualBaseInput.VirtualPosition);
                _hideImg.color = hoverHide ? new Color(1.00f, 0.48f, 0.48f, 1f) : new Color(0.62f, 0.70f, 0.78f, 0.75f);
            }

            if (_ledDot != null)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5.0f);
                Color baseCol = _isDraggingBar
                    ? new Color(0.45f, 0.96f, 0.96f)
                    : (locked
                        ? new Color(0.96f, 0.74f, 0.28f)
                        : (_lastState == DragState.LatchedDragging
                            ? new Color(0.98f, 0.65f, 0.25f)
                            : (_lastState == DragState.HoveringItem ? new Color(0.95f, 0.88f, 0.30f) : new Color(0.35f, 0.95f, 0.70f))));
                _ledDot.color = new Color(baseCol.r, baseCol.g, baseCol.b, pulse);
            }
        }

        private void ClearChips()
        {
            foreach (var chip in _activeChips)
            {
                if (chip != null) Destroy(chip);
            }
            _activeChips.Clear();
        }

        private void AddPromptChip(string buttonKey, string actionLabel, Color? labelColor = null)
        {
            if (_chipsContainer == null) return;

            var chip = new GameObject($"Chip_{buttonKey}");
            chip.transform.SetParent(_chipsContainer.transform, false);

            var chipHlg = chip.AddComponent<HorizontalLayoutGroup>();
            chipHlg.childAlignment = TextAnchor.MiddleCenter;
            chipHlg.spacing = 6f;
            chipHlg.childForceExpandWidth = false;
            chipHlg.childForceExpandHeight = false;
            chipHlg.childControlWidth = true;
            chipHlg.childControlHeight = true;

            float iconWidth = 0f;
            if (_buttonSprites.TryGetValue(buttonKey, out var btnSp) && btnSp != null)
            {
                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(chip.transform, false);
                var iconRt = iconGo.AddComponent<RectTransform>();
                iconRt.sizeDelta = new Vector2(24f, 24f);
                var iconLe = iconGo.AddComponent<LayoutElement>();
                iconLe.minWidth = 24f;
                iconLe.preferredWidth = 24f;
                iconLe.minHeight = 24f;
                iconLe.preferredHeight = 24f;
                iconLe.flexibleWidth = 0f;
                iconLe.flexibleHeight = 0f;

                var iconImg = iconGo.AddComponent<Image>();
                iconImg.sprite = btnSp;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconWidth = 24f;
            }
            else
            {
                string displayTag = FormatChipBadgeText(buttonKey, out Color badgeColor);
                var tagGo = new GameObject("Tag");
                tagGo.transform.SetParent(chip.transform, false);
                var tagTmp = tagGo.AddComponent<TextMeshProUGUI>();
                tagTmp.font = SharedAssetLoader.GetChineseFont();
                tagTmp.fontSize = 15f;
                tagTmp.fontStyle = FontStyles.Bold;
                tagTmp.enableWordWrapping = false;
                tagTmp.overflowMode = TextOverflowModes.Overflow;
                tagTmp.color = badgeColor;
                tagTmp.text = displayTag;
                tagTmp.raycastTarget = false;

                float tw = Mathf.Ceil(tagTmp.GetPreferredValues(tagTmp.text).x) + 4f;
                var tagLe = tagGo.AddComponent<LayoutElement>();
                tagLe.minWidth = tw;
                tagLe.preferredWidth = tw;
                tagLe.preferredHeight = 24f;
                tagLe.flexibleWidth = 0f;
                iconWidth = tw;
            }

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(chip.transform, false);
            var labelTmp = labelGo.AddComponent<TextMeshProUGUI>();
            labelTmp.font = SharedAssetLoader.GetChineseFont();
            labelTmp.fontSize = 15f;
            labelTmp.fontStyle = FontStyles.Normal;
            labelTmp.enableWordWrapping = false;
            labelTmp.overflowMode = TextOverflowModes.Overflow;
            labelTmp.color = labelColor ?? new Color(0.91f, 0.94f, 0.97f, 1.0f);
            labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
            labelTmp.text = actionLabel;
            labelTmp.raycastTarget = false;

            float lw = Mathf.Ceil(labelTmp.GetPreferredValues(actionLabel).x) + 4f;
            var labelLe = labelGo.AddComponent<LayoutElement>();
            labelLe.minWidth = lw;
            labelLe.preferredWidth = lw;
            labelLe.preferredHeight = 26f;
            labelLe.flexibleWidth = 0f;

            var chipLe = chip.AddComponent<LayoutElement>();
            chipLe.minWidth = iconWidth + 6f + lw;
            chipLe.preferredWidth = iconWidth + 6f + lw;
            chipLe.minHeight = 28f;
            chipLe.preferredHeight = 28f;
            chipLe.flexibleWidth = 0f;

            _activeChips.Add(chip);
        }

        private static string FormatChipBadgeText(string buttonKey, out Color badgeColor)
        {
            switch (buttonKey)
            {
                case "ps_cross":
                    badgeColor = new Color(0.45f, 0.74f, 1.00f, 1.0f);
                    return "[×]";
                case "ps_circle":
                    badgeColor = new Color(1.00f, 0.45f, 0.50f, 1.0f);
                    return "[○]";
                case "ps_square":
                    badgeColor = new Color(0.92f, 0.56f, 0.98f, 1.0f);
                    return "[□]";
                case "ps_triangle":
                    badgeColor = new Color(0.38f, 0.94f, 0.70f, 1.0f);
                    return "[△]";
                case "ps_l1":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[L1]";
                case "ps_r1":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[R1]";
                case "ps_l2r2":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[L2/R2]";
                case "ps_l3":
                    badgeColor = new Color(0.45f, 0.86f, 0.85f, 1.0f);
                    return "[L3]";
                case "ps_r3":
                    badgeColor = new Color(0.95f, 0.80f, 0.35f, 1.0f);
                    return "[R3]";
                case "ns_lb":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[L]";
                case "ns_rb":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[R]";
                case "ns_zlzr":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[ZL/ZR]";
                case "ps_share":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[Share]";
                case "ps_options":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[Options]";
                case "ns_minus":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[-]";
                case "ns_plus":
                    badgeColor = new Color(0.75f, 0.85f, 0.95f, 1.0f);
                    return "[+]";
                default:
                    badgeColor = new Color(0.369f, 0.686f, 0.671f, 1.0f);
                    return $"[{buttonKey.ToUpper()}]";
            }
        }

        public void RefreshImmediate()
        {
            UpdatePrompt(_lastContext, _lastState, _lastBatchCount, _lastHoveringBatch, _lastCanBoxSelect, _lastHasScrollable, forceRebuild: true);
        }

        public void UpdatePrompt(
            PromptContext context,
            DragState state = DragState.Idle,
            int batchSelectCount = 0,
            bool isHoveringSelected = false,
            bool canBoxSelect = false,
            bool hasScrollable = false,
            bool forceRebuild = false)
        {
            if (_chipsContainer == null) return;
            EnsureFontsUpToDate();
            var settings = GamepadSettings.Instance;
            var style = settings.KeymarkStyle;
            var dragMode = settings.DragMode;
            var shopMode = settings.DPadShopMode;
            bool locked = EffectiveLocked;
            bool zh = ModEntry.IsChinese;
            if (!forceRebuild && _activeChips.Count > 0 && context == _lastContext && state == _lastState &&
                style == _lastStyle && dragMode == _lastDragMode && shopMode == _lastShopMode &&
                zh == _lastIsChinese && batchSelectCount == _lastBatchCount &&
                isHoveringSelected == _lastHoveringBatch && canBoxSelect == _lastCanBoxSelect &&
                hasScrollable == _lastHasScrollable && locked == _lastLocked &&
                settings.ActionGrabPlace == _lastGrabKey && settings.ActionCancelBack == _lastCancelKey &&
                settings.ActionRotateCW == _lastRotateKey && settings.ActionFlip == _lastFlipKey)
            {
                return;
            }

            // 鼠标/摇杆高速扫过密集物品格时，ShopFloor <-> HoveringItem 或 canBoxSelect 频繁瞬切做 90ms 防抖合并，杜绝逐帧销毁/重建 TMPro 引起店内卡顿
            bool isHoverNoiseTransition = !forceRebuild && _activeChips.Count > 0 &&
                style == _lastStyle && dragMode == _lastDragMode && shopMode == _lastShopMode &&
                zh == _lastIsChinese && locked == _lastLocked &&
                settings.ActionGrabPlace == _lastGrabKey && settings.ActionCancelBack == _lastCancelKey &&
                settings.ActionRotateCW == _lastRotateKey && settings.ActionFlip == _lastFlipKey &&
                (context == PromptContext.ShopFloor || context == PromptContext.HoveringItem) &&
                (_lastContext == PromptContext.ShopFloor || _lastContext == PromptContext.HoveringItem);
            if (isHoverNoiseTransition && (Time.unscaledTime - _lastChipRebuildTime) < 0.09f)
            {
                _lastState = state;
                return;
            }
            _lastChipRebuildTime = Time.unscaledTime;
            _lastContext = context;
            _lastState = state;
            _lastStyle = style;
            _lastDragMode = dragMode;
            _lastShopMode = shopMode;
            _lastIsChinese = zh;
            _lastBatchCount = batchSelectCount;
            _lastHoveringBatch = isHoveringSelected;
            _lastCanBoxSelect = canBoxSelect;
            _lastHasScrollable = hasScrollable;
            _lastLocked = locked;
            _lastGrabKey = settings.ActionGrabPlace;
            _lastCancelKey = settings.ActionCancelBack;
            _lastRotateKey = settings.ActionRotateCW;
            _lastFlipKey = settings.ActionFlip;
            _popScale = 1.035f;

            ClearChips();

            bool isPs = ControlProfileMapper.IsPlayStationStyle(style);
            bool isNs = style == KeymarkStyle.NintendoSwitch;
            bool isTapLatch = dragMode == DragMode.TapToLatch;

            string aIcon = KeyBindGamepadPatch.GetActionChipIconKey(settings.ActionGrabPlace, style);
            string bIcon = KeyBindGamepadPatch.GetActionChipIconKey(settings.ActionCancelBack, style);
            string xIcon = KeyBindGamepadPatch.GetActionChipIconKey(settings.ActionRotateCW, style);
            string yIcon = KeyBindGamepadPatch.GetActionChipIconKey(settings.ActionFlip, style);
            string lbIcon = KeyBindGamepadPatch.GetActionChipIconKey(settings.ActionJumpPrev, style);
            string ltIcon = isPs ? "ps_l2r2" : (isNs ? "ns_zlzr" : "trigger_lt");
            string lsIcon = KeyBindGamepadPatch.GetActionChipIconKey(settings.ActionRadialWheel, style);
            string rsIcon = isPs ? "ps_r3" : "stick_r_press";
            string viewIcon = KeyBindGamepadPatch.GetActionChipIconKey(settings.ActionTogglePromptBar, style);
            string confirmShort = KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionGrabPlace, style);
            string lsTag = KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionRadialWheel, style);
            string rsTag = isPs ? "R3" : "RS";
            string lbTag = KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionJumpPrev, style);
            string rbTag = KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionJumpNext, style);
            string ltrtTag = isPs ? "L2/R2" : (isNs ? "ZL/ZR" : "LT/RT");
            string rtTag = isPs ? "R2" : (isNs ? "ZR" : "RT");
            string ltTag = isPs ? "L2" : (isNs ? "ZL" : "LT");

            switch (context)
            {
                case PromptContext.OptionsMenu:
                    AddPromptChip(aIcon, zh ? "切换/调整" : "Toggle / Edit", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(bIcon, zh ? "关闭设置" : "Close Options", new Color(0.95f, 0.45f, 0.45f));
                    AddPromptChip("dpad_up", zh ? "选区/调滑块" : "Nav / Slider", new Color(0.45f, 0.86f, 0.85f));
                    if (hasScrollable)
                    {
                        AddPromptChip(ltIcon, zh ? $"{ltrtTag} 翻页" : $"{ltrtTag} Page", new Color(0.82f, 0.88f, 0.94f));
                        AddPromptChip(rsIcon, zh ? "右摇杆滚动" : "R-Stick Scroll", new Color(0.95f, 0.80f, 0.35f));
                    }
                    else
                    {
                        AddPromptChip(rsIcon, zh ? $"{rsTag} 吸附控件" : $"{rsTag} Snap", new Color(0.95f, 0.80f, 0.35f));
                    }
                    AddPromptChip(viewIcon, zh ? "显隐引导" : "Toggle Bar", new Color(0.75f, 0.85f, 0.95f));
                    break;

                case PromptContext.MenuOrModal:
                    AddPromptChip(aIcon, zh ? "确认/点击" : "Confirm / Click", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(bIcon, zh ? "返回/关闭" : "Back / Close", new Color(0.95f, 0.45f, 0.45f));
                    AddPromptChip("dpad_up", zh ? "十字键导航" : "D-Pad Nav", new Color(0.45f, 0.86f, 0.85f));
                    if (hasScrollable)
                    {
                        AddPromptChip(ltIcon, zh ? $"{ltrtTag} 翻页" : $"{ltrtTag} Page", new Color(0.82f, 0.88f, 0.94f));
                        AddPromptChip(rsIcon, zh ? "右摇杆滚动" : "R-Stick Scroll", new Color(0.95f, 0.80f, 0.35f));
                    }
                    else
                    {
                        AddPromptChip(rsIcon, zh ? $"{rsTag} 吸附控件" : $"{rsTag} Snap", new Color(0.95f, 0.80f, 0.35f));
                    }
                    AddPromptChip(viewIcon, zh ? "显隐引导" : "Toggle Bar", new Color(0.75f, 0.85f, 0.95f));
                    break;

                case PromptContext.ModTerminal:
                    AddPromptChip(aIcon, zh ? "确认/点击" : "Confirm", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(bIcon, zh ? "关闭弹窗" : "Close", new Color(0.95f, 0.45f, 0.45f));
                    AddPromptChip(lbIcon, zh ? $"{lbTag}上页/{rbTag}下页" : $"{lbTag}/{rbTag} Tab", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip("dpad_up", zh ? "十字键步进" : "D-Pad Nav", new Color(0.45f, 0.86f, 0.85f));
                    AddPromptChip(ltIcon, zh ? $"{ltrtTag} 翻页" : $"{ltrtTag} Page", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(rsIcon, zh ? "右摇杆滚动" : "R-Stick Scroll", new Color(0.95f, 0.80f, 0.35f));
                    break;

                case PromptContext.SortOrContextMenu:
                    AddPromptChip(aIcon, zh ? "执行操作" : "Select Action", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(bIcon, zh ? "关闭菜单" : "Close Menu", new Color(0.95f, 0.45f, 0.45f));
                    AddPromptChip("dpad_up", zh ? "切换选项" : "Step Items", new Color(0.45f, 0.86f, 0.85f));
                    break;

                case PromptContext.MagnifierMode:
                    AddPromptChip(xIcon, zh ? "切换缩放倍率" : "Toggle Zoom", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(yIcon, zh ? "退出放大镜" : "Exit Magnifier", new Color(0.35f, 0.85f, 0.95f));
                    AddPromptChip(bIcon, zh ? "退出" : "Exit", new Color(0.95f, 0.45f, 0.45f));
                    AddPromptChip(aIcon, zh ? "点击检查" : "Inspect Click", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(lsIcon, zh ? $"{lsTag} 轮盘" : $"{lsTag} Wheel", new Color(0.45f, 0.86f, 0.85f));
                    break;

                case PromptContext.NegotiationTablet:
                    AddPromptChip(aIcon, zh ? "点击/确认" : "Select / Deal", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(lbIcon, zh ? $"{lbTag}/{rbTag}切报价" : $"{lbTag}/{rbTag} Offer", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(ltIcon, zh ? $"{ltrtTag}库页" : $"{ltrtTag} Page", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(xIcon, zh ? "盘问" : "Interrogate", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(yIcon, zh ? "砍价/议价" : "Bargain", new Color(0.35f, 0.85f, 0.95f));
                    AddPromptChip("dpad_up", zh ? "导航" : "Nav", new Color(0.45f, 0.86f, 0.85f));
                    AddPromptChip(bIcon, zh ? "合上平板" : "Close", new Color(0.95f, 0.45f, 0.45f));
                    break;

                case PromptContext.DialogueChoice:
                    AddPromptChip("dpad_up", zh ? "选择选项" : "Pick Choice", new Color(0.45f, 0.86f, 0.85f));
                    AddPromptChip(aIcon, zh ? "确认选择" : "Confirm Choice", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(bIcon, zh ? "返回" : "Back", new Color(0.95f, 0.45f, 0.45f));
                    break;

                case PromptContext.DialogueActive:
                    AddPromptChip(xIcon, zh ? "推进对话" : "Next Line", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(aIcon, zh ? "点击/交互" : "Click", new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(yIcon, zh ? "放大镜" : "Magnifier", new Color(0.35f, 0.85f, 0.95f));
                    AddPromptChip(lbIcon, zh ? $"{lbTag}存放/{rbTag}柜台" : $"{lbTag} Storage / {rbTag} Counter", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(lsIcon, zh ? $"{lsTag} 轮盘" : $"{lsTag} Wheel", new Color(0.45f, 0.86f, 0.85f));
                    break;

                case PromptContext.BatchDragging:
                    AddPromptChip(aIcon,
                        isTapLatch ? (zh ? $"批量放置 ({batchSelectCount}件)" : $"Drop Batch ({batchSelectCount})")
                                   : (zh ? $"松开批量放置 ({batchSelectCount}件)" : $"Release Drop ({batchSelectCount})"),
                        new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(lbIcon, zh ? $"{lbTag}存放/{rbTag}柜台" : $"{lbTag} Storage / {rbTag} Counter", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(rsIcon, zh ? "右摇杆微调" : "R-Stick Aim", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(bIcon, zh ? "取消批量" : "Cancel Batch", new Color(0.95f, 0.45f, 0.45f));
                    break;

                case PromptContext.SingleDragging:
                    AddPromptChip(aIcon,
                        isTapLatch ? (zh ? "点按放置" : "Tap Place") : (zh ? "松开放置" : "Release Place"),
                        new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(xIcon, zh ? "顺转90°" : "Rotate 90°", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(ltIcon, zh ? $"{ltrtTag} 旋转" : $"{ltrtTag} Rotate", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(yIcon, zh ? "翻转" : "Flip", new Color(0.35f, 0.85f, 0.95f));
                    AddPromptChip(lbIcon, zh ? $"{lbTag}存放/{rbTag}柜台" : $"{lbTag} Storage / {rbTag} Counter", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(bIcon, zh ? "取消弹回" : "Cancel", new Color(0.95f, 0.45f, 0.45f));
                    break;

                case PromptContext.BoxSelectionReady:
                    AddPromptChip(aIcon,
                        isHoveringSelected
                            ? (zh ? $"批量抓起 ({batchSelectCount}件)" : $"Grab Batch ({batchSelectCount})")
                            : (zh ? $"指到选中物抓起 ({batchSelectCount}件)" : $"Select Boxed ({batchSelectCount})"),
                        new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip("dpad_up", zh ? "十字键找选中物" : "D-Pad Next", new Color(0.45f, 0.86f, 0.85f));
                    AddPromptChip(lbIcon, zh ? $"{lbTag}存放/{rbTag}柜台" : $"{lbTag} Storage / {rbTag} Counter", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(bIcon, zh ? "取消框选" : "Clear Box", new Color(0.95f, 0.45f, 0.45f));
                    break;

                case PromptContext.HoveringItem:
                    AddPromptChip(aIcon,
                        isTapLatch ? (zh ? "点按/长按抓起" : "Tap / Hold Grab") : (zh ? "长按拖拽" : "Hold Drag"),
                        new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(ltIcon, zh ? $"{rtTag}+{confirmShort}送柜 / {ltTag}+{confirmShort}上架" : $"{rtTag}+{confirmShort} Counter / {ltTag}+{confirmShort} Shelf", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(xIcon, zh ? "双击检查" : "Inspect", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(yIcon, zh ? "放大镜" : "Magnifier", new Color(0.35f, 0.85f, 0.95f));
                    AddPromptChip(rsIcon, zh ? $"{rsTag} 整理" : $"{rsTag} Sort", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(lsIcon, zh ? $"{lsTag} 轮盘" : $"{lsTag} Wheel", new Color(0.45f, 0.86f, 0.85f));
                    break;

                case PromptContext.ShopFloor:
                default:
                    AddPromptChip(aIcon,
                        canBoxSelect ? (zh ? "点击/按住框选" : "Click / Box") : (zh ? "点击/交互" : "Click"),
                        new Color(0.35f, 0.92f, 0.55f));
                    AddPromptChip(bIcon, zh ? "返回/菜单" : "Back", new Color(0.95f, 0.45f, 0.45f));
                    if (shopMode == DPadShopMode.ShopShortcuts)
                    {
                        AddPromptChip("dpad_down", zh ? "↓叫客 长按↑开关 ←平板 →转移" : "↓Bell Hold↑Shop ←Tab →Move", new Color(0.45f, 0.86f, 0.85f));
                    }
                    else
                    {
                        AddPromptChip("dpad_up", zh ? "十字键跳转" : "D-Pad Nav", new Color(0.45f, 0.86f, 0.85f));
                    }
                    AddPromptChip(lbIcon, zh ? $"{lbTag}存放/{rbTag}柜台" : $"{lbTag} Storage / {rbTag} Counter", new Color(0.82f, 0.88f, 0.94f));
                    AddPromptChip(yIcon, zh ? "放大镜" : "Magnifier", new Color(0.35f, 0.85f, 0.95f));
                    AddPromptChip(rsIcon, zh ? $"{rsTag} 整理/吸附" : $"{rsTag} Sort/Snap", new Color(0.95f, 0.80f, 0.35f));
                    AddPromptChip(lsIcon, zh ? $"{lsTag} 轮盘" : $"{lsTag} Wheel", new Color(0.45f, 0.86f, 0.85f));
                    break;
            }

            if (_hideBtnObj != null)
            {
                _hideBtnObj.transform.SetAsLastSibling();
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_barRect ?? _barContainer!.GetComponent<RectTransform>());
        }
    }
}
