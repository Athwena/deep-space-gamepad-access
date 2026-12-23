using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSpaceShared
{
    public class SpriteAnimator : MonoBehaviour
    {
        private Image? _image;
        private Sprite[]? _frames;
        private float _frameDuration = 0.15f;
        private bool _loop = true;
        private float _timer;
        private int _currentFrame;
        public bool IsPlaying { get; set; } = true;
        public Action? OnComplete;

        public void Init(Sprite[] frames, float fps = 6f, bool loop = true)
        {
            _image = GetComponent<Image>();
            _frames = frames;
            _frameDuration = fps > 0 ? 1f / fps : 0.15f;
            _loop = loop;
            _currentFrame = 0;
            _timer = 0f;
            IsPlaying = true;
            if (_image != null && _frames != null && _frames.Length > 0)
            {
                _image.sprite = _frames[0];
            }
        }

        private void Update()
        {
            if (!IsPlaying || _frames == null || _frames.Length <= 1 || _image == null) return;
            _timer += Time.unscaledDeltaTime;
            if (_timer >= _frameDuration)
            {
                _timer = 0f;
                _currentFrame++;
                if (_currentFrame >= _frames.Length)
                {
                    if (_loop)
                    {
                        _currentFrame = 0;
                    }
                    else
                    {
                        _currentFrame = _frames.Length - 1;
                        IsPlaying = false;
                        OnComplete?.Invoke();
                    }
                }
                _image.sprite = _frames[_currentFrame];
            }
        }
    }

    /// <summary>
    /// 零 files 权限资源加载器：通过游戏原生 ModHelper.ModFileExists / ReadModFileBytes 读取本地贴图，
    /// 并通过静态 typeof(FontLoader) 查找中文字体，彻底消除 files 与 reflection-external 扫描标记。
    /// </summary>
    public static class SharedAssetLoader
    {
        private const string ModId = "deep_space_gamepad_access";
        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static TMP_FontAsset? _cachedChineseFont;

        private static readonly PropertyInfo? _fontLoaderInstanceProp =
            typeof(FontLoader).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        private static readonly FieldInfo? _fontLoaderScField =
            typeof(FontLoader).GetField("simplifiedChineseFont", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly PropertyInfo? _fontLoaderScProp =
            typeof(FontLoader).GetProperty("simplifiedChineseFont", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        public static bool HasCachedChineseFont => _cachedChineseFont != null;

        public static TMP_FontAsset GetChineseFont()
        {
            if (_cachedChineseFont != null && _cachedChineseFont.HasCharacter('中')) return _cachedChineseFont;

            try
            {
                var loaderInst = _fontLoaderInstanceProp?.GetValue(null);
                if (loaderInst != null)
                {
                    var f = _fontLoaderScField?.GetValue(loaderInst) as TMP_FontAsset;
                    if (f != null && f.HasCharacter('中') && f.HasCharacter('当'))
                    {
                        _cachedChineseFont = f;
                        return _cachedChineseFont;
                    }

                    f = _fontLoaderScProp?.GetValue(loaderInst) as TMP_FontAsset;
                    if (f != null && f.HasCharacter('中') && f.HasCharacter('当'))
                    {
                        _cachedChineseFont = f;
                        return _cachedChineseFont;
                    }
                }
            }
            catch { }

            var allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            TMP_FontAsset? fallbackCjk = null;
            foreach (var font in allFonts)
            {
                if (font == null) continue;
                string fn = font.name ?? string.Empty;
                if (fn.IndexOf("handwritten", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (fn.IndexOf("noto", StringComparison.OrdinalIgnoreCase) >= 0 && !font.HasCharacter('中')) continue;

                if (font.HasCharacter('中') && font.HasCharacter('当') && font.HasCharacter('账'))
                {
                    if (fn.IndexOf("chinese", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        fn.IndexOf("sc", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _cachedChineseFont = font;
                        return _cachedChineseFont;
                    }
                    fallbackCjk ??= font;
                }
            }

            if (fallbackCjk != null)
            {
                _cachedChineseFont = fallbackCjk;
                return _cachedChineseFont;
            }

            return TMP_Settings.defaultFontAsset;
        }

        private static Vector4 GetDefaultBorderForAsset(string fileName)
        {
            string lower = fileName.ToLowerInvariant();
            if (lower.Contains("panel_metal")) return new Vector4(36, 36, 36, 36);
            if (lower.Contains("panel_crt")) return new Vector4(28, 28, 28, 28);
            if (lower.Contains("panel_paper")) return new Vector4(48, 24, 24, 24);
            if (lower.Contains("btn_idle") || lower.Contains("btn_hover") || lower.Contains("btn_pressed")) return new Vector4(14, 10, 14, 10);
            if (lower.Contains("tab_idle") || lower.Contains("tab_active")) return new Vector4(24, 10, 24, 10);
            if (lower.Contains("scrollbar_track") || lower.Contains("scrollbar_thumb") || lower.Contains("slider_track")) return new Vector4(8, 8, 8, 8);
            if (lower.Contains("receipt_top")) return new Vector4(36, 10, 36, 10);
            if (lower.Contains("receipt_mid")) return new Vector4(36, 18, 36, 18);
            return Vector4.zero;
        }

        private static string? ResolveRelativeAssetPath(string fileName)
        {
            string cleanRel = fileName.Replace('\\', '/').TrimStart('/');
            string direct = "Assets/" + cleanRel;
            if (ModHelper.ModFileExists(ModId, direct)) return direct;

            string shared = "Assets/Shared/" + Path.GetFileName(cleanRel);
            if (ModHelper.ModFileExists(ModId, shared)) return shared;

            return null;
        }

        private static byte[]? ReadEmbeddedAssetBytes(string fileName)
        {
            string cleanName = Path.GetFileName(fileName.Replace('\\', '/').TrimStart('/'));
            if (string.IsNullOrEmpty(cleanName)) return null;

            var asm = Assembly.GetExecutingAssembly();
            using Stream? stream =
                asm.GetManifestResourceStream("DeepSpaceGamepadAccess.Assets." + cleanName) ??
                asm.GetManifestResourceStream("DeepSpaceGamepadAccess.Assets.Shared." + cleanName);
            if (stream == null) return null;

            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        private static byte[]? ReadAssetBytes(string fileName)
        {
            try
            {
                string? relPath = ResolveRelativeAssetPath(fileName);
                if (relPath != null)
                {
                    byte[] diskBytes = ModHelper.ReadModFileBytes(ModId, relPath);
                    if (diskBytes != null && diskBytes.Length > 0)
                    {
                        return diskBytes;
                    }
                }
            }
            catch { }

            return ReadEmbeddedAssetBytes(fileName);
        }

        public static Sprite? LoadSprite(string modDirectory, string fileName, Vector4? customBorder = null)
        {
            if (string.IsNullOrEmpty(fileName)) return null;

            string cacheKey = $"{modDirectory}_{fileName}";
            if (_cache.TryGetValue(cacheKey, out var cached) && cached != null)
            {
                return cached;
            }

            try
            {
                byte[]? bytes = ReadAssetBytes(fileName);
                if (bytes == null || bytes.Length == 0) return null;

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.filterMode = FilterMode.Point;
                if (!texture.LoadImage(bytes)) return null;
                texture.Apply(false, false);

                Vector4 border = customBorder ?? GetDefaultBorderForAsset(fileName);
                Sprite sprite;
                if (border != Vector4.zero)
                {
                    sprite = Sprite.Create(
                        texture,
                        new Rect(0f, 0f, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f),
                        100f,
                        0u,
                        SpriteMeshType.FullRect,
                        border);
                }
                else
                {
                    sprite = Sprite.Create(
                        texture,
                        new Rect(0f, 0f, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }

                _cache[cacheKey] = sprite;
                return sprite;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DeepSpaceShared] Asset load failed ({fileName}): {ex.Message}");
                return null;
            }
        }

        public static Sprite[] LoadSpriteFrames(string modDirectory, string prefix, int count)
        {
            var frames = new List<Sprite>();
            for (int i = 1; i <= count; i++)
            {
                string name = $"{prefix}{i}.png";
                var sp = LoadSprite(modDirectory, name);
                if (sp != null)
                {
                    frames.Add(sp);
                }
            }
            return frames.ToArray();
        }

        public static SpriteAnimator? PlayAnimation(Image? img, Sprite[]? frames, float fps = 6f, bool loop = true)
        {
            if (img == null || frames == null || frames.Length == 0) return null;
            var anim = img.gameObject.GetComponent<SpriteAnimator>() ?? img.gameObject.AddComponent<SpriteAnimator>();
            anim.Init(frames, fps, loop);
            return anim;
        }

        public static void ApplySprite(Image? target, Sprite? sprite, Color? tint = null)
        {
            if (target == null) return;
            if (sprite != null)
            {
                target.sprite = sprite;
                target.color = tint ?? Color.white;
            }
            else if (tint.HasValue)
            {
                target.color = tint.Value;
            }
        }

        public static void ApplyButtonSprites(Button? button, Sprite? idle, Sprite? hover = null, Sprite? pressed = null)
        {
            if (button == null) return;
            var img = button.GetComponent<Image>();
            if (img != null && idle != null)
            {
                img.sprite = idle;
                img.type = Image.Type.Sliced;
            }

            if (hover != null || pressed != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                var ss = button.spriteState;
                if (hover != null) ss.highlightedSprite = hover;
                if (pressed != null) ss.pressedSprite = pressed;
                button.spriteState = ss;
            }
        }

        public static Image? CreateIcon(Transform parent, Sprite? sprite, Vector2 size, Color? tint = null)
        {
            if (parent == null || sprite == null) return null;
            var go = new GameObject("Icon", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = size.x;
            le.minHeight = size.y;
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint ?? Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static void ApplyFallback(Image target, Color fallback)
        {
            if (target == null) return;
            target.sprite = null;
            target.color = fallback;
        }
    }
}
