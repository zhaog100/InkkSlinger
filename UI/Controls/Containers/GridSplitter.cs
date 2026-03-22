using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class GridSplitter : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GridSplitter>();
    public static readonly DependencyProperty ResizeDirectionProperty =
        DependencyProperty.Register(
            nameof(ResizeDirection),
            typeof(GridResizeDirection),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(
                GridResizeDirection.Auto,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ResizeBehaviorProperty =
        DependencyProperty.Register(
            nameof(ResizeBehavior),
            typeof(GridResizeBehavior),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(GridResizeBehavior.BasedOnAlignment));

    public static readonly DependencyProperty KeyboardIncrementProperty =
        DependencyProperty.Register(
            nameof(KeyboardIncrement),
            typeof(float),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(
                10f,
                FrameworkPropertyMetadataOptions.None,
                coerceValueCallback: static (_, value) => value is float step && step > 0f ? step : 1f));

    public static readonly DependencyProperty DragIncrementProperty =
        DependencyProperty.Register(
            nameof(DragIncrement),
            typeof(float),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.None,
                coerceValueCallback: static (_, value) => value is float step && step > 0f ? step : 1f));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(new Color(90, 90, 90), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(new Color(152, 152, 152), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsMouseOverProperty =
        DependencyProperty.Register(
            nameof(IsMouseOver),
            typeof(bool),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsDraggingProperty =
        DependencyProperty.Register(
            nameof(IsDragging),
            typeof(bool),
            typeof(GridSplitter),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private Grid? _activeGrid;
    private GridResizeDirection _activeDirection;
    private int _definitionIndexA = -1;
    private int _definitionIndexB = -1;
    private float _startPointer;
    private float _startSizeA;
    private float _startSizeB;

    public GridSplitter()
    {
        Log.Debug("[GridSplitter] GridSplitter constructed");
        Focusable = true;
        AddHandler<KeyRoutedEventArgs>(UIElement.KeyDownEvent, OnKeyDown, handledEventsToo: true);
        Log.Debug("[GridSplitter] GridSplitter initialized with Focusable=true, KeyDown handler registered");
    }

    public GridResizeDirection ResizeDirection
    {
        get => GetValue<GridResizeDirection>(ResizeDirectionProperty);
        set => SetValue(ResizeDirectionProperty, value);
    }

    public GridResizeBehavior ResizeBehavior
    {
        get => GetValue<GridResizeBehavior>(ResizeBehaviorProperty);
        set => SetValue(ResizeBehaviorProperty, value);
    }

    public float KeyboardIncrement
    {
        get => GetValue<float>(KeyboardIncrementProperty);
        set => SetValue(KeyboardIncrementProperty, value);
    }

    public float DragIncrement
    {
        get => GetValue<float>(DragIncrementProperty);
        set => SetValue(DragIncrementProperty, value);
    }

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public new Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public new bool IsMouseOver
    {
        get => GetValue<bool>(IsMouseOverProperty);
        private set => SetValue(IsMouseOverProperty, value);
    }

    public bool IsDragging
    {
        get => GetValue<bool>(IsDraggingProperty);
        private set => SetValue(IsDraggingProperty, value);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[GridSplitter] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[GridSplitter] MeasureOverride base desired={Desired}", desired);
        var direction = ResolveEffectiveResizeDirection();
        Log.Debug("[GridSplitter] MeasureOverride resolved direction={Direction}", direction);
        if (direction == GridResizeDirection.Columns)
        {
            desired.X = MathF.Max(desired.X, 5f);
            desired.Y = MathF.Max(desired.Y, 20f);
            Log.Debug("[GridSplitter] MeasureOverride columns mode: desired={Desired}", desired);
        }
        else
        {
            desired.X = MathF.Max(desired.X, 20f);
            desired.Y = MathF.Max(desired.Y, 5f);
            Log.Debug("[GridSplitter] MeasureOverride rows mode: desired={Desired}", desired);
        }

        Log.Debug("[GridSplitter] MeasureOverride exiting with desired={Desired}", desired);
        return desired;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[GridSplitter] OnRender entered with IsDragging={IsDragging}, IsMouseOver={IsMouseOver}", IsDragging, IsMouseOver);
        var slot = LayoutSlot;
        var fill = IsDragging
            ? new Color(112, 170, 220)
            : IsMouseOver ? new Color(104, 104, 104) : Background;

        Log.Debug("[GridSplitter] OnRender drawing fill={Fill} at slot={Slot} with Opacity={Opacity}", fill, slot, Opacity);
        UiDrawing.DrawFilledRect(spriteBatch, slot, fill, Opacity);
        UiDrawing.DrawRectStroke(spriteBatch, slot, 1f, BorderBrush, Opacity);
        Log.Debug("[GridSplitter] OnRender completed");
    }

    internal bool HandlePointerDownFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[GridSplitter] HandlePointerDownFromInput entered with pointerPosition={PointerPosition}, IsEnabled={IsEnabled}", pointerPosition, IsEnabled);
        if (!IsEnabled || !HitTest(pointerPosition))
        {
            Log.Debug("[GridSplitter] HandlePointerDownFromInput early exit: IsEnabled={IsEnabled}, HitTest result=false", IsEnabled);
            return false;
        }

        Log.Debug("[GridSplitter] HandlePointerDownFromInput calling FocusManager.SetFocus");
        FocusManager.SetFocus(this);
        var result = BeginDrag(pointerPosition);
        Log.Debug("[GridSplitter] HandlePointerDownFromInput returning {Result}", result);
        return result;
    }

    internal bool HandlePointerMoveFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[GridSplitter] HandlePointerMoveFromInput entered with pointerPosition={PointerPosition}, IsDragging={IsDragging}", pointerPosition, IsDragging);
        if (!IsDragging)
        {
            Log.Debug("[GridSplitter] HandlePointerMoveFromInput early exit: not dragging");
            return false;
        }

        var pointer = _activeDirection == GridResizeDirection.Columns ? pointerPosition.X : pointerPosition.Y;
        Log.Debug("[GridSplitter] HandlePointerMoveFromInput pointer={Pointer}, _activeDirection={ActiveDirection}, _startPointer={StartPointer}, DragIncrement={DragIncrement}",
            pointer, _activeDirection, _startPointer, DragIncrement);
        var delta = Snap(pointer - _startPointer, DragIncrement);
        Log.Debug("[GridSplitter] HandlePointerMoveFromInput delta={Delta}", delta);
        ApplyResizeDelta(delta);
        var result = MathF.Abs(delta) > 0.001f;
        Log.Debug("[GridSplitter] HandlePointerMoveFromInput returning {Result}", result);
        return result;
    }

    internal bool HandlePointerUpFromInput()
    {
        Log.Debug("[GridSplitter] HandlePointerUpFromInput entered, IsDragging={IsDragging}", IsDragging);
        if (!IsDragging)
        {
            Log.Debug("[GridSplitter] HandlePointerUpFromInput early exit: not dragging");
            return false;
        }

        EndDrag(releaseCapture: true);
        Log.Debug("[GridSplitter] HandlePointerUpFromInput returning true");
        return true;
    }

    internal void SetMouseOverFromInput(bool isMouseOver)
    {
        Log.Debug("[GridSplitter] SetMouseOverFromInput entered with isMouseOver={IsMouseOver}, current IsMouseOver={CurrentIsMouseOver}", isMouseOver, IsMouseOver);
        if (IsMouseOver == isMouseOver)
        {
            Log.Debug("[GridSplitter] SetMouseOverFromInput early exit: no change");
            return;
        }

        IsMouseOver = isMouseOver;
        Log.Information("[GridSplitter] SetMouseOverFromInput changed IsMouseOver to {IsMouseOver}", isMouseOver);
    }

    private void OnKeyDown(object? sender, KeyRoutedEventArgs args)
    {
        Log.Debug("[GridSplitter] OnKeyDown entered with sender={Sender}, Key={Key}", sender, args.Key);
        _ = sender;

        if (!IsEnabled || VisualParent is not Grid grid)
        {
            Log.Debug("[GridSplitter] OnKeyDown early exit: IsEnabled={IsEnabled}, VisualParent is Grid={IsGrid}", IsEnabled, VisualParent is Grid);
            return;
        }

        Log.Debug("[GridSplitter] OnKeyDown VisualParent is Grid, resolving direction");
        var direction = ResolveEffectiveResizeDirection();
        Log.Debug("[GridSplitter] OnKeyDown resolved direction={Direction}", direction);
        if (!TryGetKeyboardResizeDelta(direction, args.Key, out var delta) ||
            !TryResolveResizeTargets(grid, direction, out var indexA, out var indexB))
        {
            Log.Debug("[GridSplitter] OnKeyDown early exit: TryGetKeyboardResizeDelta or TryResolveResizeTargets returned false");
            return;
        }

        Log.Debug("[GridSplitter] OnKeyDown delta={Delta}, indexA={IndexA}, indexB={IndexB}", delta, indexA, indexB);
        FocusManager.SetFocus(this);

        if (direction == GridResizeDirection.Columns)
        {
            Log.Debug("[GridSplitter] OnKeyDown applying column resize");
            ApplyResize(
                grid,
                direction,
                indexA,
                indexB,
                ResolveColumnSize(grid, indexA),
                ResolveColumnSize(grid, indexB),
                delta);
        }
        else
        {
            Log.Debug("[GridSplitter] OnKeyDown applying row resize");
            ApplyResize(
                grid,
                direction,
                indexA,
                indexB,
                ResolveRowSize(grid, indexA),
                ResolveRowSize(grid, indexB),
                delta);
        }

        args.Handled = true;
        Log.Information("[GridSplitter] OnKeyDown handled key={Key} for {Direction} resize", args.Key, direction);
    }








    private bool BeginDrag(Vector2 pointerPosition)
    {
        Log.Debug("[GridSplitter] BeginDrag entered with pointerPosition={PointerPosition}", pointerPosition);
        if (VisualParent is not Grid grid)
        {
            Log.Warning("[GridSplitter] BeginDrag early exit: VisualParent is not a Grid, type={VisualParentType}", VisualParent?.GetType().Name ?? "null");
            return false;
        }

        Log.Debug("[GridSplitter] BeginDrag VisualParent is Grid");
        var direction = ResolveEffectiveResizeDirection();
        Log.Debug("[GridSplitter] BeginDrag resolved direction={Direction}", direction);
        if (!TryResolveResizeTargets(grid, direction, out var indexA, out var indexB))
        {
            Log.Warning("[GridSplitter] BeginDrag early exit: TryResolveResizeTargets returned false for direction={Direction}", direction);
            return false;
        }

        Log.Debug("[GridSplitter] BeginDrag resize targets: indexA={IndexA}, indexB={IndexB}", indexA, indexB);
        _activeGrid = grid;
        _activeDirection = direction;
        _definitionIndexA = indexA;
        _definitionIndexB = indexB;
        _startPointer = direction == GridResizeDirection.Columns ? pointerPosition.X : pointerPosition.Y;
        _startSizeA = direction == GridResizeDirection.Columns
            ? ResolveColumnSize(grid, indexA)
            : ResolveRowSize(grid, indexA);
        _startSizeB = direction == GridResizeDirection.Columns
            ? ResolveColumnSize(grid, indexB)
            : ResolveRowSize(grid, indexB);

        Log.Debug("[GridSplitter] BeginDrag captured state: _startPointer={StartPointer}, _startSizeA={StartSizeA}, _startSizeB={StartSizeB}",
            _startPointer, _startSizeA, _startSizeB);
        IsDragging = true;
        Log.Information("[GridSplitter] BeginDrag started: direction={Direction}, indexA={IndexA}, indexB={IndexB}", direction, indexA, indexB);
        return true;
    }

    private bool TryGetKeyboardResizeDelta(GridResizeDirection direction, Keys key, out float delta)
    {
        Log.Debug("[GridSplitter] TryGetKeyboardResizeDelta entered with direction={Direction}, key={Key}, KeyboardIncrement={KeyboardIncrement}",
            direction, key, KeyboardIncrement);
        var step = KeyboardIncrement > 0f ? KeyboardIncrement : 1f;
        Log.Debug("[GridSplitter] TryGetKeyboardResizeDelta using step={Step}", step);
        switch (direction)
        {
            case GridResizeDirection.Columns when key == Keys.Left:
                delta = -step;
                Log.Debug("[GridSplitter] TryGetKeyboardResizeDelta returning delta={Delta} for Columns+Left", delta);
                return true;
            case GridResizeDirection.Columns when key == Keys.Right:
                delta = step;
                Log.Debug("[GridSplitter] TryGetKeyboardResizeDelta returning delta={Delta} for Columns+Right", delta);
                return true;
            case GridResizeDirection.Rows when key == Keys.Up:
                delta = -step;
                Log.Debug("[GridSplitter] TryGetKeyboardResizeDelta returning delta={Delta} for Rows+Up", delta);
                return true;
            case GridResizeDirection.Rows when key == Keys.Down:
                delta = step;
                Log.Debug("[GridSplitter] TryGetKeyboardResizeDelta returning delta={Delta} for Rows+Down", delta);
                return true;
            default:
                delta = 0f;
                Log.Debug("[GridSplitter] TryGetKeyboardResizeDelta no matching key/direction combination, returning false");
                return false;
        }
    }

    private void EndDrag(bool releaseCapture)
    {
        Log.Debug("[GridSplitter] EndDrag entered with releaseCapture={ReleaseCapture}, IsDragging={IsDragging}", releaseCapture, IsDragging);
        IsDragging = false;
        _activeGrid = null;
        _definitionIndexA = -1;
        _definitionIndexB = -1;

        _ = releaseCapture;
        Log.Information("[GridSplitter] EndDrag completed, drag state cleared");
    }

    private void ApplyResizeDelta(float delta)
    {
        Log.Debug("[GridSplitter] ApplyResizeDelta entered with delta={Delta}, _activeGrid={ActiveGrid}, _definitionIndexA={IndexA}, _definitionIndexB={IndexB}",
            delta, _activeGrid != null, _definitionIndexA, _definitionIndexB);
        if (_activeGrid == null || _definitionIndexA < 0 || _definitionIndexB < 0)
        {
            Log.Warning("[GridSplitter] ApplyResizeDelta early exit: invalid state _activeGrid={ActiveGridNull}, _definitionIndexA={IndexA}, _definitionIndexB={IndexB}",
                _activeGrid == null, _definitionIndexA, _definitionIndexB);
            return;
        }

        ApplyResize(
            _activeGrid,
            _activeDirection,
            _definitionIndexA,
            _definitionIndexB,
            _startSizeA,
            _startSizeB,
            delta);
        Log.Debug("[GridSplitter] ApplyResizeDelta completed for delta={Delta}", delta);
    }

    private static void ApplyResize(
        Grid grid,
        GridResizeDirection direction,
        int indexA,
        int indexB,
        float startSizeA,
        float startSizeB,
        float delta)
    {
        Log.Debug("[GridSplitter] ApplyResize entered: direction={Direction}, indexA={IndexA}, indexB={IndexB}, startSizeA={StartSizeA}, startSizeB={StartSizeB}, delta={Delta}",
            direction, indexA, indexB, startSizeA, startSizeB, delta);
        if (direction == GridResizeDirection.Columns)
        {
            Log.Debug("[GridSplitter] ApplyResize processing Columns");
            if (indexA < 0 || indexA >= grid.ColumnDefinitions.Count ||
                indexB < 0 || indexB >= grid.ColumnDefinitions.Count)
            {
                Log.Warning("[GridSplitter] ApplyResize early exit: column index out of range, indexA={IndexA}, indexB={IndexB}, ColumnDefinitions.Count={Count}",
                    indexA, indexB, grid.ColumnDefinitions.Count);
                return;
            }

            var left = grid.ColumnDefinitions[indexA];
            var right = grid.ColumnDefinitions[indexB];
            var minDelta = left.MinWidth - startSizeA;
            var maxDelta = startSizeB - right.MinWidth;
            var bounded = Clamp(delta, minDelta, maxDelta);
            var newA = Clamp(startSizeA + bounded, left.MinWidth, left.MaxWidth);
            var newB = Clamp(startSizeB - bounded, right.MinWidth, right.MaxWidth);
            var total = startSizeA + startSizeB;
            if (newA + newB > 0f && MathF.Abs((newA + newB) - total) > 0.001f)
            {
                newB = MathF.Max(right.MinWidth, total - newA);
                Log.Debug("[GridSplitter] ApplyResize Columns corrected newB={NewB} due to total mismatch", newB);
            }

            Log.Debug("[GridSplitter] ApplyResize Columns: left new width={NewA}, right new width={NewB}", newA, newB);
            left.Width = new GridLength(newA, GridUnitType.Pixel);
            right.Width = new GridLength(newB, GridUnitType.Pixel);
            return;
        }

        Log.Debug("[GridSplitter] ApplyResize processing Rows");
        if (indexA < 0 || indexA >= grid.RowDefinitions.Count ||
            indexB < 0 || indexB >= grid.RowDefinitions.Count)
        {
            Log.Warning("[GridSplitter] ApplyResize early exit: row index out of range, indexA={IndexA}, indexB={IndexB}, RowDefinitions.Count={Count}",
                indexA, indexB, grid.RowDefinitions.Count);
            return;
        }

        var top = grid.RowDefinitions[indexA];
        var bottom = grid.RowDefinitions[indexB];
        var minDeltaRows = top.MinHeight - startSizeA;
        var maxDeltaRows = startSizeB - bottom.MinHeight;
        var boundedRows = Clamp(delta, minDeltaRows, maxDeltaRows);
        var newTop = Clamp(startSizeA + boundedRows, top.MinHeight, top.MaxHeight);
        var newBottom = Clamp(startSizeB - boundedRows, bottom.MinHeight, bottom.MaxHeight);
        var rowTotal = startSizeA + startSizeB;
        if (newTop + newBottom > 0f && MathF.Abs((newTop + newBottom) - rowTotal) > 0.001f)
        {
            newBottom = MathF.Max(bottom.MinHeight, rowTotal - newTop);
            Log.Debug("[GridSplitter] ApplyResize Rows corrected newBottom={NewBottom} due to total mismatch", newBottom);
        }

        Log.Debug("[GridSplitter] ApplyResize Rows: top new height={NewTop}, bottom new height={NewBottom}", newTop, newBottom);
        top.Height = new GridLength(newTop, GridUnitType.Pixel);
        bottom.Height = new GridLength(newBottom, GridUnitType.Pixel);
    }

    private bool TryResolveResizeTargets(Grid grid, GridResizeDirection direction, out int indexA, out int indexB)
    {
        Log.Debug("[GridSplitter] TryResolveResizeTargets entered: direction={Direction}", direction);
        indexA = -1;
        indexB = -1;

        if (direction == GridResizeDirection.Columns)
        {
            Log.Debug("[GridSplitter] TryResolveResizeTargets processing Columns, ColumnDefinitions.Count={Count}", grid.ColumnDefinitions.Count);
            if (grid.ColumnDefinitions.Count < 2)
            {
                Log.Warning("[GridSplitter] TryResolveResizeTargets early exit: not enough columns ({Count})", grid.ColumnDefinitions.Count);
                return false;
            }

            var column = ClampIndex(Grid.GetColumn(this), grid.ColumnDefinitions.Count);
            Log.Debug("[GridSplitter] TryResolveResizeTargets Grid.GetColumn={Column}, clamped={ClampedColumn}", Grid.GetColumn(this), column);
            var result = ResolveDefinitionPair(
                column,
                grid.ColumnDefinitions.Count,
                HorizontalAlignment,
                ResizeBehavior,
                out indexA,
                out indexB);
            Log.Debug("[GridSplitter] TryResolveResizeTargets Columns result={Result}, indexA={IndexA}, indexB={IndexB}", result, indexA, indexB);
            return result;
        }

        Log.Debug("[GridSplitter] TryResolveResizeTargets processing Rows, RowDefinitions.Count={Count}", grid.RowDefinitions.Count);
        if (grid.RowDefinitions.Count < 2)
        {
            Log.Warning("[GridSplitter] TryResolveResizeTargets early exit: not enough rows ({Count})", grid.RowDefinitions.Count);
            return false;
        }

        var row = ClampIndex(Grid.GetRow(this), grid.RowDefinitions.Count);
        Log.Debug("[GridSplitter] TryResolveResizeTargets Grid.GetRow={Row}, clamped={ClampedRow}", Grid.GetRow(this), row);
        var result2 = ResolveDefinitionPair(
            row,
            grid.RowDefinitions.Count,
            VerticalAlignment,
            ResizeBehavior,
            out indexA,
            out indexB);
        Log.Debug("[GridSplitter] TryResolveResizeTargets Rows result={Result}, indexA={IndexA}, indexB={IndexB}", result2, indexA, indexB);
        return result2;
    }

    private GridResizeDirection ResolveEffectiveResizeDirection()
    {
        Log.Debug("[GridSplitter] ResolveEffectiveResizeDirection entered, ResizeDirection={ResizeDirection}", ResizeDirection);
        if (ResizeDirection != GridResizeDirection.Auto)
        {
            Log.Debug("[GridSplitter] ResolveEffectiveResizeDirection returning explicit ResizeDirection={ResizeDirection}", ResizeDirection);
            return ResizeDirection;
        }

        var width = float.IsNaN(Width) ? MathF.Max(0f, RenderSize.X) : Width;
        var height = float.IsNaN(Height) ? MathF.Max(0f, RenderSize.Y) : Height;
        Log.Debug("[GridSplitter] ResolveEffectiveResizeDirection width={Width}, height={Height}, Width={WidthProp}, Height={HeightProp}, RenderSize={RenderSize}",
            width, height, Width, Height, RenderSize);
        if (width <= 0f && height <= 0f)
        {
            var result = HorizontalAlignment == HorizontalAlignment.Stretch
                ? GridResizeDirection.Columns
                : GridResizeDirection.Rows;
            Log.Debug("[GridSplitter] ResolveEffectiveResizeDirection both dimensions <= 0, returning {Result} based on HorizontalAlignment={HA}", result, HorizontalAlignment);
            return result;
        }

        var finalResult = width <= height ? GridResizeDirection.Columns : GridResizeDirection.Rows;
        Log.Debug("[GridSplitter] ResolveEffectiveResizeDirection returning {Result}", finalResult);
        return finalResult;
    }

    private static bool ResolveDefinitionPair(
        int currentIndex,
        int count,
        HorizontalAlignment alignment,
        GridResizeBehavior behavior,
        out int indexA,
        out int indexB)
    {
        Log.Debug("[GridSplitter] ResolveDefinitionPair(Horizontal) entered: currentIndex={CurrentIndex}, count={Count}, alignment={Alignment}, behavior={Behavior}",
            currentIndex, count, alignment, behavior);
        if (behavior == GridResizeBehavior.BasedOnAlignment)
        {
            behavior = alignment switch
            {
                HorizontalAlignment.Left => GridResizeBehavior.PreviousAndCurrent,
                HorizontalAlignment.Right => GridResizeBehavior.CurrentAndNext,
                _ => GridResizeBehavior.PreviousAndNext
            };
            Log.Debug("[GridSplitter] ResolveDefinitionPair(Horizontal) resolved behavior from alignment to {Behavior}", behavior);
        }

        indexA = -1;
        indexB = -1;
        switch (behavior)
        {
            case GridResizeBehavior.CurrentAndNext:
                indexA = currentIndex;
                indexB = currentIndex + 1;
                break;
            case GridResizeBehavior.PreviousAndCurrent:
                indexA = currentIndex - 1;
                indexB = currentIndex;
                break;
            case GridResizeBehavior.PreviousAndNext:
                indexA = currentIndex - 1;
                indexB = currentIndex + 1;
                break;
        }

        Log.Debug("[GridSplitter] ResolveDefinitionPair(Horizontal) raw pair: indexA={IndexA}, indexB={IndexB}", indexA, indexB);
        if (indexA < 0 || indexB < 0 || indexA >= count || indexB >= count || indexA == indexB)
        {
            Log.Warning("[GridSplitter] ResolveDefinitionPair(Horizontal) returning false: indexA={IndexA}, indexB={IndexB}, count={Count}", indexA, indexB, count);
            return false;
        }

        Log.Debug("[GridSplitter] ResolveDefinitionPair(Horizontal) returning true: indexA={IndexA}, indexB={IndexB}", indexA, indexB);
        return true;
    }

    private static bool ResolveDefinitionPair(
        int currentIndex,
        int count,
        VerticalAlignment alignment,
        GridResizeBehavior behavior,
        out int indexA,
        out int indexB)
    {
        Log.Debug("[GridSplitter] ResolveDefinitionPair(Vertical) entered: currentIndex={CurrentIndex}, count={Count}, alignment={Alignment}, behavior={Behavior}",
            currentIndex, count, alignment, behavior);
        if (behavior == GridResizeBehavior.BasedOnAlignment)
        {
            behavior = alignment switch
            {
                VerticalAlignment.Top => GridResizeBehavior.PreviousAndCurrent,
                VerticalAlignment.Bottom => GridResizeBehavior.CurrentAndNext,
                _ => GridResizeBehavior.PreviousAndNext
            };
            Log.Debug("[GridSplitter] ResolveDefinitionPair(Vertical) resolved behavior from alignment to {Behavior}", behavior);
        }

        indexA = -1;
        indexB = -1;
        switch (behavior)
        {
            case GridResizeBehavior.CurrentAndNext:
                indexA = currentIndex;
                indexB = currentIndex + 1;
                break;
            case GridResizeBehavior.PreviousAndCurrent:
                indexA = currentIndex - 1;
                indexB = currentIndex;
                break;
            case GridResizeBehavior.PreviousAndNext:
                indexA = currentIndex - 1;
                indexB = currentIndex + 1;
                break;
        }

        Log.Debug("[GridSplitter] ResolveDefinitionPair(Vertical) raw pair: indexA={IndexA}, indexB={IndexB}", indexA, indexB);
        if (indexA < 0 || indexB < 0 || indexA >= count || indexB >= count || indexA == indexB)
        {
            Log.Warning("[GridSplitter] ResolveDefinitionPair(Vertical) returning false: indexA={IndexA}, indexB={IndexB}, count={Count}", indexA, indexB, count);
            return false;
        }

        Log.Debug("[GridSplitter] ResolveDefinitionPair(Vertical) returning true: indexA={IndexA}, indexB={IndexB}", indexA, indexB);
        return true;
    }

    private static float ResolveColumnSize(Grid grid, int index)
    {
        Log.Debug("[GridSplitter] ResolveColumnSize entered: index={Index}", index);
        var definition = grid.ColumnDefinitions[index];
        if (definition.ActualWidth > 0f)
        {
            Log.Debug("[GridSplitter] ResolveColumnSize returning ActualWidth={ActualWidth}", definition.ActualWidth);
            return definition.ActualWidth;
        }

        if (definition.Width.IsPixel)
        {
            Log.Debug("[GridSplitter] ResolveColumnSize returning Width.Value={Value}", definition.Width.Value);
            return definition.Width.Value;
        }

        Log.Debug("[GridSplitter] ResolveColumnSize returning 0f (no pixel width)");
        return 0f;
    }

    private static float ResolveRowSize(Grid grid, int index)
    {
        Log.Debug("[GridSplitter] ResolveRowSize entered: index={Index}", index);
        var definition = grid.RowDefinitions[index];
        if (definition.ActualHeight > 0f)
        {
            Log.Debug("[GridSplitter] ResolveRowSize returning ActualHeight={ActualHeight}", definition.ActualHeight);
            return definition.ActualHeight;
        }

        if (definition.Height.IsPixel)
        {
            Log.Debug("[GridSplitter] ResolveRowSize returning Height.Value={Value}", definition.Height.Value);
            return definition.Height.Value;
        }

        Log.Debug("[GridSplitter] ResolveRowSize returning 0f (no pixel height)");
        return 0f;
    }

    private static int ClampIndex(int index, int count)
    {
        Log.Debug("[GridSplitter] ClampIndex entered: index={Index}, count={Count}", index, count);
        if (count <= 0)
        {
            Log.Debug("[GridSplitter] ClampIndex returning 0 (count <= 0)");
            return 0;
        }

        if (index < 0)
        {
            Log.Debug("[GridSplitter] ClampIndex returning 0 (index < 0)");
            return 0;
        }

        if (index >= count)
        {
            Log.Debug("[GridSplitter] ClampIndex returning {Result} (index >= count)", count - 1);
            return count - 1;
        }

        Log.Debug("[GridSplitter] ClampIndex returning {Result}", index);
        return index;
    }

    private static float Snap(float delta, float increment)
    {
        Log.Debug("[GridSplitter] Snap entered: delta={Delta}, increment={Increment}", delta, increment);
        if (increment <= 0f)
        {
            Log.Debug("[GridSplitter] Snap returning delta={Delta} (increment <= 0)", delta);
            return delta;
        }

        var result = MathF.Round(delta / increment) * increment;
        Log.Debug("[GridSplitter] Snap returning {Result}", result);
        return result;
    }

    private static float Clamp(float value, float min, float max)
    {
        Log.Debug("[GridSplitter] Clamp entered: value={Value}, min={Min}, max={Max}", value, min, max);
        if (value < min)
        {
            Log.Debug("[GridSplitter] Clamp returning min={Min}", min);
            return min;
        }

        if (value > max)
        {
            Log.Debug("[GridSplitter] Clamp returning max={Max}", max);
            return max;
        }

        Log.Debug("[GridSplitter] Clamp returning value={Value}", value);
        return value;
    }
}
