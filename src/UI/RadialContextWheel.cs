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
    public struct WheelSlice
    {
        public string Title;
        public string Subtitle;
        public string IconName;
        public Action Action;

        public WheelSlice(string title, string subtitle, string iconName, Action action)
        {
            Title = title;
            Subtitle = subtitle;
            IconName = iconName;
            Action = action;
        }
    }

    /// <summary>
    /// 8 向原生普适情景轮盘（UGUI + Flow 赛博朋克像素雷达中枢与专用图标 + 弹性动效）
    /// 100% 适配游戏原版全流程，零外部模组耦合，自动跟随游戏语言在中/英文间实时切换
    /// </summary>
    public class RadialContextWheel : MonoBehaviour
    {
        public static RadialContextWheel? Instance { get; private set; }
        public static Action? CenterCursorAction { get; set; }
        public static Action<StoreAnchor>? JumpToAnchorAction { get; set; }
        public static Action? ToggleMagnifyAction { get; set; }

        public bool IsOpen { get; private set; } = false;

        private Canvas? _canvas;
        private GameObject? _wheelRoot;
        private RectTransform? _wheelRootRt;
        private CanvasGroup? _wheelCg;
        private Image? _dimOverlay;

        private readonly Image[] _sectorImages = new Image[8];
        private readonly Image[] _sectorArrows = new Image[8];
        private readonly Image[] _sectorIcons = new Image[8];
        private readonly RectTransform[] _sectorRects = new RectTransform[8];
        private readonly TextMeshProUGUI[] _sectorTexts = new TextMeshProUGUI[8];
        private TextMeshProUGUI? _centerHintText;
        private RectTransform? _pointerMarkerRt;
        private Image? _pointerMarkerImg;
        private RectTransform? _hubDialRt;

        private int _selectedSector = -1;
        private readonly List<WheelSlice> _slices = new List<WheelSlice>();

        private Sprite? _spRingTrack;
        private Sprite? _spRadarArrow;
        private Sprite? _spArrowCardinal;
        private Sprite? _spArrowDiagonal;
        private Sprite? _spHubDial;
        private Sprite? _spCenterPlate;
        private Sprite? _spSectorBezel;
        private readonly Dictionary<string, Sprite> _iconSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        private float _openAnimProgress = 0f;
        private readonly float[] _sectorScaleCurr = new float[8];

        private void LoadAssets()
        {
            var trackTex = BuildCircleRingTexture(256, 122f, 125f, new Color(0.36f, 0.72f, 0.70f, 0.45f));
            _spRingTrack = Sprite.Create(trackTex, new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));

            try
            {
                const string modDir = "";
                _spHubDial = SharedAssetLoader.LoadSprite(modDir, "wheel_hub_dial.png");
                _spCenterPlate = SharedAssetLoader.LoadSprite(modDir, "wheel_hub_center_plate.png");
                _spArrowCardinal = SharedAssetLoader.LoadSprite(modDir, "wheel_arrow_cardinal.png");
                _spArrowDiagonal = SharedAssetLoader.LoadSprite(modDir, "wheel_arrow_diagonal.png");
                _spRadarArrow = _spArrowCardinal;
                _spSectorBezel = SharedAssetLoader.LoadSprite(modDir, "hud_bezel.png", new Vector4(36, 36, 36, 36));

                string[] icons =
                {
                    "wheel_icon_counter.png", "wheel_icon_magnifier.png",
                    "wheel_icon_tablet.png", "wheel_icon_cassette.png",
                    "wheel_icon_center.png", "wheel_icon_storage.png",
                    "wheel_icon_shelf.png", "wheel_icon_trashcan.png"
                };
                foreach (var fn in icons)
                {
                    var sp = SharedAssetLoader.LoadSprite(modDir, fn);
                    if (sp != null) _iconSprites[fn] = sp;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] RadialContextWheel asset load warning: {ex.Message}");
            }
        }

        private static Texture2D BuildCircleRingTexture(int size, float innerR, float outerR, Color col)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    if (d >= innerR && d <= outerR)
                    {
                        float mid = (innerR + outerR) * 0.5f;
                        float half = Math.Max(0.5f, (outerR - innerR) * 0.5f);
                        float edgeAlpha = 1f - Mathf.Clamp01(Mathf.Abs(d - mid) / half) * 0.45f;
                        tex.SetPixel(x, y, new Color(col.r, col.g, col.b, col.a * edgeAlpha));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildFilledDiamondTexture(int size, Color col)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            float c = size * 0.5f;
            float maxD = c - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float m = Mathf.Abs(x + 0.5f - c) + Mathf.Abs(y + 0.5f - c);
                    tex.SetPixel(x, y, m <= maxD ? col : Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadAssets();
            BuildDefaultSlices();
            CreateUI();
        }

        private void Start()
        {
            EnsureFontsUpToDate();
        }

        private void EnsureFontsUpToDate()
        {
            var cjk = SharedAssetLoader.GetChineseFont();
            if (cjk == null) return;

            if (_centerHintText != null && _centerHintText.font != cjk)
            {
                _centerHintText.font = cjk;
            }
            for (int i = 0; i < _sectorTexts.Length; i++)
            {
                if (_sectorTexts[i] != null && _sectorTexts[i].font != cjk)
                {
                    _sectorTexts[i].font = cjk;
                }
            }
        }

        private void BuildDefaultSlices()
        {
            _slices.Clear();
            bool zh = ModEntry.IsChinese;

            _slices.Add(new WheelSlice(
                zh ? "交易柜台" : "Counter",
                zh ? "跳至顾客交易台" : "Jump to Customer Counter",
                "wheel_icon_counter.png",
                () => JumpToAnchorAction?.Invoke(StoreAnchor.Counter)));

            _slices.Add(new WheelSlice(
                zh ? "放大镜" : "Magnifier",
                zh ? "开关精检放大镜" : "Toggle Magnifier",
                "wheel_icon_magnifier.png",
                () => ToggleMagnifyAction?.Invoke()));

            _slices.Add(new WheelSlice(
                zh ? "平板档案" : "Tablet",
                zh ? "跳至平板/文件区" : "Jump to Tablet / Docs",
                "wheel_icon_tablet.png",
                () => JumpToAnchorAction?.Invoke(StoreAnchor.Tablet)));

            _slices.Add(new WheelSlice(
                zh ? "卡带播机" : "Cassette",
                zh ? "跳至桌面磁带机" : "Jump to Cassette Deck",
                "wheel_icon_cassette.png",
                () => JumpToAnchorAction?.Invoke(StoreAnchor.Machines)));

            _slices.Add(new WheelSlice(
                zh ? "光标居中" : "Center",
                zh ? "重置至画面中心" : "Reset Cursor to Center",
                "wheel_icon_center.png",
                () => CenterCursorAction?.Invoke()));

            _slices.Add(new WheelSlice(
                zh ? "主存放区" : "Storage",
                zh ? "跳至底部红框网格" : "Jump to Main Storage",
                "wheel_icon_storage.png",
                () => JumpToAnchorAction?.Invoke(StoreAnchor.MainStorage)));

            _slices.Add(new WheelSlice(
                zh ? "展示货架" : "Shelf",
                zh ? "跳至展示柜/货架" : "Jump to Display Shelf",
                "wheel_icon_shelf.png",
                () => JumpToAnchorAction?.Invoke(StoreAnchor.Storage)));

            _slices.Add(new WheelSlice(
                zh ? "垃圾桶" : "Trashcan",
                zh ? "开关并跳至垃圾桶" : "Toggle & Jump to Trash",
                "wheel_icon_trashcan.png",
                () => JumpToAnchorAction?.Invoke(StoreAnchor.Trashcan)));
        }

        private static string GetIdleCenterText()
        {
            var settings = GamepadSettings.Instance;
            string confirm = $"[{DeepSpaceGamepadAccess.Adapter.KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionGrabPlace, settings.KeymarkStyle)}]";
            return ModEntry.IsChinese
                ? $"快捷轮盘\n<size=13><color=#A5BACF>推左摇杆选区\n{confirm} 跳转  [其余键] 取消</color></size>"
                : $"Quick Wheel\n<size=13><color=#A5BACF>Move L-Stick to aim\n{confirm} Go  [Other] Cancel</color></size>";
        }

        public int SelectedSector => _selectedSector;

        public void RefreshLocalizedLabels()
        {
            EnsureFontsUpToDate();
            BuildDefaultSlices();
            for (int i = 0; i < 8; i++)
            {
                if (i < _slices.Count)
                {
                    if (_sectorTexts[i] != null)
                    {
                        _sectorTexts[i].text = _slices[i].Title;
                    }
                    if (_sectorIcons[i] != null && _iconSprites.TryGetValue(_slices[i].IconName, out var sp))
                    {
                        _sectorIcons[i].sprite = sp;
                    }
                }
            }
            if (_centerHintText != null && _selectedSector < 0)
            {
                _centerHintText.text = GetIdleCenterText();
            }
        }

        private void CreateUI()
        {
            var canvasObj = new GameObject("GamepadRadialWheelCanvas");
            canvasObj.transform.SetParent(transform);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32005;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var cg = canvasObj.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var overlayObj = new GameObject("DimOverlay");
            overlayObj.transform.SetParent(canvasObj.transform, false);
            var oRt = overlayObj.AddComponent<RectTransform>();
            oRt.anchorMin = Vector2.zero;
            oRt.anchorMax = Vector2.one;
            oRt.sizeDelta = Vector2.zero;
            _dimOverlay = overlayObj.AddComponent<Image>();
            _dimOverlay.color = new Color(0.02f, 0.03f, 0.05f, 0.64f);
            _dimOverlay.raycastTarget = false;

            _wheelRoot = new GameObject("WheelRoot");
            _wheelRoot.transform.SetParent(canvasObj.transform, false);
            _wheelRootRt = _wheelRoot.AddComponent<RectTransform>();
            _wheelRootRt.anchorMin = new Vector2(0.5f, 0.5f);
            _wheelRootRt.anchorMax = new Vector2(0.5f, 0.5f);
            _wheelRootRt.anchoredPosition = Vector2.zero;
            _wheelRootRt.sizeDelta = new Vector2(720, 720);
            _wheelCg = _wheelRoot.AddComponent<CanvasGroup>();
            _wheelCg.alpha = 0f;

            // 1. 外圈等距连结光环
            var outerRingObj = new GameObject("OuterTrackRing", typeof(RectTransform));
            outerRingObj.transform.SetParent(_wheelRoot.transform, false);
            var outerRt = outerRingObj.GetComponent<RectTransform>();
            outerRt.sizeDelta = new Vector2(512, 512);
            var outerImg = outerRingObj.AddComponent<Image>();
            outerImg.sprite = _spRingTrack;
            outerImg.color = new Color(0.35f, 0.72f, 0.70f, 0.36f);
            outerImg.raycastTarget = false;

            // 2. 中心战术 CRT 雷达圆盘 (Google Flow 赛博朋克金属雷达表盘)
            var hubObj = new GameObject("CenterRadarHub", typeof(RectTransform));
            hubObj.transform.SetParent(_wheelRoot.transform, false);
            _hubDialRt = hubObj.GetComponent<RectTransform>();
            _hubDialRt.sizeDelta = new Vector2(246, 246);
            var hubImg = hubObj.AddComponent<Image>();
            if (_spHubDial != null)
            {
                hubImg.sprite = _spHubDial;
                hubImg.preserveAspect = true;
                hubImg.color = Color.white;
            }
            else
            {
                hubImg.color = new Color(0.065f, 0.088f, 0.130f, 0.96f);
            }
            hubImg.raycastTarget = false;

            // 中心信息圆形 CRT 内盘（替换直角矩形黑底，消除方形阴影框）
            var centerTextBg = new GameObject("CenterHintPlate", typeof(RectTransform));
            centerTextBg.transform.SetParent(_wheelRoot.transform, false);
            var plateRt = centerTextBg.GetComponent<RectTransform>();
            plateRt.sizeDelta = new Vector2(168, 168);
            var plateImg = centerTextBg.AddComponent<Image>();
            if (_spCenterPlate != null)
            {
                plateImg.sprite = _spCenterPlate;
                plateImg.preserveAspect = true;
                plateImg.color = new Color(1f, 1f, 1f, 0.92f);
            }
            else
            {
                plateImg.color = Color.clear;
            }
            plateImg.raycastTarget = false;

            var centerObj = new GameObject("CenterHint");
            centerObj.transform.SetParent(centerTextBg.transform, false);
            var centerRt = centerObj.AddComponent<RectTransform>();
            centerRt.anchorMin = Vector2.zero;
            centerRt.anchorMax = Vector2.one;
            centerRt.offsetMin = new Vector2(18, 22);
            centerRt.offsetMax = new Vector2(-18, -22);

            _centerHintText = centerObj.AddComponent<TextMeshProUGUI>();
            _centerHintText.font = SharedAssetLoader.GetChineseFont();
            _centerHintText.fontSize = 16.5f;
            _centerHintText.fontStyle = FontStyles.Normal;
            _centerHintText.alignment = TextAlignmentOptions.Center;
            _centerHintText.color = new Color(0.95f, 0.78f, 0.28f, 1f);
            _centerHintText.text = GetIdleCenterText();
            _centerHintText.raycastTarget = false;

            // 3. 围绕雷达环旋转的像素全息瞄准箭头（Flow 生成，随选区 45° 旋转指明方向）
            var ptrObj = new GameObject("PointerMarker", typeof(RectTransform));
            ptrObj.transform.SetParent(_wheelRoot.transform, false);
            _pointerMarkerRt = ptrObj.GetComponent<RectTransform>();
            _pointerMarkerRt.sizeDelta = new Vector2(36, 36);
            _pointerMarkerImg = ptrObj.AddComponent<Image>();
            _pointerMarkerImg.sprite = _spRadarArrow ?? _spRingTrack;
            _pointerMarkerImg.preserveAspect = true;
            _pointerMarkerImg.color = new Color(0.55f, 1.0f, 0.88f, 1f);
            _pointerMarkerImg.raycastTarget = false;
            ptrObj.SetActive(false);

            // 4. 生成 8 个含赛博朋克金属框、像素方向箭头与像素图标的扇区卡片
            float radius = 258f;
            var cjkFont = SharedAssetLoader.GetChineseFont();
            for (int i = 0; i < 8; i++)
            {
                _sectorScaleCurr[i] = 1f;
                float angleDeg = 90f - (i * 45f);
                float angleRad = angleDeg * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Cos(angleRad) * radius, Mathf.Sin(angleRad) * radius);

                var sectorObj = new GameObject($"Sector_{i}");
                sectorObj.transform.SetParent(_wheelRoot.transform, false);
                var sRt = sectorObj.AddComponent<RectTransform>();
                sRt.sizeDelta = new Vector2(218, 60);
                sRt.anchoredPosition = pos;
                _sectorRects[i] = sRt;

                var img = sectorObj.AddComponent<Image>();
                if (_spSectorBezel != null)
                {
                    img.sprite = _spSectorBezel;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 2.0f;
                    img.color = new Color(0.86f, 0.90f, 0.96f, 0.95f);
                }
                else
                {
                    img.color = new Color(0.085f, 0.110f, 0.165f, 0.96f);
                }
                img.raycastTarget = false;
                _sectorImages[i] = img;

                var hlg = sectorObj.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(18, 16, 10, 10);
                hlg.spacing = 7f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;

                // 像素功能图标
                var iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(sectorObj.transform, false);
                var iconRt = iconObj.AddComponent<RectTransform>();
                iconRt.sizeDelta = new Vector2(26, 26);
                var iconLe = iconObj.AddComponent<LayoutElement>();
                iconLe.minWidth = 26f;
                iconLe.preferredWidth = 26f;
                iconLe.minHeight = 26f;
                iconLe.preferredHeight = 26f;
                var iconImg = iconObj.AddComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                if (i < _slices.Count && _iconSprites.TryGetValue(_slices[i].IconName, out var sliceSp))
                {
                    iconImg.sprite = sliceSp;
                }
                _sectorIcons[i] = iconImg;

                // 像素方向箭头图标（偶数为正交箭头 rotated 0/90/180/270，奇数为斜向 45° 箭头）
                var dirObj = new GameObject("DirArrow");
                dirObj.transform.SetParent(sectorObj.transform, false);
                var dirRt = dirObj.AddComponent<RectTransform>();
                dirRt.sizeDelta = new Vector2(18, 18);
                dirRt.localRotation = Quaternion.Euler(0f, 0f, -90f * (i / 2));
                var dirLe = dirObj.AddComponent<LayoutElement>();
                dirLe.minWidth = 18f;
                dirLe.preferredWidth = 18f;
                dirLe.minHeight = 18f;
                dirLe.preferredHeight = 18f;
                var dirImg = dirObj.AddComponent<Image>();
                dirImg.sprite = (i % 2 == 0) ? _spArrowCardinal : _spArrowDiagonal;
                dirImg.preserveAspect = true;
                dirImg.color = new Color(0.50f, 0.90f, 0.84f, 0.92f);
                dirImg.raycastTarget = false;
                _sectorArrows[i] = dirImg;

                // 标题文本
                var tObj = new GameObject("Text");
                tObj.transform.SetParent(sectorObj.transform, false);
                var tmp = tObj.AddComponent<TextMeshProUGUI>();
                tmp.font = cjkFont;
                tmp.fontSize = 16.5f;
                tmp.fontStyle = FontStyles.Normal;
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.enableWordWrapping = false;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.color = Color.white;
                tmp.text = i < _slices.Count ? _slices[i].Title : $"Slot {i}";
                tmp.raycastTarget = false;

                var textLe = tObj.AddComponent<LayoutElement>();
                textLe.minWidth = 78f;
                textLe.preferredHeight = 28f;
                textLe.flexibleWidth = 1f;
                _sectorTexts[i] = tmp;
            }

            _wheelRoot.SetActive(false);
            if (_dimOverlay != null) _dimOverlay.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen || _wheelRoot == null || !_wheelRoot.activeSelf) return;

            float dt = Time.unscaledDeltaTime;
            _openAnimProgress = Mathf.MoveTowards(_openAnimProgress, 1f, dt * 8.5f);
            float eased = 1f - Mathf.Pow(1f - _openAnimProgress, 3f);

            if (_wheelCg != null) _wheelCg.alpha = eased;
            if (_wheelRootRt != null)
            {
                float sc = Mathf.Lerp(0.86f, 1.0f, eased);
                _wheelRootRt.localScale = new Vector3(sc, sc, 1f);
            }

            for (int i = 0; i < 8; i++)
            {
                float targetScale = (i == _selectedSector) ? 1.10f : 1.0f;
                _sectorScaleCurr[i] = Mathf.Lerp(_sectorScaleCurr[i], targetScale, Mathf.Clamp01(dt * 18f));
                if (_sectorRects[i] != null)
                {
                    _sectorRects[i].localScale = new Vector3(_sectorScaleCurr[i], _sectorScaleCurr[i], 1f);
                }
            }
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            EnsureFontsUpToDate();
            BuildDefaultSlices();
            for (int i = 0; i < 8; i++)
            {
                if (i < _slices.Count)
                {
                    if (_sectorTexts[i] != null)
                    {
                        _sectorTexts[i].text = _slices[i].Title;
                    }
                    if (_sectorIcons[i] != null && _iconSprites.TryGetValue(_slices[i].IconName, out var sp))
                    {
                        _sectorIcons[i].sprite = sp;
                    }
                }
            }
            if (_dimOverlay != null) _dimOverlay.gameObject.SetActive(true);
            _wheelRoot?.SetActive(true);
            _openAnimProgress = 0.05f;
            if (_wheelCg != null) _wheelCg.alpha = 0f;
            _selectedSector = -1;
            HighlightSector(-1);
        }

        public void CancelClose()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_dimOverlay != null) _dimOverlay.gameObject.SetActive(false);
            _wheelRoot?.SetActive(false);
            _selectedSector = -1;
        }

        public void CloseAndExecute()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_dimOverlay != null) _dimOverlay.gameObject.SetActive(false);
            _wheelRoot?.SetActive(false);

            if (_selectedSector >= 0 && _selectedSector < _slices.Count)
            {
                _slices[_selectedSector].Action?.Invoke();
            }
            _selectedSector = -1;
        }

        public void UpdateInput(Vector2D stickVector)
        {
            if (!IsOpen) return;

            if (stickVector.Magnitude < 0.22f)
            {
                return;
            }

            float angle = Mathf.Atan2(stickVector.X, stickVector.Y) * Mathf.Rad2Deg;
            if (angle < 0) angle += 360f;

            int sector = Mathf.FloorToInt((angle + 22.5f) / 45f) % 8;
            if (sector != _selectedSector)
            {
                _selectedSector = sector;
                HighlightSector(sector);
            }
        }

        public void StepSector(int delta)
        {
            if (!IsOpen) return;
            int next = _selectedSector < 0 ? 0 : (_selectedSector + delta + 8) % 8;
            _selectedSector = next;
            HighlightSector(next);
        }

        private void HighlightSector(int sector)
        {
            for (int i = 0; i < 8; i++)
            {
                if (i == sector)
                {
                    _sectorImages[i].color = _spSectorBezel != null
                        ? new Color(0.72f, 1.00f, 0.90f, 1.0f)
                        : new Color(0.09f, 0.28f, 0.25f, 0.98f);
                    _sectorTexts[i].color = new Color(0.65f, 1.0f, 0.90f, 1f);
                    if (_sectorIcons[i] != null) _sectorIcons[i].color = Color.white;
                    if (_sectorArrows[i] != null) _sectorArrows[i].color = new Color(0.65f, 1.00f, 0.88f, 1f);
                }
                else
                {
                    _sectorImages[i].color = _spSectorBezel != null
                        ? new Color(0.84f, 0.88f, 0.95f, 0.92f)
                        : new Color(0.085f, 0.110f, 0.165f, 0.96f);
                    _sectorTexts[i].color = new Color(0.86f, 0.91f, 0.95f, 0.96f);
                    if (_sectorIcons[i] != null) _sectorIcons[i].color = new Color(0.90f, 0.94f, 0.98f, 0.95f);
                    if (_sectorArrows[i] != null) _sectorArrows[i].color = new Color(0.45f, 0.82f, 0.78f, 0.72f);
                }
            }

            if (_pointerMarkerRt != null)
            {
                if (sector >= 0 && sector < 8)
                {
                    float angleDeg = 90f - (sector * 45f);
                    float angleRad = angleDeg * Mathf.Deg2Rad;
                    _pointerMarkerRt.gameObject.SetActive(true);
                    _pointerMarkerRt.anchoredPosition = new Vector2(Mathf.Cos(angleRad) * 136f, Mathf.Sin(angleRad) * 136f);
                    _pointerMarkerRt.localRotation = Quaternion.Euler(0f, 0f, -sector * 45f);
                }
                else
                {
                    _pointerMarkerRt.gameObject.SetActive(false);
                }
            }

            if (_centerHintText != null)
            {
                if (sector >= 0 && sector < _slices.Count)
                {
                    _centerHintText.text = $"{_slices[sector].Title}\n<size=13><color=#59F2B3>{_slices[sector].Subtitle}</color></size>";
                }
                else
                {
                    _centerHintText.text = GetIdleCenterText();
                }
            }
        }
    }
}
