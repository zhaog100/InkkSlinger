using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class HandlesAdornerBase : AnchoredAdorner
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<HandlesAdornerBase>();

    private readonly Dictionary<HandleKind, Thumb> _thumbs = new();
    private readonly Dictionary<HandleKind, EventHandler<DragDeltaEventArgs>> _thumbHandlers = new();

    protected HandlesAdornerBase(UIElement adornedElement)
        : base(adornedElement)
    {
        Log.Debug("[HandlesAdornerBase] Constructing HandlesAdornerBase with adornedElement={AdornedElementType}", adornedElement?.GetType().Name ?? "null");
        IsHitTestVisible = true;
        Log.Debug("[HandlesAdornerBase] HandlesAdornerBase constructed, IsHitTestVisible={IsHitTestVisible}", IsHitTestVisible);
    }

    public virtual float HandleSize { get; set; } = 8f;

    public Color HandleFill { get; set; } = new Color(88, 88, 88);

    public Color HandleStroke { get; set; } = new Color(164, 164, 164);

    public Color Stroke { get; set; } = new Color(117, 190, 255);

    public float StrokeThickness { get; set; } = 1f;

    public event EventHandler<HandleDragDeltaEventArgs>? HandleDragDelta;

    protected virtual HandleSet Handles => HandleSet.Corners;

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[HandlesAdornerBase] GetVisualChildren called, returning {Count} visual children", _thumbs.Count);
        foreach (var thumb in _thumbs.Values)
        {
            yield return thumb;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var count = _thumbs.Count;
        Log.Debug("[HandlesAdornerBase] GetVisualChildCountForTraversal returning {Count}", count);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[HandlesAdornerBase] GetVisualChildAtForTraversal called with index={Index}, thumbCount={ThumbCount}", index, _thumbs.Count);
        if ((uint)index >= (uint)_thumbs.Count)
        {
            Log.Warning("[HandlesAdornerBase] GetVisualChildAtForTraversal index out of range: {Index} >= {Count}", index, _thumbs.Count);
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var currentIndex = 0;
        foreach (var thumb in _thumbs.Values)
        {
            if (currentIndex == index)
            {
                Log.Debug("[HandlesAdornerBase] GetVisualChildAtForTraversal found thumb at index {Index}", index);
                return thumb;
            }

            currentIndex++;
        }

        Log.Error("[HandlesAdornerBase] GetVisualChildAtForTraversal failed to find thumb at index {Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[HandlesAdornerBase] GetLogicalChildren called, returning {Count} logical children", _thumbs.Count);
        foreach (var thumb in _thumbs.Values)
        {
            yield return thumb;
        }
    }

    public override bool HitTest(Vector2 point)
    {
        Log.Debug("[HandlesAdornerBase] HitTest called with point={Point}, IsVisible={IsVisible}, IsEnabled={IsEnabled}, IsHitTestVisible={IsHitTestVisible}", point, IsVisible, IsEnabled, IsHitTestVisible);
        if (!IsVisible || !IsEnabled || !IsHitTestVisible)
        {
            Log.Debug("[HandlesAdornerBase] HitTest early return: visibility/enabled check failed");
            return false;
        }

        if (!IsPointVisibleThroughClipChain(point))
        {
            Log.Debug("[HandlesAdornerBase] HitTest early return: point not visible through clip chain");
            return false;
        }

        foreach (var thumb in _thumbs.Values)
        {
            if (thumb.HitTest(point))
            {
                Log.Debug("[HandlesAdornerBase] HitTest returning true: point {Point} hit a thumb", point);
                return true;
            }
        }

        Log.Debug("[HandlesAdornerBase] HitTest returning false: point {Point} did not hit any thumb", point);
        return false;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[HandlesAdornerBase] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        EnsureThumbSet();
        var size = MathF.Max(4f, HandleSize);
        Log.Debug("[HandlesAdornerBase] MeasureOverride using HandleSize={HandleSize}, clampedSize={ClampedSize}", HandleSize, size);
        foreach (var thumb in _thumbs.Values)
        {
            thumb.Width = size;
            thumb.Height = size;
            thumb.Background = HandleFill;
            thumb.BorderBrush = HandleStroke;
            thumb.Measure(new Vector2(size, size));
        }

        var rect = LayoutSlot;
        var result = new Vector2(MathF.Max(0f, rect.Width + size), MathF.Max(0f, rect.Height + size));
        Log.Debug("[HandlesAdornerBase] MeasureOverride returning {Result}, LayoutSlot={LayoutSlot}", result, rect);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[HandlesAdornerBase] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        EnsureThumbSet();
        var bounds = LayoutSlot;
        var size = MathF.Max(4f, HandleSize);
        var half = size * 0.5f;
        Log.Debug("[HandlesAdornerBase] ArrangeOverride bounds={Bounds}, size={Size}, half={Half}", bounds, size, half);

        ArrangeIfPresent(HandleKind.TopLeft, bounds.X - half, bounds.Y - half, size);
        ArrangeIfPresent(HandleKind.Top, bounds.X + (bounds.Width * 0.5f) - half, bounds.Y - half, size);
        ArrangeIfPresent(HandleKind.TopRight, bounds.X + bounds.Width - half, bounds.Y - half, size);
        ArrangeIfPresent(HandleKind.Left, bounds.X - half, bounds.Y + (bounds.Height * 0.5f) - half, size);
        ArrangeIfPresent(HandleKind.Right, bounds.X + bounds.Width - half, bounds.Y + (bounds.Height * 0.5f) - half, size);
        ArrangeIfPresent(HandleKind.BottomLeft, bounds.X - half, bounds.Y + bounds.Height - half, size);
        ArrangeIfPresent(HandleKind.Bottom, bounds.X + (bounds.Width * 0.5f) - half, bounds.Y + bounds.Height - half, size);
        ArrangeIfPresent(HandleKind.BottomRight, bounds.X + bounds.Width - half, bounds.Y + bounds.Height - half, size);

        Log.Debug("[HandlesAdornerBase] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRenderAdorner(SpriteBatch spriteBatch, LayoutRect rect)
    {
        Log.Debug("[HandlesAdornerBase] OnRenderAdorner called with StrokeThickness={StrokeThickness}, Opacity={Opacity}", StrokeThickness, Opacity);
        if (StrokeThickness > 0f)
        {
            Log.Debug("[HandlesAdornerBase] OnRenderAdorner drawing stroke for rect={Rect}", rect);
            UiDrawing.DrawRectStroke(spriteBatch, rect, StrokeThickness, Stroke, Opacity);
        }
    }

    protected virtual void OnHandleDrag(HandleKind handle, float horizontalChange, float verticalChange)
    {
        Log.Debug("[HandlesAdornerBase] OnHandleDrag called with handle={Handle}, horizontalChange={HorizontalChange}, verticalChange={VerticalChange}", handle, horizontalChange, verticalChange);
    }

    protected virtual (float HorizontalChange, float VerticalChange) TransformHandleDragDelta(
        HandleKind handle,
        float horizontalChange,
        float verticalChange)
    {
        Log.Debug("[HandlesAdornerBase] TransformHandleDragDelta called with handle={Handle}, horizontalChange={HorizontalChange}, verticalChange={VerticalChange}", handle, horizontalChange, verticalChange);
        var result = (horizontalChange, verticalChange);
        Log.Debug("[HandlesAdornerBase] TransformHandleDragDelta returning {Result}", result);
        return result;
    }

    private void EnsureThumbSet()
    {
        Log.Debug("[HandlesAdornerBase] EnsureThumbSet called");
        var desired = new HashSet<HandleKind>(EnumerateHandleKinds(Handles));
        Log.Debug("[HandlesAdornerBase] EnsureThumbSet desired handle kinds: {DesiredCount} items", desired.Count);

        var stale = new List<HandleKind>();
        foreach (var existing in _thumbs.Keys)
        {
            if (!desired.Contains(existing))
            {
                Log.Debug("[HandlesAdornerBase] EnsureThumbSet marking stale handle kind: {HandleKind}", existing);
                stale.Add(existing);
            }
        }

        foreach (var kind in stale)
        {
            Log.Debug("[HandlesAdornerBase] EnsureThumbSet removing stale thumb: {HandleKind}", kind);
            RemoveThumb(kind);
        }

        foreach (var kind in desired)
        {
            if (_thumbs.ContainsKey(kind))
            {
                Log.Debug("[HandlesAdornerBase] EnsureThumbSet skipping existing thumb: {HandleKind}", kind);
                continue;
            }

            Log.Debug("[HandlesAdornerBase] EnsureThumbSet adding new thumb: {HandleKind}", kind);
            AddThumb(kind);
        }

        Log.Debug("[HandlesAdornerBase] EnsureThumbSet complete, thumb count: {ThumbCount}", _thumbs.Count);
    }

    private void AddThumb(HandleKind kind)
    {
        Log.Debug("[HandlesAdornerBase] AddThumb called with kind={HandleKind}", kind);
        var thumb = new Thumb();
        thumb.SetVisualParent(this);
        thumb.SetLogicalParent(this);
        Log.Debug("[HandlesAdornerBase] AddThumb set visual and logical parent");

        EventHandler<DragDeltaEventArgs> handler = (_, args) =>
        {
            Log.Debug("[HandlesAdornerBase] AddThumb drag delta handler invoked for kind={HandleKind}, args={HorizontalChange},{VerticalChange}", kind, args.HorizontalChange, args.VerticalChange);
            var (horizontalChange, verticalChange) = TransformHandleDragDelta(kind, args.HorizontalChange, args.VerticalChange);
            OnHandleDrag(kind, horizontalChange, verticalChange);
            HandleDragDelta?.Invoke(this, new HandleDragDeltaEventArgs(kind, horizontalChange, verticalChange));
            Log.Debug("[HandlesAdornerBase] AddThumb drag delta handler completed for kind={HandleKind}", kind);
        };

        thumb.DragDelta += handler;
        _thumbHandlers[kind] = handler;
        _thumbs[kind] = thumb;
        Log.Debug("[HandlesAdornerBase] AddThumb completed, added thumb for kind={HandleKind}, total thumbs={ThumbCount}", kind, _thumbs.Count);
    }

    private void RemoveThumb(HandleKind kind)
    {
        Log.Debug("[HandlesAdornerBase] RemoveThumb called with kind={HandleKind}", kind);
        if (!_thumbs.TryGetValue(kind, out var thumb))
        {
            Log.Debug("[HandlesAdornerBase] RemoveThumb early return: thumb not found for kind={HandleKind}", kind);
            return;
        }

        if (_thumbHandlers.TryGetValue(kind, out var handler))
        {
            thumb.DragDelta -= handler;
            _thumbHandlers.Remove(kind);
            Log.Debug("[HandlesAdornerBase] RemoveThumb removed handler for kind={HandleKind}", kind);
        }

        thumb.SetVisualParent(null);
        thumb.SetLogicalParent(null);
        _thumbs.Remove(kind);
        Log.Debug("[HandlesAdornerBase] RemoveThumb completed for kind={HandleKind}, remaining thumbs={ThumbCount}", kind, _thumbs.Count);
    }

    private void ArrangeIfPresent(HandleKind kind, float x, float y, float size)
    {
        Log.Debug("[HandlesAdornerBase] ArrangeIfPresent called with kind={HandleKind}, x={X}, y={Y}, size={Size}", kind, x, y, size);
        if (!_thumbs.TryGetValue(kind, out var thumb))
        {
            Log.Debug("[HandlesAdornerBase] ArrangeIfPresent early return: thumb not found for kind={HandleKind}", kind);
            return;
        }

        thumb.Arrange(new LayoutRect(x, y, size, size));
        Log.Debug("[HandlesAdornerBase] ArrangeIfPresent arranged thumb for kind={HandleKind} at ({X},{Y}) size={Size}", kind, x, y, size);
    }

    private static IEnumerable<HandleKind> EnumerateHandleKinds(HandleSet set)
    {
        Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds called with set={HandleSet}", set);
        if ((set & HandleSet.TopLeft) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding TopLeft");
            yield return HandleKind.TopLeft;
        }

        if ((set & HandleSet.Top) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding Top");
            yield return HandleKind.Top;
        }

        if ((set & HandleSet.TopRight) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding TopRight");
            yield return HandleKind.TopRight;
        }

        if ((set & HandleSet.Left) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding Left");
            yield return HandleKind.Left;
        }

        if ((set & HandleSet.Right) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding Right");
            yield return HandleKind.Right;
        }

        if ((set & HandleSet.BottomLeft) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding BottomLeft");
            yield return HandleKind.BottomLeft;
        }

        if ((set & HandleSet.Bottom) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding Bottom");
            yield return HandleKind.Bottom;
        }

        if ((set & HandleSet.BottomRight) != 0)
        {
            Log.Debug("[HandlesAdornerBase] EnumerateHandleKinds yielding BottomRight");
            yield return HandleKind.BottomRight;
        }
    }
}
