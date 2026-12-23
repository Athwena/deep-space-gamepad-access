using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DeepSpaceGamepadAccess.Adapter;
using DeepSpaceGamepadAccess.Config;
using DeepSpaceGamepadAccess.Core;
using DeepSpaceGamepadAccess.Input;

namespace DeepSpaceGamepadAccess.UI
{
    /// <summary>
    /// 自适应按键提示与游戏教程提示管理器
    /// 1. 覆盖 StoreUIManager.controlHintOverlay（快捷键总览）、StoreUIManager.tutorialGroup 及 TutorialUIManager 下所有教程引导节点
    /// 2. 在风格切换、语言切换与输入模式热切换时实时无损重映射并更新全部显示
    /// 3. 切回键鼠模式时 100% 原文还原
    /// </summary>
    public class AdaptivePromptManager : MonoBehaviour
    {
        public static AdaptivePromptManager? Instance { get; private set; }

        private bool _isGamepadMode = false;
        private bool _lastIsChinese = true;
        private KeymarkStyle _lastStyle = KeymarkStyle.Xbox;
        private float _lastScanTime = 0f;

        private readonly Dictionary<TextMeshProUGUI, string> _originalTMPTexts = new Dictionary<TextMeshProUGUI, string>();
        private readonly Dictionary<TextMeshProUGUI, string> _lastAppliedTMPTexts = new Dictionary<TextMeshProUGUI, string>();
        private readonly Dictionary<Text, string> _originalUITexts = new Dictionary<Text, string>();
        private readonly Dictionary<Text, string> _lastAppliedUITexts = new Dictionary<Text, string>();

