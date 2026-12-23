using System.Collections.Generic;
using DeepSpaceGamepadAccess.Core;

namespace DeepSpaceGamepadAccess.Adapter
{
    public enum StoreAnchor
    {
        Counter,       // 顾客交易台面
        Storage,       // 展示柜 / 左侧货架
        Tablet,        // 收银谈判平板 / 文件
        Machines,      // 桌面卡带播放机
        Facilities,    // 墙面设施 (电话/卷帘门/大门)
        MainStorage,   // 底部主随身存放区（红框 12x5 网格）
        Trashcan       // 回收垃圾桶
    }

    public interface IGameNavigationBridge
    {
        bool IsInGame { get; }
        bool IsHoveringItem();
        bool IsHoldingItem();
        bool TryStartDrag();
        bool TryEndDrag(bool cancelled);

        void RotateHeldItemCW();
        void FlipHeldItem();
        void CancelHeldItem();

        void PrevStoragePage();
        void NextStoragePage();

        Vector2D? GetAnchorPosition(StoreAnchor anchor);
        List<SnapTarget> CollectSnapTargets(Vector2D cursorCenter, float searchRadius);
        List<NavNode> CollectNavNodes();
    }
}
