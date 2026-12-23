namespace DeepSpaceGamepadAccess.Core
{
    /// <summary>
    /// 当前游戏与 UI 所处的操作情景，用于驱动 ContextPromptBar 自适应显示与按键分流。
    /// </summary>
    public enum PromptContext
    {
        MenuOrModal = 0,
        OptionsMenu = 1,
        ModTerminal = 2,
        SortOrContextMenu = 3,
        MagnifierMode = 4,
        NegotiationTablet = 5,
        DialogueChoice = 6,
        DialogueActive = 7,
        BatchDragging = 8,
        SingleDragging = 9,
        BoxSelectionReady = 10,
        HoveringItem = 11,
        ShopFloor = 12
    }

    /// <summary>
    /// 纯数据情景快照（零 Unity 对象依赖，便于单元测试与零分配帧内解析）。
    /// </summary>
    public struct PromptContextSnapshot
    {
        public bool IsInGameWindow;
        public bool IsModWindowOpen;
        public bool IsOptionsOpen;
        public bool IsPriorityConfirmOrEscapeOpen;
        public bool IsSortOrContextMenuOpen;
        public bool IsBlockingModalOpen;
        public bool IsMagnifyingMode;
        public bool IsNegotiationTabletOpen;
        public bool IsDialogueChoice;
        public bool IsDialogueActive;
        public DragState DragState;
        public int BatchSelectCount;
        public bool IsBatchDragging;
    }

    public static class PromptContextResolver
    {
        public static PromptContext Resolve(in PromptContextSnapshot s)
        {
            if (s.IsModWindowOpen) return PromptContext.ModTerminal;
            if (s.IsOptionsOpen) return PromptContext.OptionsMenu;
            if (s.IsPriorityConfirmOrEscapeOpen) return PromptContext.MenuOrModal;
            if (s.IsSortOrContextMenuOpen) return PromptContext.SortOrContextMenu;
            if (s.IsMagnifyingMode) return PromptContext.MagnifierMode;
            if (s.IsBatchDragging && s.BatchSelectCount > 0) return PromptContext.BatchDragging;
            if (s.DragState == DragState.LatchedDragging) return PromptContext.SingleDragging;
            if (s.IsNegotiationTabletOpen) return PromptContext.NegotiationTablet;
            if (!s.IsInGameWindow || s.IsBlockingModalOpen) return PromptContext.MenuOrModal;
            if (s.IsDialogueChoice) return PromptContext.DialogueChoice;
            if (s.IsDialogueActive) return PromptContext.DialogueActive;
            if (s.BatchSelectCount > 0) return PromptContext.BoxSelectionReady;
            if (s.DragState == DragState.HoveringItem) return PromptContext.HoveringItem;
            return PromptContext.ShopFloor;
        }
    }
}
