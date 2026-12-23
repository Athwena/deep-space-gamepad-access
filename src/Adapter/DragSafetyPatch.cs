using System;
using HarmonyLib;

namespace DeepSpaceGamepadAccess.Adapter
{
    /// <summary>
    /// 拖拽防崩溃安全兜底补丁：
    /// 当部分第三方模组或旧存档物品的 mayStackItemFunc 内部回调出现空引用导致 GameItem.MayStack 抛出异常时，
    /// 原版 ItemMouseDragHandler.StartDrag 会在把物品染灰后中断执行（isDragging 保持 false 且每帧重抛 NRE 阻断全部输入）。
    /// 此 Finalizer 安全捕获该异常并返回 false，保障鼠标与手柄的抓取/拖拽/放置闭环永不卡死。
    /// </summary>
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayStack))]
    public static class GameItemMayStackSafetyPatch
    {
        public static Exception? Finalizer(Exception? __exception, ref bool __result)
        {
            if (__exception != null)
            {
                __result = false;
                return null;
            }
            return null;
        }
    }
}
