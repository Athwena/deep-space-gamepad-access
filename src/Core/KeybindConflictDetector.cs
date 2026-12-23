using System;
using System.Collections.Generic;

namespace DeepSpaceGamepadAccess.Core
{
    public enum KeybindScope
    {
        Global = 0,
        ShopFloor = 1,
        ItemDragging = 2
    }

    public readonly struct KeybindEntry
    {
        public string Id { get; }
        public string ZhLabel { get; }
        public string EnLabel { get; }
        public int KeyCodeInt { get; }
        public KeybindScope Scope { get; }
        public bool IsFixedSystem { get; }

        public KeybindEntry(string id, string zhLabel, string enLabel, int keyCodeInt, KeybindScope scope, bool isFixedSystem = false)
        {
            Id = id;
            ZhLabel = zhLabel;
            EnLabel = enLabel;
            KeyCodeInt = keyCodeInt;
            Scope = scope;
            IsFixedSystem = isFixedSystem;
        }
    }

    public readonly struct KeybindConflict
    {
        public int SharedKeyCodeInt { get; }
        public KeybindEntry First { get; }
        public KeybindEntry Second { get; }
        public KeybindScope EffectiveScope { get; }

        public KeybindConflict(int keyCodeInt, KeybindEntry first, KeybindEntry second, KeybindScope scope)
        {
            SharedKeyCodeInt = keyCodeInt;
            First = first;
            Second = second;
            EffectiveScope = scope;
        }
    }

    /// <summary>
    /// 同情景按键绑定冲突检测器（纯算法层，零 Unity 依赖）。
    /// 仅报告在同一个界面情景中会相互抢占或导致原功能失效的撞车键位。
    /// </summary>
    public static class KeybindConflictDetector
    {
        public static List<KeybindConflict> Detect(IReadOnlyList<KeybindEntry> entries)
        {
            var results = new List<KeybindConflict>();
            if (entries == null || entries.Count < 2) return results;

            for (int i = 0; i < entries.Count; i++)
            {
                var a = entries[i];
                if (a.KeyCodeInt <= 0) continue;

                for (int j = i + 1; j < entries.Count; j++)
                {
                    var b = entries[j];
                    if (b.KeyCodeInt <= 0 || a.KeyCodeInt != b.KeyCodeInt) continue;
                    if (a.IsFixedSystem && b.IsFixedSystem) continue;

                    if (ScopesOverlap(a.Scope, b.Scope, out var overlapScope))
                    {
                        results.Add(new KeybindConflict(a.KeyCodeInt, a, b, overlapScope));
                    }
                }
            }
            return results;
        }

        private static bool ScopesOverlap(KeybindScope s1, KeybindScope s2, out KeybindScope effective)
        {
            if (s1 == KeybindScope.Global)
            {
                effective = s2;
                return true;
            }
            if (s2 == KeybindScope.Global)
            {
                effective = s1;
                return true;
            }
            effective = s1;
            return s1 == s2;
        }
    }
}
