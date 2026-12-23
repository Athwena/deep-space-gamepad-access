using System;

namespace DeepSpaceGamepadAccess.Core
{
    public enum DragState
    {
        Idle,
        HoveringItem,
        LatchedDragging,
        Placing,
        Cancelling
    }

    public enum DragMode
    {
        TapToLatch, // Single tap A to grab, single tap A to drop, B to cancel
        HoldToDrag  // Hold A to drag, release A to drop
    }

    public class DragLatchStateMachine
    {
        public DragState CurrentState { get; private set; } = DragState.Idle;
        public DragMode Mode { get; set; } = DragMode.TapToLatch;

        public bool IsDragging => CurrentState == DragState.LatchedDragging;
        public bool IsHoveringItem { get; private set; }

        // Actions dispatched to game bridge
        public Action? StartDragAction { get; set; }
        public Action? EndDragAction { get; set; }
        public Action? CancelDragAction { get; set; }
        public Action? RotateCWAction { get; set; }
        public Action? FlipAction { get; set; }

        public void SetHoveringItem(bool isHovering)
        {
            IsHoveringItem = isHovering;
            if (CurrentState == DragState.Idle && isHovering)
            {
                CurrentState = DragState.HoveringItem;
            }
            else if (CurrentState == DragState.HoveringItem && !isHovering)
            {
                CurrentState = DragState.Idle;
            }
        }

        public void HandleButtonA_Down()
        {
            if (Mode == DragMode.TapToLatch)
            {
                if (CurrentState == DragState.HoveringItem)
                {
                    // Latch item
                    CurrentState = DragState.LatchedDragging;
                    StartDragAction?.Invoke();
                }
                else if (CurrentState == DragState.LatchedDragging)
                {
                    // Place item
                    CurrentState = DragState.Placing;
                    EndDragAction?.Invoke();
                    CurrentState = IsHoveringItem ? DragState.HoveringItem : DragState.Idle;
                }
            }
            else // HoldToDrag
            {
                if (CurrentState == DragState.HoveringItem)
                {
                    CurrentState = DragState.LatchedDragging;
                    StartDragAction?.Invoke();
                }
            }
        }

        public void HandleButtonA_Up()
        {
            if (Mode == DragMode.HoldToDrag)
            {
                if (CurrentState == DragState.LatchedDragging)
                {
                    CurrentState = DragState.Placing;
                    EndDragAction?.Invoke();
                    CurrentState = IsHoveringItem ? DragState.HoveringItem : DragState.Idle;
                }
            }
        }

        public void HandleButtonB_Down()
        {
            if (CurrentState == DragState.LatchedDragging)
            {
                // Cancel and return item safely
                CurrentState = DragState.Cancelling;
                CancelDragAction?.Invoke();
                CurrentState = IsHoveringItem ? DragState.HoveringItem : DragState.Idle;
            }
        }

        public void HandleButtonX_Down()
        {
            if (CurrentState == DragState.LatchedDragging)
            {
                RotateCWAction?.Invoke();
            }
        }

        public void HandleButtonY_Down()
        {
            if (CurrentState == DragState.LatchedDragging)
            {
                FlipAction?.Invoke();
            }
        }

        /// <summary>
        /// Safety self-healing release: ensures the cursor and dragging state never get stuck permanently.
        /// Called on scene change, window blur, pause menu, dialog modal, or controller disconnect.
        /// </summary>
        public void ForceSafetyRelease()
        {
            if (CurrentState == DragState.LatchedDragging)
            {
                CancelDragAction?.Invoke();
            }
            CurrentState = DragState.Idle;
            IsHoveringItem = false;
        }
    }
}