        private static FieldInfo[]? _tutorialGameObjectFields;
        private static readonly Regex _tokenRegex = new Regex(
            @"\[Left Click\]|\[Right Click\]|\[Double Click\]|\[Double-Click\]|\[左键\]|\[右键\]|\[空格\]|\[LMB\]|\[RMB\]|\[Space\]|\[Esc\]|\[Escape\]|\[Delete\]|\[Del\]|\[Ctrl\]|\[Shift\]|\[Alt\]|\[Tab\]|\[E\]|\[Q\]|\[F\]|\[R\]|\[S\]|\[B\]|\[O\]|\[K\]|Left Click|Right Click|Left-Click|Right-Click|Double-Click|Double Click|按住鼠标左键|鼠标左键|鼠标右键|右键单击|左键单击",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private void Awake()
        {
            Instance = this;
            _lastIsChinese = ModEntry.IsChinese;
            _lastStyle = GamepadSettings.Instance.KeymarkStyle;
            CacheTutorialFields();
        }

        private void OnDestroy()
        {
            RestoreAllToKeyboard();
            Instance = null;
        }

        private static void CacheTutorialFields()
        {
            if (_tutorialGameObjectFields != null) return;
            try
            {
                var fields = typeof(TutorialUIManager).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var list = new List<FieldInfo>();
                foreach (var f in fields)
                {
                    if (f.FieldType == typeof(GameObject)) list.Add(f);
                }
                _tutorialGameObjectFields = list.ToArray();
            }
            catch
            {
                _tutorialGameObjectFields = Array.Empty<FieldInfo>();
            }
        }

        public void SetInputMode(bool isGamepad)
        {
            if (_isGamepadMode == isGamepad) return;
            _isGamepadMode = isGamepad;

            if (_isGamepadMode)
            {
                ApplyGamepadPrompts();
            }
            else
            {
                RestoreAllToKeyboard();
            }
        }

        public void RefreshPromptsImmediate()
        {
            _lastStyle = GamepadSettings.Instance.KeymarkStyle;
            _lastIsChinese = ModEntry.IsChinese;
            if (_isGamepadMode)
            {
                ApplyGamepadPrompts();
            }
            else
            {
                RestoreAllToKeyboard();
            }
        }

        private void Update()
        {
            if (!_isGamepadMode) return;

            bool zh = ModEntry.IsChinese;
            var style = GamepadSettings.Instance.KeymarkStyle;
            bool changed = zh != _lastIsChinese || style != _lastStyle;
            if (changed)
            {
                _lastIsChinese = zh;
                _lastStyle = style;
            }

            if (changed || Time.unscaledTime - _lastScanTime > 0.45f)
            {
                _lastScanTime = Time.unscaledTime;
                ApplyGamepadPrompts();
            }
        }

        public string ConvertKeyboardToGamepadText(string rawText, KeymarkStyle style)
        {
            if (string.IsNullOrEmpty(rawText)) return rawText;

            bool zh = ModEntry.IsChinese;
            bool isPs = ControlProfileMapper.IsPlayStationStyle(style);
            bool isNs = style == KeymarkStyle.NintendoSwitch;
            var settings = GamepadSettings.Instance;
            string aBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionGrabPlace, style)}]";
            string bBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionCancelBack, style)}]";
            string xBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionRotateCW, style)}]";
            string yBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionFlip, style)}]";
            string lbBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionJumpPrev, style)}]";
            string rbBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionJumpNext, style)}]";
            string ltBtn = isPs ? "[L2]" : (isNs ? "[ZL]" : "[LT]");
            string lsBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionRadialWheel, style)}]";
            string rsBtn = isPs ? "[R3]" : "[RS]";
            string viewBtn = $"[{KeyBindGamepadPatch.GetShortButtonLabel(settings.ActionTogglePromptBar, style)}]";
            string menuBtn = isPs ? "[Options]" : (isNs ? "[+]" : "[Menu]");

            return _tokenRegex.Replace(rawText, match =>
            {
                string tok = match.Value;
                switch (tok.ToLowerInvariant())
                {
                    case "[e]": return zh ? $"{xBtn} 顺时针旋转" : $"{xBtn} Rotate CW";
                    case "[q]": return zh ? $"{ltBtn} 逆时针旋转" : $"{ltBtn} Rotate CCW";
                    case "[f]": return zh ? $"{yBtn} 翻转" : $"{yBtn} Flip";
                    case "[r]": return zh ? $"{rsBtn} 重置角度" : $"{rsBtn} Reset";

                    case "[left click]":
                    case "left click":
                    case "left-click":
                    case "[lmb]":
                    case "[左键]":
                    case "鼠标左键":
                    case "左键单击":
                        return zh ? $"{aBtn} 抓取/点击" : $"{aBtn} Grab / Click";
                    case "按住鼠标左键":
                        return zh ? $"{aBtn} 点按抓起" : $"{aBtn} Tap to Grab";

                    case "[double click]":
                    case "[double-click]":
                    case "double-click":
                    case "double click":
                        return zh ? $"{xBtn} 双击使用" : $"{xBtn} Use / Open";

                    case "[right click]":
                    case "right click":
                    case "right-click":
                    case "[rmb]":
                    case "[右键]":
                    case "鼠标右键":
                    case "右键单击":
                        return zh ? $"{bBtn} 取消/{rsBtn}整理" : $"{bBtn} Back / {rsBtn} Sort";

                    case "[delete]":
                    case "[del]":
                        return zh ? $"{lsBtn} 轮盘垃圾桶" : $"{lsBtn} Wheel Trash";
                    case "[s]":
                        return zh ? $"{rsBtn} 快速整理" : $"{rsBtn} Sort Menu";

                    case "[space]":
                    case "[空格]":
                        return zh ? $"{aBtn} 继续/确定" : $"{aBtn} Continue";
                    case "[b]":
                    {
                        string bellBtn = KeyBindGamepadPatch.FormatGamepadButtonName(GamepadSettings.Instance.ActionCallNextCustomer, style);
                        return zh ? $"{bellBtn} 下一位顾客" : $"{bellBtn} Next Customer";
                    }
                    case "[o]":
                        return zh ? $"{viewBtn} 热键总览" : $"{viewBtn} Controls";
                    case "[k]":
                        return zh ? $"{menuBtn} 选项设置" : $"{menuBtn} Options";
                    case "[esc]":
                    case "[escape]":
                        return zh ? $"{bBtn} 返回/关闭" : $"{bBtn} Back / Close";

                    case "[ctrl]":
                        return zh ? $"{lbBtn} 存放区" : $"{lbBtn} Storage";
                    case "[shift]":
                        return zh ? $"{rbBtn} 交易台" : $"{rbBtn} Counter";
                    case "[alt]":
                        return zh ? $"{ltBtn} 慢速微调" : $"{ltBtn} Fine Aim";
                    case "[tab]":
                        return zh ? $"{lsBtn} 轮盘" : $"{lsBtn} Wheel";

                    default:
                        return tok;
                }
            });
        }

        private IEnumerable<GameObject> EnumeratePromptRoots()
        {
            if (StoreUIManager.Instance != null)
            {
                if (StoreUIManager.Instance.controlHintOverlay != null && StoreUIManager.Instance.controlHintOverlay.activeInHierarchy)
                    yield return StoreUIManager.Instance.controlHintOverlay;
                if (StoreUIManager.Instance.tutorialGroup != null && StoreUIManager.Instance.tutorialGroup.activeInHierarchy)
                    yield return StoreUIManager.Instance.tutorialGroup;
            }

            if (TutorialUIManager.Instance != null)
            {
                if (TutorialUIManager.Instance.gameObject.activeInHierarchy)
                    yield return TutorialUIManager.Instance.gameObject;

                CacheTutorialFields();
                if (_tutorialGameObjectFields != null)
                {
                    foreach (var f in _tutorialGameObjectFields)
                    {
                        GameObject? go = null;
                        try { go = f.GetValue(TutorialUIManager.Instance) as GameObject; } catch { }
                        if (go != null && go.activeInHierarchy)
                            yield return go;
                    }
                }
            }
        }

        private void ApplyGamepadPrompts()
        {
            var style = GamepadSettings.Instance.KeymarkStyle;

            foreach (var root in EnumeratePromptRoots())
            {
                var tmps = root.GetComponentsInChildren<TextMeshProUGUI>(false);
                for (int i = 0; i < tmps.Length; i++)
                {
                    var tmp = tmps[i];
                    if (tmp == null) continue;

                    // 若游戏自身重新本地化或更新了原文（当前文本既不等于原缓存也不等于我们上次写入的结果），同步刷新原文本基线
                    if (!_originalTMPTexts.ContainsKey(tmp) ||
                        (_lastAppliedTMPTexts.TryGetValue(tmp, out var lastApplied) && tmp.text != lastApplied && tmp.text != _originalTMPTexts[tmp]))
                    {
                        _originalTMPTexts[tmp] = tmp.text;
                    }

                    string original = _originalTMPTexts[tmp];
                    string converted = ConvertKeyboardToGamepadText(original, style);
                    _lastAppliedTMPTexts[tmp] = converted;
                    if (tmp.text != converted)
                    {
                        tmp.text = converted;
                    }
                }

                var uiTexts = root.GetComponentsInChildren<Text>(false);
                for (int i = 0; i < uiTexts.Length; i++)
                {
                    var uiText = uiTexts[i];
                    if (uiText == null) continue;

                    if (!_originalUITexts.ContainsKey(uiText) ||
                        (_lastAppliedUITexts.TryGetValue(uiText, out var lastApplied) && uiText.text != lastApplied && uiText.text != _originalUITexts[uiText]))
                    {
                        _originalUITexts[uiText] = uiText.text;
                    }

                    string original = _originalUITexts[uiText];
                    string converted = ConvertKeyboardToGamepadText(original, style);
                    _lastAppliedUITexts[uiText] = converted;
                    if (uiText.text != converted)
                    {
                        uiText.text = converted;
                    }
                }
            }
        }

        private void RestoreAllToKeyboard()
        {
            foreach (var kvp in _originalTMPTexts)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.text = kvp.Value;
                }
            }
            _originalTMPTexts.Clear();
            _lastAppliedTMPTexts.Clear();

            foreach (var kvp in _originalUITexts)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.text = kvp.Value;
                }
            }
            _originalUITexts.Clear();
            _lastAppliedUITexts.Clear();
        }
    }
}
