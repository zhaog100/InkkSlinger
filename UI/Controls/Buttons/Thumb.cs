using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Thumb : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Thumb>();

    public static readonly RoutedEvent DragStartedEvent =
        new(nameof(DragStarted), RoutingStrategy.Bubble);

    public static readonly RoutedEvent DragDeltaEvent =
        new(nameof(DragDelta), RoutingStrategy.Bubble);

    public static readonly RoutedEvent DragCompletedEvent =
        new(nameof(DragCompleted), RoutingStrategy.Bubble);

    public static readonly DependencyProperty IsDraggingProperty =
        DependencyProperty.Register(
            nameof(IsDragging),
            typeof(bool),
            typeof(Thumb),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsMouseOverProperty =
        DependencyProperty.Register(
            nameof(IsMouseOver),
            typeof(bool),
            typeof(Thumb),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Thumb),
            new FrameworkPropertyMetadata(new Color(88, 88, 88), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(Thumb),
            new FrameworkPropertyMetadata(new Color(164, 164, 164), FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isDragging;
    private Vector2 _dragStartPosition;
    private Vector2 _lastPointerPosition;

    public Thumb()
    {
        Log.Debug("[Thumb] Thumb constructor called");
        Focusable = false;
        Log.Debug("[Thumb] Thumb constructor completed, Focusable=false");
    }

    public event System.EventHandler<DragStartedEventArgs> DragStarted
    {
        add
        {
            Log.Debug("[Thumb] DragStarted event handler added");
            AddHandler(DragStartedEvent, value);
        }
        remove
        {
            Log.Debug("[Thumb] DragStarted event handler removed");
            RemoveHandler(DragStartedEvent, value);
        }
    }

    public event System.EventHandler<DragDeltaEventArgs> DragDelta
    {
        add
        {
            Log.Debug("[Thumb] DragDelta event handler added");
            AddHandler(DragDeltaEvent, value);
        }
        remove
        {
            Log.Debug("[Thumb] DragDelta event handler removed");
            RemoveHandler(DragDeltaEvent, value);
        }
    }

    public event System.EventHandler<DragCompletedEventArgs> DragCompleted
    {
        add
        {
            Log.Debug("[Thumb] DragCompleted event handler added");
            AddHandler(DragCompletedEvent, value);
        }
        remove
        {
            Log.Debug("[Thumb] DragCompleted event handler removed");
            RemoveHandler(DragCompletedEvent, value);
        }
    }

    public bool IsDragging
    {
        get
        {
            var value = GetValue<bool>(IsDraggingProperty);
            Log.Debug("[Thumb] IsDragging getter returned {IsDragging}", value);
            return value;
        }
        private set
        {
            Log.Debug("[Thumb] IsDragging setter called with {IsDragging}", value);
            SetValue(IsDraggingProperty, value);
        }
    }

    public new bool IsMouseOver
    {
        get
        {
            var value = GetValue<bool>(IsMouseOverProperty);
            Log.Debug("[Thumb] IsMouseOver getter returned {IsMouseOver}", value);
            return value;
        }
        private set
        {
            Log.Debug("[Thumb] IsMouseOver setter called with {IsMouseOver}", value);
            SetValue(IsMouseOverProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[Thumb] Background getter returned R={R},G={G},B={B}", value.R, value.G, value.B);
            return value;
        }
        set
        {
            Log.Debug("[Thumb] Background setter called with R={R},G={G},B={B}", value.R, value.G, value.B);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[Thumb] BorderBrush getter returned R={R},G={G},B={B}", value.R, value.G, value.B);
            return value;
        }
        set
        {
            Log.Debug("[Thumb] BorderBrush setter called with R={R},G={G},B={B}", value.R, value.G, value.B);
            SetValue(BorderBrushProperty, value);
        }
    }

    public void CancelDrag()
    {
        Log.Debug("[Thumb] CancelDrag called, _isDragging={IsDragging}", _isDragging);

        if (!_isDragging)
        {
            Log.Debug("[Thumb] CancelDrag early return: not currently dragging");
            return;
        }

        Log.Information("[Thumb] CancelDrag calling EndDrag with canceled=true, releaseCapture=true");
        EndDrag(canceled: true, releaseCapture: true);
        Log.Debug("[Thumb] CancelDrag completed");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Thumb] MeasureOverride called with availableSize=X={AvailableX},Y={AvailableY}", availableSize.X, availableSize.Y);

        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[Thumb] MeasureOverride base returned desired=X={DesiredX},Y={DesiredY}", desired.X, desired.Y);

        var originalX = desired.X;
        var originalY = desired.Y;
        desired.X = MathF.Max(desired.X, 10f);
        desired.Y = MathF.Max(desired.Y, 10f);

        if (originalX != desired.X)
        {
            Log.Debug("[Thumb] MeasureOverride clamped X from {OriginalX} to {ClampedX}", originalX, desired.X);
        }
        if (originalY != desired.Y)
        {
            Log.Debug("[Thumb] MeasureOverride clamped Y from {OriginalY} to {ClampedY}", originalY, desired.Y);
        }

        Log.Debug("[Thumb] MeasureOverride returning desired=X={DesiredX},Y={DesiredY}", desired.X, desired.Y);
        return desired;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Thumb] OnRender called");

        var slot = LayoutSlot;
        Log.Debug("[Thumb] OnRender LayoutSlot=X={SlotX},Y={SlotY},Width={SlotWidth},Height={SlotHeight}",
            slot.X, slot.Y, slot.Width, slot.Height);

        Color fill;
        if (IsDragging)
        {
            fill = new Color(132, 188, 240);
            Log.Debug("[Thumb] OnRender using dragging fill color R={R},G={G},B={B}", fill.R, fill.G, fill.B);
        }
        else if (IsMouseOver)
        {
            fill = new Color(116, 116, 116);
            Log.Debug("[Thumb] OnRender using mouseOver fill color R={R},G={G},B={B}", fill.R, fill.G, fill.B);
        }
        else
        {
            fill = Background;
            Log.Debug("[Thumb] OnRender using Background fill color R={R},G={G},B={B}", fill.R, fill.G, fill.B);
        }

        UiDrawing.DrawFilledRect(spriteBatch, slot, fill, Opacity);
        Log.Debug("[Thumb] OnRender drew filled rect with opacity={Opacity}", Opacity);

        UiDrawing.DrawRectStroke(spriteBatch, slot, 1f, BorderBrush, Opacity);
        Log.Debug("[Thumb] OnRender drew rect stroke");

        Log.Debug("[Thumb] OnRender completed");
    }

    internal bool HandlePointerDownFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[Thumb] HandlePointerDownFromInput called with pointerPosition=X={PointerX},Y={PointerY}",
            pointerPosition.X, pointerPosition.Y);

        if (!IsEnabled)
        {
            Log.Debug("[Thumb] HandlePointerDownFromInput early return: Thumb is not enabled");
            return false;
        }

        if (!HitTest(pointerPosition))
        {
            Log.Debug("[Thumb] HandlePointerDownFromInput early return: pointer position did not hit Thumb");
            return false;
        }

        Log.Information("[Thumb] HandlePointerDownFromInput starting drag operation");
        _isDragging = true;
        Log.Debug("[Thumb] HandlePointerDownFromInput _isDragging set to true");

        _dragStartPosition = pointerPosition;
        Log.Debug("[Thumb] HandlePointerDownFromInput _dragStartPosition=X={DragStartX},Y={DragStartY}",
            _dragStartPosition.X, _dragStartPosition.Y);

        _lastPointerPosition = pointerPosition;
        Log.Debug("[Thumb] HandlePointerDownFromInput _lastPointerPosition=X={LastPointerX},Y={LastPointerY}",
            _lastPointerPosition.X, _lastPointerPosition.Y);

        IsDragging = true;
        Log.Debug("[Thumb] HandlePointerDownFromInput IsDragging property set to true");

        var offsetX = pointerPosition.X - LayoutSlot.X;
        var offsetY = pointerPosition.Y - LayoutSlot.Y;
        Log.Debug("[Thumb] HandlePointerDownFromInput raising DragStartedEvent with offsetX={OffsetX},offsetY={OffsetY}",
            offsetX, offsetY);

        RaiseRoutedEvent(
            DragStartedEvent,
            new DragStartedEventArgs(
                DragStartedEvent,
                offsetX,
                offsetY));

        Log.Information("[Thumb] HandlePointerDownFromInput completed successfully, returning true");
        return true;
    }

    internal bool HandlePointerMoveFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[Thumb] HandlePointerMoveFromInput called with pointerPosition=X={PointerX},Y={PointerY}",
            pointerPosition.X, pointerPosition.Y);

        if (!_isDragging)
        {
            Log.Debug("[Thumb] HandlePointerMoveFromInput early return: not currently dragging");
            return false;
        }

        var delta = pointerPosition - _lastPointerPosition;
        Log.Debug("[Thumb] HandlePointerMoveFromInput delta=X={DeltaX},Y={DeltaY}", delta.X, delta.Y);

        _lastPointerPosition = pointerPosition;
        Log.Debug("[Thumb] HandlePointerMoveFromInput _lastPointerPosition updated to X={LastPointerX},Y={LastPointerY}",
            _lastPointerPosition.X, _lastPointerPosition.Y);

        Log.Debug("[Thumb] HandlePointerMoveFromInput raising DragDeltaEvent with deltaX={DeltaX},deltaY={DeltaY}",
            delta.X, delta.Y);

        RaiseRoutedEvent(
            DragDeltaEvent,
            new DragDeltaEventArgs(
                DragDeltaEvent,
                delta.X,
                delta.Y));

        var hasSignificantMovement = MathF.Abs(delta.X) > 0.001f || MathF.Abs(delta.Y) > 0.001f;
        Log.Debug("[Thumb] HandlePointerMoveFromInput returning {HasSignificantMovement}, |deltaX|={AbsDeltaX}, |deltaY|={AbsDeltaY}",
            hasSignificantMovement, MathF.Abs(delta.X), MathF.Abs(delta.Y));

        return hasSignificantMovement;
    }

    internal bool HandlePointerUpFromInput()
    {
        Log.Debug("[Thumb] HandlePointerUpFromInput called, _isDragging={IsDragging}", _isDragging);

        if (!_isDragging)
        {
            Log.Debug("[Thumb] HandlePointerUpFromInput early return: not currently dragging");
            return false;
        }

        Log.Information("[Thumb] HandlePointerUpFromInput calling EndDrag with canceled=false, releaseCapture=true");
        EndDrag(canceled: false, releaseCapture: true);
        Log.Information("[Thumb] HandlePointerUpFromInput completed, returning true");
        return true;
    }

    internal void SetMouseOverFromInput(bool isMouseOver)
    {
        Log.Debug("[Thumb] SetMouseOverFromInput called with isMouseOver={IsMouseOver}, current IsMouseOver={CurrentIsMouseOver}",
            isMouseOver, IsMouseOver);

        if (IsMouseOver == isMouseOver)
        {
            Log.Debug("[Thumb] SetMouseOverFromInput early return: IsMouseOver already {IsMouseOver}", isMouseOver);
            return;
        }

        IsMouseOver = isMouseOver;
        Log.Information("[Thumb] SetMouseOverFromInput IsMouseOver changed to {IsMouseOver}", isMouseOver);
    }

    private void EndDrag(bool canceled, bool releaseCapture)
    {
        Log.Debug("[Thumb] EndDrag called with canceled={Canceled}, releaseCapture={ReleaseCapture}", canceled, releaseCapture);

        var total = _lastPointerPosition - _dragStartPosition;
        Log.Debug("[Thumb] EndDrag calculated total drag distance=X={TotalX},Y={TotalY}", total.X, total.Y);

        _isDragging = false;
        Log.Debug("[Thumb] EndDrag _isDragging set to false");

        IsDragging = false;
        Log.Debug("[Thumb] EndDrag IsDragging property set to false");

        Log.Debug("[Thumb] EndDrag releaseCapture={ReleaseCapture} (unused)", releaseCapture);

        Log.Information("[Thumb] EndDrag raising DragCompletedEvent with totalX={TotalX},totalY={TotalY},canceled={Canceled}",
            total.X, total.Y, canceled);

        RaiseRoutedEvent(
            DragCompletedEvent,
            new DragCompletedEventArgs(DragCompletedEvent, total.X, total.Y, canceled));

        Log.Information("[Thumb] EndDrag completed");
    }
}
