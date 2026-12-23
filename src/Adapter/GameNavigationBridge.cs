using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using DeepSpaceGamepadAccess.Core;
using DeepSpaceGamepadAccess.Input;

namespace DeepSpaceGamepadAccess.Adapter
{
    public class GameNavigationBridge : IGameNavigationBridge
    {
        private static readonly MethodInfo? _dragStartMethod =
            typeof(ItemMouseDragHandler).GetMethod("StartDrag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo? _dragMoveMethod =
            typeof(ItemMouseDragHandler).GetMethod("Drag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo? _dragEndMethod =
            typeof(ItemMouseDragHandler).GetMethod("EndDrag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo? _dragAbortMethod =
            typeof(ItemMouseDragHandler).GetMethod("AbortDrag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static readonly FieldInfo? _dragCurrentItemField =
            typeof(ItemMouseDragHandler).GetField("currentItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _dragLastClickedPosField =
            typeof(ItemMouseDragHandler).GetField("lastMouseClickedPosition", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _dragLastClickedKeyField =
            typeof(ItemMouseDragHandler).GetField("lastMouseClickedKey", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly FieldInfo? _hoverCurrentItemField =
            typeof(ItemMouseHandler).GetField("currentItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _hoverPrevItemField =
            typeof(ItemMouseHandler).GetField("previousItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _dragGetCurrentItemMethod =
            typeof(ItemMouseDragHandler).GetMethod("GetCurrentItem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo? _doubleClickActionMethod =
            typeof(ItemMouseDoubleClickHandler).GetMethod("DoubleClickAction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo? _clickActionMethod =
            typeof(ItemMouseDoubleClickHandler).GetMethod("ClickAction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static readonly FieldInfo? _msStateField =
            typeof(ItemMultiSelectHandler).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _msPressPosField =
            typeof(ItemMultiSelectHandler).GetField("pressPosition", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _msSelectedItemsField =
            typeof(ItemMultiSelectHandler).GetField("selectedItems", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msStartGroupDragMethod =
            typeof(ItemMultiSelectHandler).GetMethod("StartGroupDrag", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msEndGroupDragMethod =
            typeof(ItemMultiSelectHandler).GetMethod("EndGroupDrag", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msMoveGhostsMethod =
            typeof(ItemMultiSelectHandler).GetMethod("MoveGhosts", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msUpdateDropTargetMethod =
            typeof(ItemMultiSelectHandler).GetMethod("UpdateDropTarget", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msRestoreGhostsMethod =
            typeof(ItemMultiSelectHandler).GetMethod("RestoreGhosts", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msClearDropTargetMethod =
            typeof(ItemMultiSelectHandler).GetMethod("ClearDropTarget", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msClearSelectionMethod =
            typeof(ItemMultiSelectHandler).GetMethod("ClearSelection", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _msIsPointerOverDragSurfaceMethod =
            typeof(ItemMultiSelectHandler).GetMethod("IsPointerOverDragSurface", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static readonly MethodInfo? _ctxTryOpenSortMenuMethod =
            typeof(ItemContextHandler).GetMethod("TryOpenSortMenu", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? _ctxContextWindowField =
            typeof(ItemContextHandler).GetField("contextWindow", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _ctxSortWindowField =
            typeof(ItemContextHandler).GetField("sortWindow", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _ctxCurrentItemField =
            typeof(ItemContextHandler).GetField("currentItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _ctxCurrentInventoryField =
            typeof(ItemContextHandler).GetField("currentInventory", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _ctxCanSortField =
            typeof(ItemContextHandler).GetField("canSort", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _ctxCanUndoSortField =
            typeof(ItemContextHandler).GetField("canUndoSort", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _ctxDelayFrameField =
            typeof(ItemContextHandler).GetField("delayFrame", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo? _ctxTranslationField =
            typeof(ItemContextHandler).GetField("contextTranslation", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _ctxUpdateSortColorMethod =
            typeof(ItemContextHandler).GetMethod("UpdateSortSelectButtonColor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _ctxEqualizeSortWidthMethod =
            typeof(ItemContextHandler).GetMethod("EqualizeSortButtonWidths", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly MethodInfo? _inputActionResetAfterMethod =
            typeof(InputActionManager).GetMethod("ResetAfter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static readonly MethodInfo? _negStockPagePrevMethod =
            typeof(NegociationUIManager).GetMethod("OnStockPagePrevClick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo? _negStockPageNextMethod =
            typeof(NegociationUIManager).GetMethod("OnStockPageNextClick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        public bool IsInGame
        {
            get
            {
                try
                {
                    return EmporiumEntry.Instance != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        private int _cachedRayFrame = -1;
        private Vector2 _cachedRayPos = new Vector2(float.NaN, float.NaN);
        private UnityEngine.EventSystems.EventSystem? _cachedRayEs;
        private UnityEngine.EventSystems.PointerEventData? _cachedRayPd;
        private readonly List<UnityEngine.EventSystems.RaycastResult> _uiRayHits = new List<UnityEngine.EventSystems.RaycastResult>(32);

        private int _cachedSurfaceFrame = -1;
        private Vector2 _cachedSurfacePos = new Vector2(float.NaN, float.NaN);
        private bool _cachedSurfaceResult = false;
        private readonly object[] _singleVec2Arg = new object[1];

        private List<UnityEngine.EventSystems.RaycastResult> GetRayHitsAt(Vector2 screenPos)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null)
            {
                _uiRayHits.Clear();
                return _uiRayHits;
            }
            int frame = Time.frameCount;
            if (_cachedRayFrame == frame &&
                Mathf.Abs(_cachedRayPos.x - screenPos.x) < 0.25f &&
                Mathf.Abs(_cachedRayPos.y - screenPos.y) < 0.25f)
            {
                return _uiRayHits;
            }
            if (_cachedRayEs != es || _cachedRayPd == null)
            {
                _cachedRayEs = es;
                _cachedRayPd = new UnityEngine.EventSystems.PointerEventData(es);
            }
            _cachedRayFrame = frame;
            _cachedRayPos = screenPos;
            _cachedRayPd.position = screenPos;
            _uiRayHits.Clear();
            es.RaycastAll(_cachedRayPd, _uiRayHits);
            return _uiRayHits;
        }

        public ScrollRect? GetHoveredScrollRect(Vector2 screenPos)
        {
            var hits = GetRayHitsAt(screenPos);
            for (int i = 0; i < hits.Count; i++)
            {
                var go = hits[i].gameObject;
                if (go == null) continue;
                var sr = go.GetComponentInParent<ScrollRect>();
                if (sr != null && sr.isActiveAndEnabled && (sr.vertical || sr.horizontal) && sr.content != null)
                {
                    return sr;
                }
            }
            return null;
        }

        public GameItem? GetHoveredGameItem()
        {
            try
            {
                // 直接复用本帧单次 EventSystem.RaycastAll 缓存，避免每帧重复射线与 List 分配
                var hits = GetRayHitsAt(VirtualBaseInput.VirtualPosition);
                for (int i = 0; i < hits.Count; i++)
                {
                    var go = hits[i].gameObject;
                    if (go == null) continue;
                    var tnr = go.GetComponent<TreeNodeRender>();
                    if (tnr != null && tnr.FindParentElement() is GameItem rayItem)
                    {
                        return rayItem;
                    }
                }

                if (ItemMouseHandler.current != null)
                {
                    if (_hoverCurrentItemField?.GetValue(ItemMouseHandler.current) is GameItem curItem && curItem != null)
                        return curItem;
                    if (_hoverPrevItemField?.GetValue(ItemMouseHandler.current) is GameItem prevItem && prevItem != null)
                        return prevItem;
                }
            }
            catch { }
            return null;
        }

        public int GetMultiSelectStateInt()
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null || _msStateField == null) return 0;
                return Convert.ToInt32(_msStateField.GetValue(ms));
            }
            catch { return 0; }
        }

        public int GetMultiSelectedCount()
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null) return 0;
                if (_msSelectedItemsField?.GetValue(ms) is System.Collections.ICollection col)
                {
                    return col.Count;
                }
            }
            catch { }
            return 0;
        }

        public bool IsMultiSelectBanding()
        {
            int s = GetMultiSelectStateInt();
            return s == 1 || s == 2;
        }

        public bool IsGroupDraggingItems()
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null) return false;
                if (ms.IsGroupDragging) return true;
                int s = GetMultiSelectStateInt();
                return s == 4 || s == 5;
            }
            catch { return false; }
        }

        public bool IsPointerOverMultiSelectSurface()
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null || _msIsPointerOverDragSurfaceMethod == null) return false;
                var pos = VirtualBaseInput.VirtualPosition;
                int frame = Time.frameCount;
                if (_cachedSurfaceFrame == frame &&
                    Mathf.Abs(_cachedSurfacePos.x - pos.x) < 0.25f &&
                    Mathf.Abs(_cachedSurfacePos.y - pos.y) < 0.25f)
                {
                    return _cachedSurfaceResult;
                }
                _cachedSurfaceFrame = frame;
                _cachedSurfacePos = pos;
                _singleVec2Arg[0] = pos;
                _cachedSurfaceResult = (bool)_msIsPointerOverDragSurfaceMethod.Invoke(ms, _singleVec2Arg);
                return _cachedSurfaceResult;
            }
            catch { return false; }
        }

        public bool IsCursorOverMultiSelectedItem()
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null || !ms.HasSelection) return false;
                if (_msSelectedItemsField?.GetValue(ms) is not System.Collections.IList list || list.Count == 0) return false;

                var hovered = GetHoveredGameItem() as GameItemElement;
                if (hovered == null) return false;
                return list.Contains(hovered);
            }
            catch { return false; }
        }

        public bool TryStartGroupDrag()
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null || GetMultiSelectedCount() <= 0) return false;
                if (ms.IsGroupDragging) return true;

                Vector2 vPos = VirtualBaseInput.VirtualPosition;
                _msPressPosField?.SetValue(ms, new Vector3(vPos.x, vPos.y, 0f));
                _msStartGroupDragMethod?.Invoke(ms, null);
                SyncGroupDragVisualToCursor();
                return IsGroupDraggingItems();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryStartGroupDrag failed: {ex.Message}");
                return false;
            }
        }

        public void SyncGroupDragVisualToCursor()
        {
            try
            {
                if (!IsGroupDraggingItems()) return;
                var ms = ItemMultiSelectHandler.current;
                if (ms == null) return;
                _msMoveGhostsMethod?.Invoke(ms, null);
                _msUpdateDropTargetMethod?.Invoke(ms, null);
            }
            catch { }
        }

        public bool TryEndGroupDrag(bool cancelled)
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null) return false;
                if (!IsGroupDraggingItems()) return false;

                if (cancelled)
                {
                    _msRestoreGhostsMethod?.Invoke(ms, null);
                    _msClearDropTargetMethod?.Invoke(ms, null);
                    _msClearSelectionMethod?.Invoke(ms, null);
                    if (_msStateField != null)
                    {
                        _msStateField.SetValue(ms, Enum.ToObject(_msStateField.FieldType, 0));
                    }
                    ms.Cancel();
                    return true;
                }

                _msMoveGhostsMethod?.Invoke(ms, null);
                _msUpdateDropTargetMethod?.Invoke(ms, null);
                _msEndGroupDragMethod?.Invoke(ms, null);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryEndGroupDrag failed: {ex.Message}");
                return false;
            }
        }

        public bool CancelMultiSelectIfActive()
        {
            try
            {
                var ms = ItemMultiSelectHandler.current;
                if (ms == null) return false;
                int s = GetMultiSelectStateInt();
                if (s == 0 && !ms.HasSelection && GetMultiSelectedCount() == 0) return false;

                if (s == 5 || ms.IsGroupDragging)
                {
                    TryEndGroupDrag(cancelled: true);
                    return true;
                }

                ms.Cancel();
                _msClearDropTargetMethod?.Invoke(ms, null);
                _msClearSelectionMethod?.Invoke(ms, null);
                if (_msStateField != null)
                {
                    _msStateField.SetValue(ms, Enum.ToObject(_msStateField.FieldType, 0));
                }
                return true;
            }
            catch { return false; }
        }

        public static bool CanDragGameItem(GameItem? item)
        {
            if (item == null) return false;
            try
            {
                if (GeneralHelper.IsDisplayOnly(item)) return false;
                return item.MayRemove() && item.MaxNumRemove() > 0;
            }
            catch
            {
                return false;
            }
        }

        public bool IsHoveringItem()
        {
            try
            {
                if (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem)
                {
                    return true;
                }
                var hovered = GetHoveredGameItem();
                return CanDragGameItem(hovered);
            }
            catch { }
            return false;
        }

        public bool IsHoveringNonDraggableItem()
        {
            var hovered = GetHoveredGameItem();
            return hovered != null && !CanDragGameItem(hovered);
        }

        public bool IsHoldingItem()
        {
            try
            {
                return ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem;
            }
            catch { }
            return false;
        }

        public bool TryOpenOrActivateHoveredItem()
        {
            try
            {
                var hovered = GetHoveredGameItem();
                if (hovered == null) return false;

                var dch = ItemMouseDoubleClickHandler.current ?? UnityEngine.Object.FindObjectOfType<ItemMouseDoubleClickHandler>();
                if (dch == null) return false;

                Vector2 vPos = VirtualBaseInput.VirtualPosition;
                if (_clickActionMethod != null)
                {
                    _clickActionMethod.Invoke(dch, new object[] { hovered, vPos, true, true });
                    return true;
                }
                if (_doubleClickActionMethod != null)
                {
                    _doubleClickActionMethod.Invoke(dch, new object[] { hovered, vPos });
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryOpenOrActivateHoveredItem warning: {ex.Message}");
            }
            return false;
        }

        public void SyncDraggedItemVisualToCursor()
        {
            try
            {
                var dragHandler = ItemMouseDragHandler.current;
                if (dragHandler == null || !dragHandler.IsDraggingItem) return;

                var itemElem = (_dragGetCurrentItemMethod?.Invoke(dragHandler, null) as GameItemElement)
                               ?? (_dragCurrentItemField?.GetValue(dragHandler) as GameItemElement);
                if (itemElem != null && itemElem.fakeMiddle != null && itemElem.fakeMiddle.parent != null &&
                    itemElem.fakeMiddle.parent.rectTransform != null)
                {
                    Vector3 vScreen = new Vector3(VirtualBaseInput.VirtualPosition.x, VirtualBaseInput.VirtualPosition.y, 0f);
                    Vector2 localPos = itemElem.fakeMiddle.parent.rectTransform.InverseTransformPoint(vScreen);
                    itemElem.SetCenteredPosition(localPos.x, localPos.y);
                }
                _dragMoveMethod?.Invoke(dragHandler, new object[] { Vector3.zero });
            }
            catch { }
        }

        public bool TryStartDrag()
        {
            try
            {
                var dragHandler = ItemMouseDragHandler.current;
                if (dragHandler == null) return false;
                if (dragHandler.IsDraggingItem) return true;

                // 仅在单物抓取生效前清理残留框选/等待态，防止 ItemMultiSelectHandler (prio=1100) 反杀单物拖拽 (prio=1000)
                if (!IsGroupDraggingItems())
                {
                    CancelMultiSelectIfActive();
                }

                // 主动从当前虚拟光标下实时射线命中的可拖拽物体写入 currentItem / clickedKey
                var hovered = GetHoveredGameItem();
                if (hovered != null && CanDragGameItem(hovered) && _dragCurrentItemField != null && _dragCurrentItemField.FieldType.IsInstanceOfType(hovered))
                {
                    _dragCurrentItemField.SetValue(dragHandler, hovered);
                    _dragLastClickedPosField?.SetValue(dragHandler, new Vector3(VirtualBaseInput.VirtualPosition.x, VirtualBaseInput.VirtualPosition.y, 0f));
                    _dragLastClickedKeyField?.SetValue(dragHandler, KeyCode.Mouse0);
                }

                if (_dragCurrentItemField?.GetValue(dragHandler) == null)
                {
                    return false;
                }

                if (_dragStartMethod != null)
                {
                    _dragStartMethod.Invoke(dragHandler, null);
                    if (dragHandler.IsDraggingItem)
                    {
                        SyncDraggedItemVisualToCursor();
                        return true;
                    }
                    // 若 StartDrag 未进入拖拽态，清理预设字段避免残余状态误触发
                    _dragCurrentItemField?.SetValue(dragHandler, null);
                    _dragLastClickedKeyField?.SetValue(dragHandler, KeyCode.None);
                    return false;
                }
                return dragHandler.IsDraggingItem;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryStartDrag failed: {ex.Message}");
                return false;
            }
        }

        public bool TryEndDrag(bool cancelled)
        {
            try
            {
                if (ItemMouseDragHandler.current == null) return false;

                // 放置前将拖拽虚影精确对齐当前虚拟光标，并刷新一次原生 Drag(0) 射线检测，
                // 彻底解决因 Lerp 延迟或最后静止帧未触发 MouseMove 导致的红框/交易台落格失败
                if (!cancelled && ItemMouseDragHandler.current.IsDraggingItem)
                {
                    var itemElem = (_dragGetCurrentItemMethod?.Invoke(ItemMouseDragHandler.current, null) as GameItemElement)
                                   ?? (_dragCurrentItemField?.GetValue(ItemMouseDragHandler.current) as GameItemElement);
                    if (itemElem != null && itemElem.fakeMiddle != null && itemElem.fakeMiddle.parent != null &&
                        itemElem.fakeMiddle.parent.rectTransform != null)
                    {
                        Vector3 vScreen = new Vector3(VirtualBaseInput.VirtualPosition.x, VirtualBaseInput.VirtualPosition.y, 0f);
                        Vector2 localPos = itemElem.fakeMiddle.parent.rectTransform.InverseTransformPoint(vScreen);
                        itemElem.SetCenteredPosition(localPos.x, localPos.y);
                    }
                    _dragMoveMethod?.Invoke(ItemMouseDragHandler.current, new object[] { Vector3.zero });
                }

                if (_dragEndMethod != null)
                {
                    var parameters = _dragEndMethod.GetParameters();
                    if (parameters.Length == 1 && parameters[0].ParameterType == typeof(bool))
                    {
                        _dragEndMethod.Invoke(ItemMouseDragHandler.current, new object[] { cancelled });
                        return true;
                    }
                    _dragEndMethod.Invoke(ItemMouseDragHandler.current, null);
                    return true;
                }
                if (cancelled) CancelHeldItem();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryEndDrag failed: {ex.Message}");
                return false;
            }
        }

        public void RotateHeldItemCW()
        {
            try
            {
                if (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem)
                {
                    var itemElem = _dragGetCurrentItemMethod?.Invoke(ItemMouseDragHandler.current, null) as GameItemElement;
                    if (itemElem == null && _dragCurrentItemField != null)
                    {
                        itemElem = _dragCurrentItemField.GetValue(ItemMouseDragHandler.current) as GameItemElement;
                    }
                    if (itemElem != null)
                    {
                        itemElem.RotCW();
                        Debug.Log("[GamepadAccess] Action=RotateCW; item rotated.");
                    }
                    else
                    {
                        Debug.LogWarning("[GamepadAccess] Rotate failed: native drag item is unavailable.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] RotateHeldItemCW error: {ex.Message}");
            }
        }

        public void RotateHeldItemCCW()
        {
            try
            {
                if (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem)
                {
                    var itemElem = _dragGetCurrentItemMethod?.Invoke(ItemMouseDragHandler.current, null) as GameItemElement;
                    if (itemElem == null && _dragCurrentItemField != null)
                    {
                        itemElem = _dragCurrentItemField.GetValue(ItemMouseDragHandler.current) as GameItemElement;
                    }
                    if (itemElem != null)
                    {
                        itemElem.RotCCW();
                        Debug.Log("[GamepadAccess] Action=RotateCCW; item rotated.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] RotateHeldItemCCW error: {ex.Message}");
            }
        }

        public void FlipHeldItem()
        {
            try
            {
                if (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem)
                {
                    var itemElem = _dragGetCurrentItemMethod?.Invoke(ItemMouseDragHandler.current, null) as GameItemElement;
                    if (itemElem == null && _dragCurrentItemField != null)
                    {
                        itemElem = _dragCurrentItemField.GetValue(ItemMouseDragHandler.current) as GameItemElement;
                    }
                    if (itemElem != null)
                    {
                        itemElem.FlipX();
                        Debug.Log("[GamepadAccess] Action=FlipX; item flipped.");
                    }
                    else
                    {
                        Debug.LogWarning("[GamepadAccess] Flip failed: native drag item is unavailable.");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] FlipHeldItem error: {ex.Message}");
            }
        }

        public void CancelHeldItem()
        {
            try
            {
                if (ItemMouseDragHandler.current != null && _dragAbortMethod != null)
                {
                    _dragAbortMethod.Invoke(ItemMouseDragHandler.current, null);
                    return;
                }
                if (ItemMouseDragHandler.current != null)
                {
                    ItemMouseDragHandler.current.Cancel();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] CancelHeldItem error: {ex.Message}");
            }
        }

        public void PrevStoragePage()
        {
            try
            {
                // 模拟上一页
            }
            catch { }
        }

        public void NextStoragePage()
        {
            try
            {
                // 模拟下一页
            }
            catch { }
        }

        private static Vector2D? GetWindowScreenCenter(PixelWindow? win)
        {
            try
            {
                if (win == null || !win.IsVisible()) return null;
                var rt = win.rectTransform ?? win.handler?.rectTransform;
                if (rt == null) return null;
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                Vector3 center = (corners[0] + corners[2]) * 0.5f;
                var canvas = rt.GetComponentInParent<Canvas>();
                Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    ? (canvas.worldCamera ?? Camera.main)
                    : null;
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, center);
                return new Vector2D(Mathf.Clamp(sp.x, 12f, Screen.width - 12f), Mathf.Clamp(sp.y, 12f, Screen.height - 12f));
            }
            catch { return null; }
        }

        public Vector2D? GetAnchorPosition(StoreAnchor anchor)
        {
            try
            {
                var emp = EmporiumEntry.Instance;
                switch (anchor)
                {
                    case StoreAnchor.MainStorage:
                        if (emp != null)
                        {
                            // 注意：禁止对已经停靠在底部的 invWindow 调用 PixelWindow.Show()，
                            // 因为 Show() 内部会执行 EnsureFloatingDock + DockAnchorOffset 将主存放区拽到左上角！
                            var p = GetWindowScreenCenter(emp.invWindow);
                            if (p.HasValue) return p;
                        }
                        return new Vector2D(Screen.width * 0.50f, Screen.height * 0.19f);

                    case StoreAnchor.Counter:
                        if (emp != null)
                        {
                            var frontPos = GetWindowScreenCenter(emp.frontInvWindow);
                            if (frontPos.HasValue) return frontPos;
                            var backPos = GetWindowScreenCenter(emp.backInvWindow);
                            if (backPos.HasValue) return backPos;
                        }
                        return new Vector2D(Screen.width * 0.50f, Screen.height * 0.54f);

                    case StoreAnchor.Storage:
                        if (emp != null)
                        {
                            var scPos = GetWindowScreenCenter(emp.showcaseWindow);
                            if (scPos.HasValue) return scPos;
                            var leftPos = GetWindowScreenCenter(emp.bazarLeftInvWindow);
                            if (leftPos.HasValue) return leftPos;
                        }
                        return new Vector2D(Screen.width * 0.72f, Screen.height * 0.54f);

                    case StoreAnchor.Machines:
                        if (emp != null)
                        {
                            var cpPos = GetWindowScreenCenter(emp.cassettePlayerWindow);
                            if (cpPos.HasValue) return cpPos;
                        }
                        return new Vector2D(Screen.width * 0.76f, Screen.height * 0.23f);

                    case StoreAnchor.Trashcan:
                        if (emp != null)
                        {
                            var trashWin = emp.trashInvWindow ?? emp.trashcan?.contentWindow;
                            if (trashWin != null)
                            {
                                if (!trashWin.IsVisible()) trashWin.Show();
                                var tPos = GetWindowScreenCenter(trashWin);
                                if (tPos.HasValue) return tPos;
                            }
                        }
                        return new Vector2D(Screen.width * 0.21f, Screen.height * 0.24f);

                    case StoreAnchor.Tablet:
                        var tablet = UnityEngine.Object.FindObjectOfType<StoreTablet>();
                        if (tablet != null)
                        {
                            Vector3 sp = RectTransformUtility.WorldToScreenPoint(Camera.main, tablet.transform.position);
                            return new Vector2D(sp.x, sp.y);
                        }
                        if (emp != null)
                        {
                            var docPos = GetWindowScreenCenter(emp.docInvWindow);
                            if (docPos.HasValue) return docPos;
                        }
                        return new Vector2D(Screen.width * 0.75f, Screen.height * 0.45f);

                    case StoreAnchor.Facilities:
                        Component? comp = (Component?)UnityEngine.Object.FindObjectOfType<StorePhoneObject>()
                                       ?? (Component?)UnityEngine.Object.FindObjectOfType<StoreShutterButton>()
                                       ?? (Component?)UnityEngine.Object.FindObjectOfType<StoreDoor>();
                        if (comp != null)
                        {
                            Vector3 sp = RectTransformUtility.WorldToScreenPoint(Camera.main, comp.transform.position);
                            return new Vector2D(sp.x, sp.y);
                        }
                        return null;
                }
            }
            catch { }

            return null;
        }

        public void ToggleMagnifyingMode()
        {
            try
            {
                var ui = StoreUIManager.Instance;
                if (ui == null) return;
                if (ui.isMagnifyingMode)
                {
                    ui.ExitMagnifyingMode();
                }
                else
                {
                    ui.EnterMagnifyingMode();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] ToggleMagnifyingMode warning: {ex.Message}");
            }
        }

        public bool TryOpenSortMenuAtCursor()
        {
            try
            {
                var ctx = ItemContextHandler.current ?? UnityEngine.Object.FindObjectOfType<ItemContextHandler>();
                if (ctx == null) return false;
                if (EmporiumOption.SortMenuDisabled) return false;

                Vector2 vPos = VirtualBaseInput.VirtualPosition;

                // 1. 优先尝试原生 TryOpenSortMenu（空格子直接生效）
                if (_ctxTryOpenSortMenuMethod != null && _ctxTryOpenSortMenuMethod.Invoke(ctx, new object[] { vPos }) is bool opened && opened)
                {
                    return true;
                }

                // 2. 若光标正压在某件物品上导致 RaycastElement<GameGridInventory> 命不中格子，则沿树向上追溯所属网格并直接呼出整理菜单
                var grid = RenderHandler.RaycastFindParentElement<GameGridInventory>(vPos, null);
                if (grid == null || !InventorySortHelper.MaySort(grid))
                {
                    return false;
                }

                if (InputActionManager.current != null)
                {
                    _inputActionResetAfterMethod?.Invoke(InputActionManager.current, new object[] { ctx });
                }

                (_ctxContextWindowField?.GetValue(ctx) as PixelWindow)?.Hide();
                _ctxCurrentItemField?.SetValue(ctx, null);
                _ctxCurrentInventoryField?.SetValue(ctx, grid);
                _ctxCanSortField?.SetValue(ctx, InventorySortHelper.CanSort(grid));
                _ctxCanUndoSortField?.SetValue(ctx, InventorySortHelper.CanUndo(grid));

                _ctxUpdateSortColorMethod?.Invoke(ctx, new object?[] { null });
                _ctxEqualizeSortWidthMethod?.Invoke(ctx, null);

                var sortWin = _ctxSortWindowField?.GetValue(ctx) as PixelWindow;
                if (sortWin != null)
                {
                    Vector2 trans = _ctxTranslationField != null ? (Vector2)_ctxTranslationField.GetValue(ctx) : Vector2.zero;
                    sortWin.Validate();
                    sortWin.Show(vPos, trans, false);
                    _ctxDelayFrameField?.SetValue(ctx, true);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryOpenSortMenuAtCursor warning: {ex.Message}");
            }
            return false;
        }

        public bool IsContextOrSortMenuOpen()
        {
            try
            {
                var ctx = ItemContextHandler.current;
                if (ctx == null) return false;
                var sortWin = _ctxSortWindowField?.GetValue(ctx) as PixelWindow;
                var ctxWin = _ctxContextWindowField?.GetValue(ctx) as PixelWindow;
                return (sortWin != null && sortWin.IsVisible()) || (ctxWin != null && ctxWin.IsVisible());
            }
            catch { return false; }
        }

        public bool CloseContextOrSortMenusIfOpen()
        {
            try
            {
                var ctx = ItemContextHandler.current;
                if (ctx == null) return false;
                var sortWin = _ctxSortWindowField?.GetValue(ctx) as PixelWindow;
                var ctxWin = _ctxContextWindowField?.GetValue(ctx) as PixelWindow;
                bool closed = false;
                if (sortWin != null && sortWin.IsVisible())
                {
                    sortWin.Hide();
                    closed = true;
                }
                if (ctxWin != null && ctxWin.IsVisible())
                {
                    ctxWin.Hide();
                    closed = true;
                }
                return closed;
            }
            catch { return false; }
        }

        public bool TryAdvanceDialogueOrNegotiate()
        {
            try
            {
                bool didAdvance = false;
                if (DialogUIManager.Instance != null)
                {
                    DialogUIManager.Instance.OnAdvancePressed();
                    didAdvance = true;
                }
                if (DialoguePhoneUIManager.Instance != null)
                {
                    DialoguePhoneUIManager.Instance.OnAdvancePressed();
                    didAdvance = true;
                }
                return didAdvance;
            }
            catch { return false; }
        }

        public Vector2D? FindNearestSmartSnapTarget(Vector2D cursorPos, float maxRadius = 260f)
        {
            Vector2D? best = null;
            float bestDistSqr = maxRadius * maxRadius;

            try
            {
                // 1. 优先匹配当前可交互的 GameItem（便于桌面/存放区一键吸附抓取）
                var rh = RenderHandler.current;
                GameObject? root = rh != null ? rh.windowUICanvasObject : null;
                var nodes = root != null
                    ? root.GetComponentsInChildren<TreeNodeRender>(false)
                    : UnityEngine.Object.FindObjectsOfType<TreeNodeRender>(false);

                for (int i = 0; i < nodes.Length; i++)
                {
                    var tnr = nodes[i];
                    if (tnr == null || !tnr.gameObject.activeInHierarchy || tnr.rectTransform == null) continue;
                    if (tnr.element is not GameItem) continue;

                    Vector2 sp = GetRenderHitboxScreenCenter(tnr);
                    float dx = sp.x - cursorPos.X;
                    float dy = sp.y - cursorPos.Y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 > 9f && d2 < bestDistSqr)
                    {
                        bestDistSqr = d2;
                        best = new Vector2D(sp.x, sp.y);
                    }
                }
            }
            catch { }

            return best;
        }

        public List<SnapTarget> CollectSnapTargets(Vector2D cursorCenter, float searchRadius)
        {
            var targets = new List<SnapTarget>();
            try
            {
                var selectables = Selectable.allSelectablesArray;
                if (selectables != null)
                {
                    float sqrRadius = searchRadius * searchRadius;
                    for (int i = 0; i < selectables.Length; i++)
                    {
                        var btn = selectables[i];
                        if (btn != null && btn.isActiveAndEnabled && btn.interactable)
                        {
                            var rt = btn.transform as RectTransform;
                            if (rt != null)
                            {
                                Canvas? canvas = btn.GetComponentInParent<Canvas>();
                                Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
                                Vector3 screenPoint = RectTransformUtility.WorldToScreenPoint(cam, rt.position);
                                float dx = screenPoint.x - cursorCenter.X;
                                float dy = screenPoint.y - cursorCenter.Y;
                                if (dx * dx + dy * dy <= sqrRadius)
                                {
                                    targets.Add(new SnapTarget(btn.name, new Vector2D(screenPoint.x, screenPoint.y), 32f, 1.0f));
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return targets;
        }

        public static Vector2 GetRenderHitboxScreenCenter(TreeNodeRender tr)
        {
            var graphics = tr.GetComponentsInChildren<Graphic>(false);
            for (int i = 0; i < graphics.Length; i++)
            {
                var g = graphics[i];
                if (g == null || !g.raycastTarget || g.rectTransform == null) continue;
                var r = g.rectTransform.rect;
                if (r.width < 4f || r.height < 4f) continue;

                var corners = new Vector3[4];
                g.rectTransform.GetWorldCorners(corners);
                Vector3 center = (corners[0] + corners[2]) * 0.5f;
                var canvas = g.GetComponentInParent<Canvas>();
                Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? (canvas.worldCamera ?? Camera.main) : null;
                return RectTransformUtility.WorldToScreenPoint(cam, center);
            }

            if (tr.rectTransform != null)
            {
                var corners = new Vector3[4];
                tr.rectTransform.GetWorldCorners(corners);
                Vector3 center = (corners[0] + corners[2]) * 0.5f;
                var canvas = tr.GetComponentInParent<Canvas>();
                Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? (canvas.worldCamera ?? Camera.main) : null;
                return RectTransformUtility.WorldToScreenPoint(cam, center);
            }
            return Vector2.zero;
        }

        private static readonly MethodInfo? _bellCanUseHotkeyMethod =
            typeof(StoreBell).GetMethod("CanUseHotkey", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? _bellInteractableField =
            typeof(StoreBell).GetField("interactable", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? _shutterLockFlagField =
            typeof(PlayerStore).GetField("lockShutterButtonFlag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? _bellLockFlagField =
            typeof(PlayerStore).GetField("lockNextBellFlag", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private EscapeUIManager? _cachedEscapeUI;
        private float _nextEscapeScanTime = -10f;

        private EscapeUIManager? GetCachedEscapeUI()
        {
            if (_cachedEscapeUI != null) return _cachedEscapeUI;
            if (Time.unscaledTime >= _nextEscapeScanTime)
            {
                _nextEscapeScanTime = Time.unscaledTime + 2.0f;
                _cachedEscapeUI = UnityEngine.Object.FindObjectOfType<EscapeUIManager>();
            }
            return _cachedEscapeUI;
        }

        public bool IsOptionsOpen()
        {
            try { return GameOptionUIManager.Instance != null && GameOptionUIManager.Instance.IsOpen; }
            catch { return false; }
        }

        public bool IsPriorityConfirmOrEscapeOpen()
        {
            try
            {
                if (GenericConfirmationUIManager.Instance != null && GenericConfirmationUIManager.Instance.panel != null &&
                    GenericConfirmationUIManager.Instance.panel.activeInHierarchy)
                    return true;
                if (StoreUIManager.Instance != null)
                {
                    if (StoreUIManager.Instance.closeShutterConfirmationPanel != null &&
                        StoreUIManager.Instance.closeShutterConfirmationPanel.activeInHierarchy)
                        return true;
                    if (StoreUIManager.Instance.confirmPanelUIManager != null &&
                        StoreUIManager.Instance.confirmPanelUIManager.panel != null &&
                        StoreUIManager.Instance.confirmPanelUIManager.panel.activeInHierarchy)
                        return true;
                }
                var esc = GetCachedEscapeUI();
                if (esc != null && esc.menuPanel != null && esc.menuPanel.activeInHierarchy)
                    return true;
            }
            catch { }
            return false;
        }

        public bool IsMagnifyingMode()
        {
            try { return StoreUIManager.Instance != null && StoreUIManager.Instance.isMagnifyingMode; }
            catch { return false; }
        }

        public bool TryToggleMagnifyZoom()
        {
            try
            {
                var ui = StoreUIManager.Instance;
                if (ui == null || !ui.isMagnifyingMode) return false;
                ui.ToggleMagnifyZoom();
                return true;
            }
            catch { return false; }
        }

        public bool ExitMagnifyingModeIfActive()
        {
            try
            {
                var ui = StoreUIManager.Instance;
                if (ui == null || !ui.isMagnifyingMode) return false;
                ui.ExitMagnifyingMode();
                return true;
            }
            catch { return false; }
        }

        public bool IsNegotiationTabletOpen()
        {
            try
            {
                if (NegociationUIManager.Instance != null && NegociationUIManager.Instance.IsOpen) return true;
                if (BargainUIManager.Instance != null && BargainUIManager.Instance.IsOpen) return true;
            }
            catch { }
            return false;
        }

        public bool IsDialogueChoice()
        {
            try { return DialogUIManager.Instance != null && DialogUIManager.Instance.IsChoice(); }
            catch { return false; }
        }

        public bool IsDialogueActive()
        {
            try
            {
                if (DialogUIManager.Instance != null &&
                    (DialogUIManager.Instance.currentDialog != null ||
                     DialogUIManager.Instance.isConversationActiveFlag > 0 ||
                     DialogUIManager.Instance.isWaitingForManualAdvance))
                    return true;
                if (DialoguePhoneUIManager.Instance != null && DialoguePhoneUIManager.Instance.currentDialog != null)
                    return true;
            }
            catch { }
            return false;
        }

        public bool IsPointerBlockingGameWorld(Vector2 screenPos)
        {
            try
            {
                if (IsOptionsOpen() || IsPriorityConfirmOrEscapeOpen() || IsContextOrSortMenuOpen())
                    return true;

                if (EndOfDayUIManager.Instance != null && EndOfDayUIManager.Instance.IsOpen)
                    return true;
                if (PhoneUIManager.Instance != null && PhoneUIManager.Instance.phonePanel != null &&
                    PhoneUIManager.Instance.phonePanel.activeInHierarchy)
                    return true;
                if (NotebookUIManager.Instance != null && NotebookUIManager.Instance.panelObject != null &&
                    NotebookUIManager.Instance.panelObject.activeInHierarchy)
                    return true;
                if (ClienteleUIManager.Instance != null && ClienteleUIManager.Instance.panel != null &&
                    ClienteleUIManager.Instance.panel.activeInHierarchy)
                    return true;
                if (MapUIManager.Instance != null && MapUIManager.Instance.mapPanel != null &&
                    MapUIManager.Instance.mapPanel.activeInHierarchy)
                    return true;

                var hits = GetRayHitsAt(screenPos);
                for (int i = 0; i < hits.Count; i++)
                {
                    var go = hits[i].gameObject;
                    if (go == null) continue;

                    var sel = go.GetComponentInParent<Selectable>();
                    if (sel != null && sel.isActiveAndEnabled && sel.interactable) return true;

                    if (NegociationUIManager.Instance != null && NegociationUIManager.Instance.IsOpen &&
                        NegociationUIManager.Instance.uiObject != null &&
                        go.transform.IsChildOf(NegociationUIManager.Instance.uiObject.transform))
                        return true;

                    if (BargainUIManager.Instance != null && BargainUIManager.Instance.IsOpen &&
                        BargainUIManager.Instance.uiObject != null &&
                        go.transform.IsChildOf(BargainUIManager.Instance.uiObject.transform))
                        return true;
                }
            }
            catch { }
            return false;
        }

        public bool IsPointerOverUISelectable(Vector2 screenPos)
        {
            try
            {
                var hits = GetRayHitsAt(screenPos);
                for (int i = 0; i < hits.Count; i++)
                {
                    var go = hits[i].gameObject;
                    if (go == null) continue;
                    var sel = go.GetComponentInParent<Selectable>();
                    if (sel != null && sel.isActiveAndEnabled && sel.interactable) return true;
                }
            }
            catch { }
            return false;
        }

        public bool TryNegotiationCycleOffer(int delta)
        {
            try
            {
                var neg = NegociationUIManager.Instance;
                if (neg == null || !neg.IsOpen) return false;
                var client = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
                if (client != null && client.barterOffer != null && client.barterOffer.UseOfferSets())
                {
                    if (delta < 0) neg.OnLeftArrowButtonClick();
                    else neg.OnRightArrowButtonClick();
                    return true;
                }
                var pageMethod = delta < 0 ? _negStockPagePrevMethod : _negStockPageNextMethod;
                if (pageMethod != null)
                {
                    pageMethod.Invoke(neg, null);
                    return true;
                }
                return false;
            }
            catch { return false; }
        }

        public bool TryNegotiationCycleStockPage(int delta)
        {
            try
            {
                var neg = NegociationUIManager.Instance;
                if (neg == null || !neg.IsOpen) return false;
                var pageMethod = delta < 0 ? _negStockPagePrevMethod : _negStockPageNextMethod;
                if (pageMethod != null)
                {
                    pageMethod.Invoke(neg, null);
                    return true;
                }
                return false;
            }
            catch { return false; }
        }

        public bool TryNegotiationInterrogate()
        {
            try
            {
                var neg = NegociationUIManager.Instance;
                if (neg == null || !neg.IsOpen) return false;
                neg.OnInterogationButtonClick();
                return true;
            }
            catch { return false; }
        }

        public bool TryNegotiationToggleBargain()
        {
            try
            {
                if (!IsNegotiationTabletOpen()) return false;
                if (BargainUIManager.Instance != null &&
                    (BargainUIManager.Instance.IsOpen || PlayerStore.Instance?.currentClientInstance != null))
                {
                    BargainUIManager.Instance.ToggleUI();
                    return true;
                }
                if (NegociationUIManager.Instance != null)
                {
                    NegociationUIManager.Instance.OnGlasseButtonClick();
                    return true;
                }
            }
            catch { }
            return false;
        }

        public bool TryCloseTopVanillaSubPanel()
        {
            try
            {
                if (BargainUIManager.Instance != null && BargainUIManager.Instance.IsOpen)
                {
                    BargainUIManager.Instance.CloseUI();
                    return true;
                }
                if (NegociationUIManager.Instance != null && NegociationUIManager.Instance.IsOpen)
                {
                    NegociationUIManager.Instance.CloseUI();
                    return true;
                }
                if (PhoneUIManager.Instance != null && PhoneUIManager.Instance.phonePanel != null &&
                    PhoneUIManager.Instance.phonePanel.activeInHierarchy)
                {
                    PhoneUIManager.Instance.CloseUI();
                    return true;
                }
                if (NotebookUIManager.Instance != null && NotebookUIManager.Instance.panelObject != null &&
                    NotebookUIManager.Instance.panelObject.activeInHierarchy)
                {
                    NotebookUIManager.Instance.CloseUI();
                    return true;
                }
                if (ClienteleUIManager.Instance != null && ClienteleUIManager.Instance.panel != null &&
                    ClienteleUIManager.Instance.panel.activeInHierarchy)
                {
                    ClienteleUIManager.Instance.CloseUI();
                    return true;
                }
                if (EndOfDayUIManager.Instance != null && EndOfDayUIManager.Instance.IsOpen)
                {
                    EndOfDayUIManager.Instance.CloseUI(false);
                    return true;
                }
            }
            catch { }
            return false;
        }

        public bool IsBlockingShopModalOpen()
        {
            try
            {
                if (Interactable.isPaused) return true;
                if (GameOptionUIManager.Instance != null && GameOptionUIManager.Instance.IsOpen) return true;
                if (IsContextOrSortMenuOpen()) return true;
                if (MapUIManager.Instance != null && (MapUIManager.Instance.isOutside || (MapUIManager.Instance.mapPanel != null && MapUIManager.Instance.mapPanel.activeInHierarchy))) return true;
                if (NegociationUIManager.Instance != null && NegociationUIManager.Instance.IsOpen) return true;
                if (BargainUIManager.Instance != null && BargainUIManager.Instance.IsOpen) return true;
                if (EndOfDayUIManager.Instance != null && EndOfDayUIManager.Instance.IsOpen) return true;
                if (ClienteleUIManager.Instance != null && ClienteleUIManager.Instance.panel != null &&
                    ClienteleUIManager.Instance.panel.activeInHierarchy)
                    return true;
                if (PhoneUIManager.Instance != null && PhoneUIManager.Instance.phonePanel != null &&
                    PhoneUIManager.Instance.phonePanel.activeInHierarchy)
                    return true;
                if (NotebookUIManager.Instance != null && NotebookUIManager.Instance.panelObject != null &&
                    NotebookUIManager.Instance.panelObject.activeInHierarchy)
                    return true;
                if (GenericConfirmationUIManager.Instance != null && GenericConfirmationUIManager.Instance.panel != null &&
                    GenericConfirmationUIManager.Instance.panel.activeInHierarchy)
                    return true;
                if (StoreUIManager.Instance != null)
                {
                    if (StoreUIManager.Instance.closeShutterConfirmationPanel != null &&
                        StoreUIManager.Instance.closeShutterConfirmationPanel.activeInHierarchy)
                        return true;
                    if (StoreUIManager.Instance.confirmPanelUIManager != null &&
                        StoreUIManager.Instance.confirmPanelUIManager.panel != null &&
                        StoreUIManager.Instance.confirmPanelUIManager.panel.activeInHierarchy)
                        return true;
                }
                var esc = GetCachedEscapeUI();
                if (esc != null && esc.menuPanel != null && esc.menuPanel.activeInHierarchy)
                    return true;
                if (DialogUIManager.Instance != null && DialogUIManager.Instance.IsChoice())
                    return true;
                if (DialoguePhoneUIManager.Instance != null && DialoguePhoneUIManager.Instance.currentDialog != null)
                    return true;
            }
            catch { }
            return false;
        }

        public bool TryCallNextCustomerOrRingBell()
        {
            try
            {
                if (Interactable.isPaused || IsBlockingShopModalOpen()) return false;
                var bell = UnityEngine.Object.FindObjectOfType<StoreBell>();
                if (bell == null || !bell.gameObject.activeInHierarchy) return false;

                if (_bellCanUseHotkeyMethod != null && !(bool)_bellCanUseHotkeyMethod.Invoke(bell, null))
                    return false;

                var ps = PlayerStore.Instance;
                if (ps != null && _bellLockFlagField != null && Convert.ToInt32(_bellLockFlagField.GetValue(ps)) > 0)
                    return false;

                if (_bellInteractableField?.GetValue(bell) is Interactable inter && !inter.isAvailable)
                    return false;

                bell.RingBell();
                Debug.Log("[GamepadAccess] ShopShortcut=CallNextCustomer (RingBell).");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryCallNextCustomerOrRingBell warning: {ex.Message}");
                return false;
            }
        }

        public bool TryToggleStoreShutter() => TryToggleStoreShutter(out _);

        public bool TryToggleStoreShutter(out string? blockedMessage)
        {
            blockedMessage = null;
            try
            {
                if (Interactable.isPaused || IsBlockingShopModalOpen()) return false;
                var ps = PlayerStore.Instance;
                var btn = StoreShutterButton.Instance ?? UnityEngine.Object.FindObjectOfType<StoreShutterButton>();
                if (ps == null || btn == null || !btn.gameObject.activeInHierarchy) return false;

                bool lockedFlag = (_shutterLockFlagField != null && Convert.ToInt32(_shutterLockFlagField.GetValue(ps)) > 0)
                                  || ps.isClientBeingArrested || ps.isHandlingShootout;

                bool canToggle = !lockedFlag &&
                                 ((ps.storeState == PlayerStore.StoreState.MORNING && ps.CanStartDay()) ||
                                  (ps.storeState == PlayerStore.StoreState.OPEN && ps.CanEndDay()));

                if (!canToggle)
                {
                    string tip = string.Empty;
                    try { tip = btn.GetTooltip() ?? string.Empty; } catch { }
                    if (string.IsNullOrWhiteSpace(tip))
                    {
                        tip = LocHelper.GetLocalizedUI("inte_shutter_cant");
                    }
                    if (string.IsNullOrWhiteSpace(tip) || tip == "inte_shutter_cant")
                    {
                        tip = ModEntry.IsChinese
                            ? "当前尚有未结束的交易或重要访客，暂时无法关闭卷帘门"
                            : "Cannot close the shutter while a customer or transaction is active.";
                    }
                    blockedMessage = tip;
                    try { StoreUIManager.Instance?.Notify(tip, "sec"); } catch { }
                    Debug.Log($"[GamepadAccess] ShopShortcut=ToggleShutterBlocked: {tip}");
                    return false;
                }

                btn.OnClick();
                Debug.Log($"[GamepadAccess] ShopShortcut=ToggleShutter (prevState={ps.storeState}).");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryToggleStoreShutter warning: {ex.Message}");
                return false;
            }
        }

        public bool TryToggleNegotiationTablet()
        {
            try
            {
                if (Interactable.isPaused) return false;
                var neg = NegociationUIManager.Instance;
                if (neg != null)
                {
                    TutorialUIManager.Instance?.BuyTabletOpened();
                    neg.ToggleUI();
                    Debug.Log("[GamepadAccess] ShopShortcut=ToggleTablet.");
                    return true;
                }
                var tablet = UnityEngine.Object.FindObjectOfType<StoreTablet>();
                if (tablet != null && tablet.gameObject.activeInHierarchy)
                {
                    tablet.OnClick();
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryToggleNegotiationTablet warning: {ex.Message}");
            }
            return false;
        }

        public bool TryQuickTransferCounterAll()
        {
            try
            {
                if (Interactable.isPaused || IsBlockingShopModalOpen()) return false;
                var transferBtn = UnityEngine.Object.FindObjectOfType<StoreTransferButton>();
                if (transferBtn != null && transferBtn.gameObject.activeInHierarchy)
                {
                    transferBtn.OnClick();
                    Debug.Log("[GamepadAccess] ShopShortcut=TransferCounterAll.");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryQuickTransferCounterAll warning: {ex.Message}");
            }
            return false;
        }

        public bool TryQuickTransferHoveredItem(bool toShowcase)
        {
            try
            {
                if (Interactable.isPaused || IsBlockingShopModalOpen()) return false;
                var emp = EmporiumEntry.Instance;
                if (emp == null) return false;

                if (GetHoveredGameItem() is not GameItemElement hovered || !CanDragGameItem(hovered) || hovered.handler == null) return false;

                PixelWindow? parentWin = hovered.handler.FindParentWindow();
                if (parentWin == null) return false;

                bool CanInsertWin(PixelWindow? win) =>
                    win != null && win.IsVisible() && (win.childElement is not GameInventory inv || GeneralHelper.MayPlayerInsertInto(inv));

                PixelWindow? target = null;
                if (toShowcase)
                {
                    if (parentWin == emp.showcaseWindow)
                    {
                        target = emp.invWindow;
                    }
                    else if (CanInsertWin(emp.showcaseWindow))
                    {
                        target = emp.showcaseWindow;
                    }
                }
                else
                {
                    if (parentWin == emp.invWindow)
                    {
                        if (CanInsertWin(emp.backInvWindow))
                            target = emp.backInvWindow;
                        else if (CanInsertWin(emp.frontInvWindow))
                            target = emp.frontInvWindow;
                        else if (CanInsertWin(emp.showcaseWindow))
                            target = emp.showcaseWindow;
                    }
                    else
                    {
                        target = (MapUIManager.Instance != null && MapUIManager.Instance.isOutside && emp.afterhourWindow != null && emp.afterhourWindow.IsVisible())
                            ? emp.afterhourWindow
                            : emp.invWindow;
                    }
                }

                if (target == null || target == parentWin || !CanInsertWin(target)) return false;

                int accepted = GraphUtils.TryAcceptOnce(target, hovered, -1);
                if (accepted > 0)
                {
                    AudioManager.Instance?.TryPlayOne(new[] { hovered.soundDragEnd, hovered.soundDragStart });
                    Debug.Log($"[GamepadAccess] ShopShortcut=QuickTransfer item={hovered.name} toShowcase={toShowcase} count={accepted}");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GamepadAccess] TryQuickTransferHoveredItem warning: {ex.Message}");
            }
            return false;
        }

        public List<NavNode> CollectNavNodes()
        {
            var nodes = new List<NavNode>();
            try
            {
                // 1. 若原版整理菜单或物品右键菜单正打开，优先收集其中的所有 RichTextElement 选项按钮供十字键步进
                var ctx = ItemContextHandler.current;
                if (ctx != null)
                {
                    var sortWin = _ctxSortWindowField?.GetValue(ctx) as PixelWindow;
                    var ctxWin = _ctxContextWindowField?.GetValue(ctx) as PixelWindow;
                    PixelWindow? activePopup = (sortWin != null && sortWin.IsVisible()) ? sortWin
                                             : (ctxWin != null && ctxWin.IsVisible()) ? ctxWin
                                             : null;
                    if (activePopup != null && activePopup.handler != null)
                    {
                        var children = activePopup.handler.GetComponentsInChildren<TreeNodeRender>(false);
                        for (int i = 0; i < children.Length; i++)
                        {
                            var tr = children[i];
                            if (tr == null || tr.rectTransform == null || !tr.gameObject.activeInHierarchy) continue;
                            if (tr.element is RichTextElement)
                            {
                                var corners = new Vector3[4];
                                tr.rectTransform.GetWorldCorners(corners);
                                Vector3 center = (corners[0] + corners[2]) * 0.5f;
                                var canvas = tr.GetComponentInParent<Canvas>();
                                Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? (canvas.worldCamera ?? Camera.main) : null;
                                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, center);
                                nodes.Add(new NavNode(tr.name, sp.x, sp.y));
                            }
                        }
                        if (nodes.Count > 0) return nodes;
                    }
                }

                // 2. 收集全部有效 uGUI Selectable
                var selectables = Selectable.allSelectablesArray;
                if (selectables != null)
                {
                    for (int i = 0; i < selectables.Length; i++)
                    {
                        var s = selectables[i];
                        if (s != null && s.isActiveAndEnabled && s.interactable)
                        {
                            var rt = s.transform as RectTransform;
                            if (rt != null)
                            {
                                Canvas? canvas = s.GetComponentInParent<Canvas>();
                                Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
                                Vector3 screenPoint = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
                                nodes.Add(new NavNode(s.name, screenPoint.x, screenPoint.y));
                            }
                        }
                    }
                }

                // 3. 在店面经营时附加可见物品中心，支持十字键在桌面/网格物品之间跳转
                if (IsInGame)
                {
                    var rh = RenderHandler.current;
                    GameObject? root = rh != null ? rh.windowUICanvasObject : null;
                    var tnrs = root != null
                        ? root.GetComponentsInChildren<TreeNodeRender>(false)
                        : UnityEngine.Object.FindObjectsOfType<TreeNodeRender>(false);
                    for (int i = 0; i < tnrs.Length; i++)
                    {
                        var tr = tnrs[i];
                        if (tr == null || !tr.gameObject.activeInHierarchy || tr.rectTransform == null) continue;
                        if (tr.element is GameItem)
                        {
                            Vector2 sp = GetRenderHitboxScreenCenter(tr);
                            nodes.Add(new NavNode("Item_" + tr.name, sp.x, sp.y));
                        }
                    }
                }
            }
            catch { }
            return nodes;
        }
    }
}
