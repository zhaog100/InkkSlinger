using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public enum GridUnitType
{
    Auto,
    Pixel,
    Star
}

public readonly struct GridLength
{
    public GridLength(float value, GridUnitType gridUnitType = GridUnitType.Pixel)
    {
        if (gridUnitType != GridUnitType.Auto && value < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        Value = gridUnitType == GridUnitType.Auto ? 1f : value;
        GridUnitType = gridUnitType;
    }

    public float Value { get; }

    public GridUnitType GridUnitType { get; }

    public bool IsAuto => GridUnitType == GridUnitType.Auto;

    public bool IsStar => GridUnitType == GridUnitType.Star;

    public bool IsPixel => GridUnitType == GridUnitType.Pixel;

    public static GridLength Auto => new(1f, GridUnitType.Auto);

    public static GridLength Star => new(1f, GridUnitType.Star);
}

internal static class SharedSizeGroupUtilities
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(SharedSizeGroupUtilities));

    public static string? Normalize(string? value)
    {
        Log.Debug("[SharedSizeGroupUtilities] Normalize called with value={Value}", value);
        if (string.IsNullOrWhiteSpace(value))
        {
            Log.Debug("[SharedSizeGroupUtilities] Normalize early return: value is null/empty/whitespace");
            return null;
        }

        var trimmed = value.Trim();
        if (char.IsDigit(trimmed[0]))
        {
            Log.Warning("[SharedSizeGroupUtilities] Normalize throwing ArgumentException: SharedSizeGroup cannot start with a digit. value={Value}", value);
            throw new ArgumentException("SharedSizeGroup cannot start with a digit.", nameof(value));
        }

        for (var i = 0; i < trimmed.Length; i++)
        {
            var current = trimmed[i];
            if (char.IsLetterOrDigit(current) || current == '_')
            {
                continue;
            }

            Log.Warning("[SharedSizeGroupUtilities] Normalize throwing ArgumentException: invalid character '{Char}' in SharedSizeGroup. value={Value}", current, value);
            throw new ArgumentException(
                "SharedSizeGroup can contain only letters, digits, and underscore.",
                nameof(value));
        }

        Log.Debug("[SharedSizeGroupUtilities] Normalize returning trimmed={Trimmed}", trimmed);
        return trimmed;
    }
}

public sealed class ColumnDefinition
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ColumnDefinition>();
    private GridLength _width = GridLength.Star;
    private float _minWidth;
    private float _maxWidth = float.PositiveInfinity;
    private string? _sharedSizeGroup;

    public event EventHandler? Changed;

    public GridLength Width
    {
        get => _width;
        set
        {
            Log.Debug("[ColumnDefinition] Width setter called with value={Value}", value);
            if (_width.Equals(value))
            {
                Log.Debug("[ColumnDefinition] Width setter early return: value unchanged. Width={Width}", _width);
                return;
            }

            _width = value;
            Log.Information("[ColumnDefinition] Width changed to {Width}", _width);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public float MinWidth
    {
        get => _minWidth;
        set
        {
            Log.Debug("[ColumnDefinition] MinWidth setter called with value={Value}", value);
            var clamped = value < 0f ? 0f : value;
            if (MathF.Abs(_minWidth - clamped) < 0.0001f)
            {
                Log.Debug("[ColumnDefinition] MinWidth setter early return: clamped value unchanged. MinWidth={MinWidth}, clamped={Clamped}", _minWidth, clamped);
                return;
            }

            _minWidth = clamped;
            Log.Debug("[ColumnDefinition] MinWidth clamped to {MinWidth}", _minWidth);
            if (_maxWidth < _minWidth)
            {
                Log.Debug("[ColumnDefinition] MaxWidth adjusted from {MaxWidth} to {MinWidth} due to MinWidth increase", _maxWidth, _minWidth);
                _maxWidth = _minWidth;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public float MaxWidth
    {
        get => _maxWidth;
        set
        {
            Log.Debug("[ColumnDefinition] MaxWidth setter called with value={Value}", value);
            var clamped = value <= 0f ? 0f : value;
            if (MathF.Abs(_maxWidth - clamped) < 0.0001f)
            {
                Log.Debug("[ColumnDefinition] MaxWidth setter early return: clamped value unchanged. MaxWidth={MaxWidth}, clamped={Clamped}", _maxWidth, clamped);
                return;
            }

            _maxWidth = clamped;
            Log.Debug("[ColumnDefinition] MaxWidth clamped to {MaxWidth}", _maxWidth);
            if (_minWidth > _maxWidth)
            {
                Log.Debug("[ColumnDefinition] MinWidth adjusted from {MinWidth} to {MaxWidth} due to MaxWidth decrease", _minWidth, _maxWidth);
                _minWidth = _maxWidth;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? SharedSizeGroup
    {
        get => _sharedSizeGroup;
        set
        {
            Log.Debug("[ColumnDefinition] SharedSizeGroup setter called with value={Value}", value);
            var normalized = SharedSizeGroupUtilities.Normalize(value);
            if (string.Equals(_sharedSizeGroup, normalized, StringComparison.Ordinal))
            {
                Log.Debug("[ColumnDefinition] SharedSizeGroup setter early return: normalized value unchanged. SharedSizeGroup={SharedSizeGroup}", _sharedSizeGroup);
                return;
            }

            _sharedSizeGroup = normalized;
            Log.Information("[ColumnDefinition] SharedSizeGroup changed to {SharedSizeGroup}", _sharedSizeGroup);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public float ActualWidth { get; internal set; }
}

public sealed class RowDefinition
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RowDefinition>();
    private GridLength _height = GridLength.Star;
    private float _minHeight;
    private float _maxHeight = float.PositiveInfinity;
    private string? _sharedSizeGroup;

    public event EventHandler? Changed;

    public GridLength Height
    {
        get => _height;
        set
        {
            Log.Debug("[RowDefinition] Height setter called with value={Value}", value);
            if (_height.Equals(value))
            {
                Log.Debug("[RowDefinition] Height setter early return: value unchanged. Height={Height}", _height);
                return;
            }

            _height = value;
            Log.Information("[RowDefinition] Height changed to {Height}", _height);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public float MinHeight
    {
        get => _minHeight;
        set
        {
            Log.Debug("[RowDefinition] MinHeight setter called with value={Value}", value);
            var clamped = value < 0f ? 0f : value;
            if (MathF.Abs(_minHeight - clamped) < 0.0001f)
            {
                Log.Debug("[RowDefinition] MinHeight setter early return: clamped value unchanged. MinHeight={MinHeight}, clamped={Clamped}", _minHeight, clamped);
                return;
            }

            _minHeight = clamped;
            Log.Debug("[RowDefinition] MinHeight clamped to {MinHeight}", _minHeight);
            if (_maxHeight < _minHeight)
            {
                Log.Debug("[RowDefinition] MaxHeight adjusted from {MaxHeight} to {MinHeight} due to MinHeight increase", _maxHeight, _minHeight);
                _maxHeight = _minHeight;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public float MaxHeight
    {
        get => _maxHeight;
        set
        {
            Log.Debug("[RowDefinition] MaxHeight setter called with value={Value}", value);
            var clamped = value <= 0f ? 0f : value;
            if (MathF.Abs(_maxHeight - clamped) < 0.0001f)
            {
                Log.Debug("[RowDefinition] MaxHeight setter early return: clamped value unchanged. MaxHeight={MaxHeight}, clamped={Clamped}", _maxHeight, clamped);
                return;
            }

            _maxHeight = clamped;
            Log.Debug("[RowDefinition] MaxHeight clamped to {MaxHeight}", _maxHeight);
            if (_minHeight > _maxHeight)
            {
                Log.Debug("[RowDefinition] MinHeight adjusted from {MinHeight} to {MaxHeight} due to MaxHeight decrease", _minHeight, _maxHeight);
                _minHeight = _maxHeight;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? SharedSizeGroup
    {
        get => _sharedSizeGroup;
        set
        {
            Log.Debug("[RowDefinition] SharedSizeGroup setter called with value={Value}", value);
            var normalized = SharedSizeGroupUtilities.Normalize(value);
            if (string.Equals(_sharedSizeGroup, normalized, StringComparison.Ordinal))
            {
                Log.Debug("[RowDefinition] SharedSizeGroup setter early return: normalized value unchanged. SharedSizeGroup={SharedSizeGroup}", _sharedSizeGroup);
                return;
            }

            _sharedSizeGroup = normalized;
            Log.Information("[RowDefinition] SharedSizeGroup changed to {SharedSizeGroup}", _sharedSizeGroup);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public float ActualHeight { get; internal set; }
}

public class Grid : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Grid>();
    private static long _measureOverrideElapsedTicks;
    private static long _arrangeOverrideElapsedTicks;
    private static readonly ConditionalWeakTable<UIElement, SharedSizeScopeState> SharedSizeScopes = new();
    public static readonly DependencyProperty RowProperty =
        DependencyProperty.RegisterAttached(
            "Row",
            typeof(int),
            typeof(Grid),
            new FrameworkPropertyMetadata(
                0,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                OnCellPropertyChanged),
            static value => value is int i && i >= 0);

    public static readonly DependencyProperty ColumnProperty =
        DependencyProperty.RegisterAttached(
            "Column",
            typeof(int),
            typeof(Grid),
            new FrameworkPropertyMetadata(
                0,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                OnCellPropertyChanged),
            static value => value is int i && i >= 0);

    public static readonly DependencyProperty RowSpanProperty =
        DependencyProperty.RegisterAttached(
            "RowSpan",
            typeof(int),
            typeof(Grid),
            new FrameworkPropertyMetadata(
                1,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                OnCellPropertyChanged),
            static value => value is int i && i > 0);

    public static readonly DependencyProperty ColumnSpanProperty =
        DependencyProperty.RegisterAttached(
            "ColumnSpan",
            typeof(int),
            typeof(Grid),
            new FrameworkPropertyMetadata(
                1,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                OnCellPropertyChanged),
            static value => value is int i && i > 0);

    public static readonly DependencyProperty IsSharedSizeScopeProperty =
        DependencyProperty.RegisterAttached(
            "IsSharedSizeScope",
            typeof(bool),
            typeof(Grid),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsMeasure,
                OnIsSharedSizeScopeChanged));

    public static readonly DependencyProperty ShowGridLinesProperty =
        DependencyProperty.Register(
            nameof(ShowGridLines),
            typeof(bool),
            typeof(Grid),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly ObservableCollection<ColumnDefinition> _columnDefinitions = new();
    private readonly ObservableCollection<RowDefinition> _rowDefinitions = new();
    private readonly List<DefinitionSnapshot> _measureColumns = new();
    private readonly List<DefinitionSnapshot> _measureRows = new();
    private readonly List<DefinitionSnapshot> _arrangeColumns = new();
    private readonly List<DefinitionSnapshot> _arrangeRows = new();
    private float[] _measuredColumnSizes = Array.Empty<float>();
    private float[] _measuredRowSizes = Array.Empty<float>();
    private float[] _columnOffsets = Array.Empty<float>();
    private float[] _rowOffsets = Array.Empty<float>();
    private ChildLayoutMetadata[] _childLayoutMetadataCache = Array.Empty<ChildLayoutMetadata>();
    private FirstPassMeasureRecord[] _firstPassMeasureRecords = Array.Empty<FirstPassMeasureRecord>();
    private CachedChildMeasureState[] _cachedChildMeasureStates = Array.Empty<CachedChildMeasureState>();
    private bool _childLayoutMetadataDirty = true;
    private SharedSizeScopeState? _sharedSizeScopeState;

    public Grid()
    {
        Log.Debug("[Grid] Grid constructor entered");
        _columnDefinitions.CollectionChanged += OnColumnDefinitionsChanged;
        _rowDefinitions.CollectionChanged += OnRowDefinitionsChanged;
        Log.Debug("[Grid] Grid constructor exiting");
    }

    public ObservableCollection<ColumnDefinition> ColumnDefinitions => _columnDefinitions;

    public ObservableCollection<RowDefinition> RowDefinitions => _rowDefinitions;

    public bool ShowGridLines
    {
        get => GetValue<bool>(ShowGridLinesProperty);
        set => SetValue(ShowGridLinesProperty, value);
    }

    public static int GetRow(UIElement element)
    {
        Log.Debug("[Grid] GetRow called for element");
        return element.GetValue<int>(RowProperty);
    }

    public static void SetRow(UIElement element, int value)
    {
        Log.Debug("[Grid] SetRow called with value={Value}", value);
        element.SetValue(RowProperty, value);
    }

    public static int GetColumn(UIElement element)
    {
        Log.Debug("[Grid] GetColumn called for element");
        return element.GetValue<int>(ColumnProperty);
    }

    public static void SetColumn(UIElement element, int value)
    {
        Log.Debug("[Grid] SetColumn called with value={Value}", value);
        element.SetValue(ColumnProperty, value);
    }

    public static int GetRowSpan(UIElement element)
    {
        Log.Debug("[Grid] GetRowSpan called for element");
        return element.GetValue<int>(RowSpanProperty);
    }

    public static void SetRowSpan(UIElement element, int value)
    {
        Log.Debug("[Grid] SetRowSpan called with value={Value}", value);
        element.SetValue(RowSpanProperty, value);
    }

    public static int GetColumnSpan(UIElement element)
    {
        Log.Debug("[Grid] GetColumnSpan called for element");
        return element.GetValue<int>(ColumnSpanProperty);
    }

    public static void SetColumnSpan(UIElement element, int value)
    {
        Log.Debug("[Grid] SetColumnSpan called with value={Value}", value);
        element.SetValue(ColumnSpanProperty, value);
    }

    public static bool GetIsSharedSizeScope(UIElement element)
    {
        Log.Debug("[Grid] GetIsSharedSizeScope called");
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue<bool>(IsSharedSizeScopeProperty);
    }

    public static void SetIsSharedSizeScope(UIElement element, bool value)
    {
        Log.Debug("[Grid] SetIsSharedSizeScope called with value={Value}", value);
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsSharedSizeScopeProperty, value);
    }

    public override void AddChild(UIElement child)
    {
        Log.Debug("[Grid] AddChild called with child");
        InvalidateChildLayoutMetadataCache();
        base.AddChild(child);
    }

    public override void InsertChild(int index, UIElement child)
    {
        Log.Debug("[Grid] InsertChild called with index={Index}", index);
        InvalidateChildLayoutMetadataCache();
        base.InsertChild(index, child);
    }

    public override bool RemoveChild(UIElement child)
    {
        Log.Debug("[Grid] RemoveChild called with child");
        InvalidateChildLayoutMetadataCache();
        return base.RemoveChild(child);
    }

    public override bool RemoveChildAt(int index)
    {
        Log.Debug("[Grid] RemoveChildAt called with index={Index}", index);
        InvalidateChildLayoutMetadataCache();
        return base.RemoveChildAt(index);
    }

    public override bool MoveChildRange(int oldIndex, int count, int newIndex)
    {
        Log.Debug("[Grid] MoveChildRange called with oldIndex={OldIndex}, count={Count}, newIndex={NewIndex}", oldIndex, count, newIndex);
        InvalidateChildLayoutMetadataCache();
        return base.MoveChildRange(oldIndex, count, newIndex);
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[Grid] OnVisualParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnVisualParentChanged(oldParent, newParent);
        DetachFromSharedSizeScope();
        InvalidateMeasure();
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[Grid] OnLogicalParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnLogicalParentChanged(oldParent, newParent);
        DetachFromSharedSizeScope();
        InvalidateMeasure();
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Grid] OnRender called");
        base.OnRender(spriteBatch);

        if (!ShowGridLines || LayoutSlot.Width <= 0f || LayoutSlot.Height <= 0f)
        {
            Log.Debug("[Grid] OnRender early return: ShowGridLines={ShowGridLines}, Width={Width}, Height={Height}", ShowGridLines, LayoutSlot.Width, LayoutSlot.Height);
            return;
        }

        var lineColor = new Color(120, 120, 120);
        UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, 1f, lineColor, Opacity);

        Log.Debug("[Grid] OnRender drawing column lines, columnOffsets.Length={Length}", _columnOffsets.Length);
        for (var i = 1; i < _columnOffsets.Length; i++)
        {
            var x = _columnOffsets[i];
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(x, LayoutSlot.Y, 1f, LayoutSlot.Height), lineColor, Opacity);
        }

        Log.Debug("[Grid] OnRender drawing row lines, rowOffsets.Length={Length}", _rowOffsets.Length);
        for (var i = 1; i < _rowOffsets.Length; i++)
        {
            var y = _rowOffsets[i];
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(LayoutSlot.X, y, LayoutSlot.Width, 1f), lineColor, Opacity);
        }

        Log.Debug("[Grid] OnRender exiting");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Information("[Grid] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var start = Stopwatch.GetTimestamp();
        try
        {
        var columns = PrepareColumnSnapshots(_measureColumns);
        var rows = PrepareRowSnapshots(_measureRows);
        RefreshSharedSizeScopeState();
        ApplySharedSizes(columns, isColumnAxis: true);
        ApplySharedSizes(rows, isColumnAxis: false);
        var childLayoutMetadata = PrepareChildLayoutMetadata(rows, columns);

        ResolveDefinitionSizes(columns, availableSize.X);
        ResolveDefinitionSizes(rows, availableSize.Y);
        EnsureChildMeasureRecordCapacity(childLayoutMetadata.Length);

        Log.Debug("[Grid] MeasureOverride first pass for {Count} children", childLayoutMetadata.Length);
        for (var childMeasureIndex = 0; childMeasureIndex < childLayoutMetadata.Length; childMeasureIndex++)
        {
            ref readonly var metadata = ref childLayoutMetadata[childMeasureIndex];
            var firstPassAvailable = ResolveFirstPassAvailableSize(metadata, rows, columns);
            var desiredSize = MeasureChildOrReuseCachedState(childMeasureIndex, metadata, firstPassAvailable);

            _firstPassMeasureRecords[childMeasureIndex] = new FirstPassMeasureRecord(
                metadata.Cell,
                firstPassAvailable,
                desiredSize,
                metadata.HasExplicitWidth,
                metadata.HasExplicitHeight,
                float.IsPositiveInfinity(firstPassAvailable.X),
                float.IsPositiveInfinity(firstPassAvailable.Y));

            ApplyChildRequirement(
                columns,
                metadata.Cell.Column,
                metadata.Cell.ColumnSpan,
                desiredSize.X,
                !float.IsInfinity(availableSize.X) && !float.IsNaN(availableSize.X));
            ApplyChildRequirement(
                rows,
                metadata.Cell.Row,
                metadata.Cell.RowSpan,
                desiredSize.Y,
                !float.IsInfinity(availableSize.Y) && !float.IsNaN(availableSize.Y));
        }

        FinalizeDefinitionSizes(columns, availableSize.X);
        FinalizeDefinitionSizes(rows, availableSize.Y);
        PublishSharedSizes(columns, isColumnAxis: true);
        PublishSharedSizes(rows, isColumnAxis: false);

        Log.Debug("[Grid] MeasureOverride second pass for {Count} children", childLayoutMetadata.Length);
        for (var childMeasureIndex = 0; childMeasureIndex < childLayoutMetadata.Length; childMeasureIndex++)
        {
            ref readonly var metadata = ref childLayoutMetadata[childMeasureIndex];
            var childAvailable = new Vector2(
                SumRange(columns, metadata.Cell.Column, metadata.Cell.ColumnSpan),
                SumRange(rows, metadata.Cell.Row, metadata.Cell.RowSpan));

            if (ShouldReMeasureChild(_firstPassMeasureRecords[childMeasureIndex], childAvailable))
            {
                Log.Debug("[Grid] MeasureOverride remeasuring child index={Index}", childMeasureIndex);
                MeasureChildOrReuseCachedState(childMeasureIndex, metadata, childAvailable);
            }
        }

        CopySizesToBuffer(columns, ref _measuredColumnSizes);
        CopySizesToBuffer(rows, ref _measuredRowSizes);

        var result = new Vector2(SumSizes(columns), SumSizes(rows));
        Log.Information("[Grid] MeasureOverride exiting with result={Result}", result);
        return result;
        }
        finally
        {
            _measureOverrideElapsedTicks += Stopwatch.GetTimestamp() - start;
        }
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Information("[Grid] ArrangeOverride entered with finalSize={FinalSize}", finalSize);
        var start = Stopwatch.GetTimestamp();
        try
        {
        var columns = PrepareColumnSnapshots(_arrangeColumns);
        var rows = PrepareRowSnapshots(_arrangeRows);
        RefreshSharedSizeScopeState();
        ApplySharedSizes(columns, isColumnAxis: true);
        ApplySharedSizes(rows, isColumnAxis: false);

        ResolveDefinitionSizes(columns, finalSize.X, _measuredColumnSizes);
        ResolveDefinitionSizes(rows, finalSize.Y, _measuredRowSizes);
        SyncActualDefinitionSizes(columns, rows);

        FillOffsets(columns, LayoutSlot.X, ref _columnOffsets);
        FillOffsets(rows, LayoutSlot.Y, ref _rowOffsets);

        Log.Debug("[Grid] ArrangeOverride arranging {Count} children", Children.Count);
        foreach (var child in Children)
        {
            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[Grid] ArrangeOverride skipping non-FrameworkElement child");
                continue;
            }

            var cell = NormalizeCell(child, rows.Count, columns.Count);
            var x = _columnOffsets[cell.Column];
            var y = _rowOffsets[cell.Row];
            var width = SumRange(columns, cell.Column, cell.ColumnSpan);
            var height = SumRange(rows, cell.Row, cell.RowSpan);
            Log.Debug("[Grid] ArrangeOverride arranging child at cell={Cell}, offset=({X},{Y}), size=({Width},{Height})", cell, x, y, width, height);
            frameworkChild.Arrange(new LayoutRect(x, y, width, height));
        }

        Log.Information("[Grid] ArrangeOverride exiting with finalSize={FinalSize}", finalSize);
        return finalSize;
        }
        finally
        {
            _arrangeOverrideElapsedTicks += Stopwatch.GetTimestamp() - start;
        }
    }

    private void SyncActualDefinitionSizes(
        IReadOnlyList<DefinitionSnapshot> arrangedColumns,
        IReadOnlyList<DefinitionSnapshot> arrangedRows)
    {
        Log.Debug("[Grid] SyncActualDefinitionSizes entered with columnCount={ColumnCount}, rowCount={RowCount}", arrangedColumns.Count, arrangedRows.Count);
        for (var i = 0; i < _columnDefinitions.Count; i++)
        {
            _columnDefinitions[i].ActualWidth = i < arrangedColumns.Count
                ? arrangedColumns[i].Size
                : 0f;
            Log.Debug("[Grid] SyncActualDefinitionSizes column {Index} ActualWidth={ActualWidth}", i, _columnDefinitions[i].ActualWidth);
        }

        for (var i = 0; i < _rowDefinitions.Count; i++)
        {
            _rowDefinitions[i].ActualHeight = i < arrangedRows.Count
                ? arrangedRows[i].Size
                : 0f;
            Log.Debug("[Grid] SyncActualDefinitionSizes row {Index} ActualHeight={ActualHeight}", i, _rowDefinitions[i].ActualHeight);
        }
    }

    private static void OnCellPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        Log.Debug("[Grid] OnCellPropertyChanged called with property={Property}", e.Property?.Name);
        if (d is not UIElement element || element.VisualParent is not Grid grid)
        {
            var elementForLog = d as UIElement;
            Log.Debug("[Grid] OnCellPropertyChanged early return: element={Element}, VisualParent={Parent}", elementForLog?.GetType().Name, elementForLog?.VisualParent?.GetType().Name);
            return;
        }

        grid.InvalidateChildLayoutMetadataCache();
        grid.InvalidateMeasure();
    }

    private static void OnIsSharedSizeScopeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        Log.Debug("[Grid] OnIsSharedSizeScopeChanged called with newValue={NewValue}", e.NewValue);
        if (d is not UIElement element)
        {
            Log.Debug("[Grid] OnIsSharedSizeScopeChanged early return: d is not UIElement");
            return;
        }

        InvalidateSharedSizeScopeSubtree(element);
        if (element is FrameworkElement frameworkElement)
        {
            frameworkElement.InvalidateMeasure();
        }
    }

    private void OnColumnDefinitionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[Grid] OnColumnDefinitionsChanged called with action={Action}", e.Action);
        if (e.OldItems != null)
        {
            Log.Debug("[Grid] OnColumnDefinitionsChanged detaching from {Count} old items", e.OldItems.Count);
            foreach (ColumnDefinition definition in e.OldItems)
            {
                definition.Changed -= OnDefinitionChanged;
            }
        }

        if (e.NewItems != null)
        {
            Log.Debug("[Grid] OnColumnDefinitionsChanged attaching to {Count} new items", e.NewItems.Count);
            foreach (ColumnDefinition definition in e.NewItems)
            {
                definition.Changed += OnDefinitionChanged;
            }
        }

        DetachFromSharedSizeScope();
        InvalidateChildLayoutMetadataCache();
        InvalidateMeasure();
    }

    private void OnRowDefinitionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[Grid] OnRowDefinitionsChanged called with action={Action}", e.Action);
        if (e.OldItems != null)
        {
            Log.Debug("[Grid] OnRowDefinitionsChanged detaching from {Count} old items", e.OldItems.Count);
            foreach (RowDefinition definition in e.OldItems)
            {
                definition.Changed -= OnDefinitionChanged;
            }
        }

        if (e.NewItems != null)
        {
            Log.Debug("[Grid] OnRowDefinitionsChanged attaching to {Count} new items", e.NewItems.Count);
            foreach (RowDefinition definition in e.NewItems)
            {
                definition.Changed += OnDefinitionChanged;
            }
        }

        DetachFromSharedSizeScope();
        InvalidateChildLayoutMetadataCache();
        InvalidateMeasure();
    }

    private void OnDefinitionChanged(object? sender, EventArgs e)
    {
        Log.Debug("[Grid] OnDefinitionChanged called");
        DetachFromSharedSizeScope();
        InvalidateChildLayoutMetadataCache();
        InvalidateMeasure();
    }

    private List<DefinitionSnapshot> PrepareColumnSnapshots(List<DefinitionSnapshot> target)
    {
        Log.Debug("[Grid] PrepareColumnSnapshots entered with target.Count={Count}, columnDefinitions.Count={ColumnCount}", target.Count, _columnDefinitions.Count);
        PrepareDefinitionSnapshots(target, _columnDefinitions.Count);
        if (_columnDefinitions.Count == 0)
        {
            Log.Debug("[Grid] PrepareColumnSnapshots early return: no column definitions, using default star");
            target[0].Reset(GridLength.Star, 0f, float.PositiveInfinity, null);
            return target;
        }

        for (var i = 0; i < _columnDefinitions.Count; i++)
        {
            var definition = _columnDefinitions[i];
            target[i].Reset(
                definition.Width,
                definition.MinWidth,
                definition.MaxWidth,
                definition.Width.IsStar ? null : definition.SharedSizeGroup);
            Log.Debug("[Grid] PrepareColumnSnapshots column {Index} reset: Width={Width}, MinWidth={MinWidth}, MaxWidth={MaxWidth}, SharedSizeGroup={SharedSizeGroup}",
                i, definition.Width, definition.MinWidth, definition.MaxWidth, definition.Width.IsStar ? null : definition.SharedSizeGroup);
        }

        return target;
    }

    private List<DefinitionSnapshot> PrepareRowSnapshots(List<DefinitionSnapshot> target)
    {
        Log.Debug("[Grid] PrepareRowSnapshots entered with target.Count={Count}, rowDefinitions.Count={RowCount}", target.Count, _rowDefinitions.Count);
        PrepareDefinitionSnapshots(target, _rowDefinitions.Count);
        if (_rowDefinitions.Count == 0)
        {
            Log.Debug("[Grid] PrepareRowSnapshots early return: no row definitions, using default star");
            target[0].Reset(GridLength.Star, 0f, float.PositiveInfinity, null);
            return target;
        }

        for (var i = 0; i < _rowDefinitions.Count; i++)
        {
            var definition = _rowDefinitions[i];
            target[i].Reset(
                definition.Height,
                definition.MinHeight,
                definition.MaxHeight,
                definition.Height.IsStar ? null : definition.SharedSizeGroup);
            Log.Debug("[Grid] PrepareRowSnapshots row {Index} reset: Height={Height}, MinHeight={MinHeight}, MaxHeight={MaxHeight}, SharedSizeGroup={SharedSizeGroup}",
                i, definition.Height, definition.MinHeight, definition.MaxHeight, definition.Height.IsStar ? null : definition.SharedSizeGroup);
        }

        return target;
    }

    private static void ResolveDefinitionSizes(
        IReadOnlyList<DefinitionSnapshot> definitions,
        float available,
        IReadOnlyList<float>? measuredSizes = null)
    {
        Log.Debug("[Grid] ResolveDefinitionSizes entered with definitions.Count={Count}, available={Available}, hasMeasuredSizes={HasMeasured}", definitions.Count, available, measuredSizes != null);
        var fixedTotal = 0f;
        var starWeight = 0f;

        for (var i = 0; i < definitions.Count; i++)
        {
            var definition = definitions[i];
            if (definition.Length.IsPixel)
            {
                definition.Size = Clamp(definition.Length.Value, definition.EffectiveMin, definition.Max);
                fixedTotal += definition.Size;
                Log.Debug("[Grid] ResolveDefinitionSizes definition {Index} pixel: Size={Size}, fixedTotal={FixedTotal}", i, definition.Size, fixedTotal);
                continue;
            }

            if (definition.Length.IsAuto)
            {
                var measured = measuredSizes != null && i < measuredSizes.Count ? measuredSizes[i] : definition.Size;
                definition.Size = Clamp(measured, definition.EffectiveMin, definition.Max);
                fixedTotal += definition.Size;
                Log.Debug("[Grid] ResolveDefinitionSizes definition {Index} auto: measured={Measured}, Size={Size}, fixedTotal={FixedTotal}", i, measured, definition.Size, fixedTotal);
                continue;
            }

            definition.Size = Clamp(definition.Size, definition.EffectiveMin, definition.Max);
            starWeight += MathF.Max(0.0001f, definition.Length.Value);
            Log.Debug("[Grid] ResolveDefinitionSizes definition {Index} star: Size={Size}, starWeight={StarWeight}", i, definition.Size, starWeight);
        }

        if (starWeight <= 0f)
        {
            Log.Debug("[Grid] ResolveDefinitionSizes early return: starWeight={StarWeight} <= 0", starWeight);
            return;
        }

        if (float.IsInfinity(available) || float.IsNaN(available))
        {
            Log.Debug("[Grid] ResolveDefinitionSizes early return: available={Available} is infinite or NaN", available);
            return;
        }

        var remaining = MathF.Max(0f, available - fixedTotal);
        Log.Debug("[Grid] ResolveDefinitionSizes distributing remaining={Remaining} across star definitions", remaining);
        for (var i = 0; i < definitions.Count; i++)
        {
            var definition = definitions[i];
            if (!definition.Length.IsStar)
            {
                continue;
            }

            var weight = MathF.Max(0.0001f, definition.Length.Value);
            var share = remaining * (weight / starWeight);
            definition.Size = Clamp(MathF.Max(definition.Size, share), definition.EffectiveMin, definition.Max);
            Log.Debug("[Grid] ResolveDefinitionSizes star definition {Index}: weight={Weight}, share={Share}, Size={Size}", i, weight, share, definition.Size);
        }

        NormalizeDefinitionOverflow(definitions, available);
    }

    private static void ApplyChildRequirement(
        IReadOnlyList<DefinitionSnapshot> definitions,
        int start,
        int span,
        float requiredSize,
        bool hasFiniteConstraint)
    {
        Log.Debug("[Grid] ApplyChildRequirement entered: start={Start}, span={Span}, requiredSize={RequiredSize}, hasFiniteConstraint={HasFiniteConstraint}", start, span, requiredSize, hasFiniteConstraint);
        if (requiredSize <= 0f || float.IsNaN(requiredSize) || float.IsInfinity(requiredSize))
        {
            Log.Debug("[Grid] ApplyChildRequirement early return: invalid requiredSize={RequiredSize}", requiredSize);
            return;
        }

        var end = Math.Min(definitions.Count, start + span);
        var current = 0f;
        for (var i = start; i < end; i++)
        {
            current += definitions[i].Size;
        }

        var extra = requiredSize - current;
        if (extra <= 0f)
        {
            Log.Debug("[Grid] ApplyChildRequirement early return: extra={Extra} <= 0 (current={Current}, required={RequiredSize})", extra, current, requiredSize);
            return;
        }

        Log.Debug("[Grid] ApplyChildRequirement extra={Extra}, hasFiniteConstraint={HasFiniteConstraint}", extra, hasFiniteConstraint);
        if (hasFiniteConstraint && HasDefinitionType(definitions, start, end, static definition => definition.Length.IsStar))
        {
            extra = DistributeExtraSize(definitions, start, end, extra, static definition => definition.Length.IsStar, useStarWeights: true);
            extra = DistributeExtraSize(definitions, start, end, extra, static definition => definition.Length.IsAuto);
            extra = DistributeExtraSize(definitions, start, end, extra, static _ => true);
            Log.Debug("[Grid] ApplyChildRequirement finite constraint path result extra={Extra}", extra);
            return;
        }

        extra = DistributeExtraSize(definitions, start, end, extra, static definition => definition.Length.IsAuto);
        extra = DistributeExtraSize(definitions, start, end, extra, static definition => !definition.Length.IsPixel, useStarWeights: true);
        var fallback = definitions[end - 1];
        fallback.Size = Clamp(fallback.Size + extra, fallback.EffectiveMin, fallback.Max);
        Log.Debug("[Grid] ApplyChildRequirement fallback adjustment: fallback.Size={Size}", fallback.Size);
    }

    private static void FinalizeDefinitionSizes(IReadOnlyList<DefinitionSnapshot> definitions, float available)
    {
        Log.Debug("[Grid] FinalizeDefinitionSizes entered with available={Available}", available);
        ResolveDefinitionSizes(definitions, available);
    }

    private static void NormalizeDefinitionOverflow(IReadOnlyList<DefinitionSnapshot> definitions, float available)
    {
        Log.Debug("[Grid] NormalizeDefinitionOverflow entered with available={Available}", available);
        if (float.IsInfinity(available) || float.IsNaN(available) || available < 0f)
        {
            Log.Debug("[Grid] NormalizeDefinitionOverflow early return: available={Available} invalid", available);
            return;
        }

        var total = SumSizes(definitions);
        var overflow = total - available;
        if (overflow <= 0f)
        {
            Log.Debug("[Grid] NormalizeDefinitionOverflow early return: overflow={Overflow} <= 0 (total={Total})", overflow, total);
            return;
        }

        Log.Information("[Grid] NormalizeDefinitionOverflow overflow={Overflow}, total={Total}, available={Available}", overflow, total, available);
        overflow = ReduceOverflow(definitions, overflow, static definition => definition.Length.IsStar);
        overflow = ReduceOverflow(definitions, overflow, static definition => definition.Length.IsAuto);
        ReduceOverflow(definitions, overflow, static definition => definition.Length.IsPixel);
    }

    private static float ReduceOverflow(
        IReadOnlyList<DefinitionSnapshot> definitions,
        float overflow,
        Predicate<DefinitionSnapshot> match)
    {
        Log.Debug("[Grid] ReduceOverflow entered with overflow={Overflow}", overflow);
        if (overflow <= 0f)
        {
            Log.Debug("[Grid] ReduceOverflow early return: overflow <= 0");
            return 0f;
        }

        var shrinkableTotal = 0f;
        for (var i = 0; i < definitions.Count; i++)
        {
            var definition = definitions[i];
            if (!match(definition))
            {
                continue;
            }

            shrinkableTotal += MathF.Max(0f, definition.Size - definition.EffectiveMin);
        }

        if (shrinkableTotal <= 0f)
        {
            Log.Debug("[Grid] ReduceOverflow early return: shrinkableTotal={ShrinkableTotal} <= 0", shrinkableTotal);
            return overflow;
        }

        var shrinkTarget = MathF.Min(overflow, shrinkableTotal);
        Log.Debug("[Grid] ReduceOverflow shrinkTarget={ShrinkTarget}, shrinkableTotal={ShrinkableTotal}", shrinkTarget, shrinkableTotal);
        for (var i = 0; i < definitions.Count; i++)
        {
            var definition = definitions[i];
            if (!match(definition))
            {
                continue;
            }

            var shrinkable = MathF.Max(0f, definition.Size - definition.EffectiveMin);
            if (shrinkable <= 0f)
            {
                continue;
            }

            var portion = shrinkable / shrinkableTotal;
            definition.Size = Clamp(definition.Size - (shrinkTarget * portion), definition.EffectiveMin, definition.Max);
            Log.Debug("[Grid] ReduceOverflow definition {Index}: shrinkable={Shrinkable}, portion={Portion}, new Size={Size}", i, shrinkable, portion, definition.Size);
        }

        Log.Debug("[Grid] ReduceOverflow exiting with remaining overflow={Overflow}", overflow - shrinkTarget);
        return overflow - shrinkTarget;
    }

    private static void FillOffsets(IReadOnlyList<DefinitionSnapshot> definitions, float origin, ref float[] offsets)
    {
        Log.Debug("[Grid] FillOffsets entered with definitions.Count={Count}, origin={Origin}, offsets.Length={OffsetsLength}", definitions.Count, origin, offsets.Length);
        if (offsets.Length != definitions.Count)
        {
            Log.Debug("[Grid] FillOffsets recreating offsets array: old.Length={Old}, new.Count={New}", offsets.Length, definitions.Count);
            offsets = new float[definitions.Count];
        }

        var current = origin;
        for (var i = 0; i < definitions.Count; i++)
        {
            offsets[i] = current;
            current += definitions[i].Size;
            Log.Debug("[Grid] FillOffsets offset[{Index}]={Offset}", i, offsets[i]);
        }
    }

    private static float SumSizes(IReadOnlyList<DefinitionSnapshot> definitions)
    {
        var total = 0f;
        for (var i = 0; i < definitions.Count; i++)
        {
            total += definitions[i].Size;
        }

        return total;
    }

    private static float SumRange(IReadOnlyList<DefinitionSnapshot> definitions, int start, int span)
    {
        var end = Math.Min(definitions.Count, start + span);
        var total = 0f;
        for (var i = start; i < end; i++)
        {
            total += definitions[i].Size;
        }

        return total;
    }

    private static bool RequiresAutoMeasurement(IReadOnlyList<DefinitionSnapshot> definitions, int start, int span)
    {
        var end = Math.Min(definitions.Count, start + span);
        for (var i = start; i < end; i++)
        {
            if (definitions[i].Length.IsAuto)
            {
                return true;
            }
        }

        return false;
    }

    private static void CopySizesToBuffer(IReadOnlyList<DefinitionSnapshot> definitions, ref float[] buffer)
    {
        Log.Debug("[Grid] CopySizesToBuffer entered with definitions.Count={Count}, buffer.Length={BufferLength}", definitions.Count, buffer.Length);
        if (buffer.Length != definitions.Count)
        {
            Log.Debug("[Grid] CopySizesToBuffer recreating buffer: old.Length={Old}, new.Count={New}", buffer.Length, definitions.Count);
            buffer = new float[definitions.Count];
        }

        for (var i = 0; i < definitions.Count; i++)
        {
            buffer[i] = definitions[i].Size;
        }
    }

    private void EnsureChildMeasureRecordCapacity(int capacity)
    {
        Log.Debug("[Grid] EnsureChildMeasureRecordCapacity entered with capacity={Capacity}", capacity);
        if (_firstPassMeasureRecords.Length >= capacity)
        {
            if (_cachedChildMeasureStates.Length >= capacity)
            {
                Log.Debug("[Grid] EnsureChildMeasureRecordCapacity early return: both arrays already sufficient");
                return;
            }
        }

        if (_firstPassMeasureRecords.Length < capacity)
        {
            Log.Debug("[Grid] EnsureChildMeasureRecordCapacity resizing _firstPassMeasureRecords: {Old} -> {New}", _firstPassMeasureRecords.Length, capacity);
            _firstPassMeasureRecords = new FirstPassMeasureRecord[capacity];
        }

        if (_cachedChildMeasureStates.Length < capacity)
        {
            Log.Debug("[Grid] EnsureChildMeasureRecordCapacity resizing _cachedChildMeasureStates: {Old} -> {New}", _cachedChildMeasureStates.Length, capacity);
            _cachedChildMeasureStates = new CachedChildMeasureState[capacity];
        }
    }

    private ChildLayoutMetadata[] PrepareChildLayoutMetadata(
        IReadOnlyList<DefinitionSnapshot> rows,
        IReadOnlyList<DefinitionSnapshot> columns)
    {
        Log.Debug("[Grid] PrepareChildLayoutMetadata entered with rows.Count={RowCount}, columns.Count={ColumnCount}", rows.Count, columns.Count);
        var frameworkChildCount = CountFrameworkChildren();
        if (_childLayoutMetadataCache.Length != frameworkChildCount)
        {
            Log.Debug("[Grid] PrepareChildLayoutMetadata cache miss: old.Length={Old}, new.Count={New}", _childLayoutMetadataCache.Length, frameworkChildCount);
            _childLayoutMetadataCache = new ChildLayoutMetadata[frameworkChildCount];
            _childLayoutMetadataDirty = true;
        }

        var metadataIndex = 0;
        foreach (var child in Children)
        {
            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[Grid] PrepareChildLayoutMetadata skipping non-FrameworkElement child");
                continue;
            }

            ref var metadata = ref _childLayoutMetadataCache[metadataIndex];
            if (_childLayoutMetadataDirty || !ReferenceEquals(metadata.Child, frameworkChild))
            {
                var cell = NormalizeCell(child, rows.Count, columns.Count);
                metadata = new ChildLayoutMetadata(
                    frameworkChild,
                    cell,
                    HasAutoDefinition(columns, cell.Column, cell.ColumnSpan),
                    HasAutoDefinition(rows, cell.Row, cell.RowSpan),
                    HasStarDefinition(columns, cell.Column, cell.ColumnSpan),
                    HasStarDefinition(rows, cell.Row, cell.RowSpan),
                    HasExplicitSize(frameworkChild.Width),
                    HasExplicitSize(frameworkChild.Height));
                Log.Debug("[Grid] PrepareChildLayoutMetadata metadata[{Index}] created/updated: Cell={Cell}, HasAutoWidth={HasAutoWidth}, HasAutoHeight={HasAutoHeight}, HasStarWidth={HasStarWidth}, HasStarHeight={HasStarHeight}",
                    metadataIndex, cell, metadata.HasAutoWidth, metadata.HasAutoHeight, metadata.HasStarWidth, metadata.HasStarHeight);
            }
            else
            {
                metadata = metadata with
                {
                    HasExplicitWidth = HasExplicitSize(frameworkChild.Width),
                    HasExplicitHeight = HasExplicitSize(frameworkChild.Height)
                };
                Log.Debug("[Grid] PrepareChildLayoutMetadata metadata[{Index}] updated HasExplicitWidth={HasExplicitWidth}, HasExplicitHeight={HasExplicitHeight}",
                    metadataIndex, metadata.HasExplicitWidth, metadata.HasExplicitHeight);
            }

            metadataIndex++;
        }

        _childLayoutMetadataDirty = false;
        return _childLayoutMetadataCache;
    }

    private static Vector2 ResolveFirstPassAvailableSize(
        in ChildLayoutMetadata metadata,
        IReadOnlyList<DefinitionSnapshot> rows,
        IReadOnlyList<DefinitionSnapshot> columns)
    {
        Log.Debug("[Grid] ResolveFirstPassAvailableSize entered for child");
        var width = SumRange(columns, metadata.Cell.Column, metadata.Cell.ColumnSpan);
        if (metadata.HasAutoWidth)
        {
            width = metadata.HasExplicitWidth
                ? ResolveExplicitMeasureAvailable(metadata.Child.Width, metadata.Child.Margin.Horizontal)
                : metadata.HasStarWidth ? width : float.PositiveInfinity;
            Log.Debug("[Grid] ResolveFirstPassAvailableSize auto width resolved to {Width} (HasExplicitWidth={HasExplicit}, HasStarWidth={HasStar})", width, metadata.HasExplicitWidth, metadata.HasStarWidth);
        }

        var height = SumRange(rows, metadata.Cell.Row, metadata.Cell.RowSpan);
        if (metadata.HasAutoHeight)
        {
            height = metadata.HasExplicitHeight
                ? ResolveExplicitMeasureAvailable(metadata.Child.Height, metadata.Child.Margin.Vertical)
                : metadata.HasStarHeight ? height : float.PositiveInfinity;
            Log.Debug("[Grid] ResolveFirstPassAvailableSize auto height resolved to {Height} (HasExplicitHeight={HasExplicit}, HasStarHeight={HasStar})", height, metadata.HasExplicitHeight, metadata.HasStarHeight);
        }

        return new Vector2(width, height);
    }

    private static float ResolveExplicitMeasureAvailable(float explicitSize, float margin)
    {
        Log.Debug("[Grid] ResolveExplicitMeasureAvailable entered with explicitSize={ExplicitSize}, margin={Margin}", explicitSize, margin);
        if (float.IsNaN(explicitSize))
        {
            Log.Debug("[Grid] ResolveExplicitMeasureAvailable returning PositiveInfinity (NaN input)");
            return float.PositiveInfinity;
        }

        var result = MathF.Max(0f, explicitSize + margin);
        Log.Debug("[Grid] ResolveExplicitMeasureAvailable returning {Result}", result);
        return result;
    }

    private static bool ShouldReMeasureChild(in FirstPassMeasureRecord firstPassRecord, Vector2 finalAvailableSize)
    {
        Log.Debug("[Grid] ShouldReMeasureChild entered: firstPassAvailable={FirstPassAvailable}, finalAvailable={FinalAvailable}", firstPassRecord.AvailableSize, finalAvailableSize);
        if (AreSizesClose(firstPassRecord.AvailableSize, finalAvailableSize))
        {
            Log.Debug("[Grid] ShouldReMeasureChild returning false: sizes are close");
            return false;
        }

        var widthRequiresRemeasure = ShouldReMeasureAxis(
            firstPassRecord.AvailableSize.X,
            finalAvailableSize.X,
            firstPassRecord.DesiredSize.X,
            firstPassRecord.HasExplicitWidth,
            firstPassRecord.WidthWasUnconstrained);

        if (widthRequiresRemeasure)
        {
            Log.Debug("[Grid] ShouldReMeasureChild returning true: width requiresremeasure");
            return true;
        }

        var result = ShouldReMeasureAxis(
            firstPassRecord.AvailableSize.Y,
            finalAvailableSize.Y,
            firstPassRecord.DesiredSize.Y,
            firstPassRecord.HasExplicitHeight,
            firstPassRecord.HeightWasUnconstrained);
        Log.Debug("[Grid] ShouldReMeasureChild returning {Result}", result);
        return result;
    }

    private static bool ShouldReMeasureAxis(
        float firstAvailable,
        float finalAvailable,
        float desired,
        bool hasExplicitSize,
        bool firstPassWasUnconstrained)
    {
        Log.Debug("[Grid] ShouldReMeasureAxis entered: firstAvailable={FirstAvailable}, finalAvailable={FinalAvailable}, desired={Desired}, hasExplicitSize={HasExplicit}, firstPassWasUnconstrained={FirstPassWasUnconstrained}",
            firstAvailable, finalAvailable, desired, hasExplicitSize, firstPassWasUnconstrained);
        if (hasExplicitSize || AreFloatsClose(firstAvailable, finalAvailable))
        {
            Log.Debug("[Grid] ShouldReMeasureAxis returning false: hasExplicitSize={HasExplicit} or floats are close", hasExplicitSize);
            return false;
        }

        if (firstPassWasUnconstrained)
        {
            var result = finalAvailable + 0.01f < desired;
            Log.Debug("[Grid] ShouldReMeasureAxis firstPassWasUnconstrained path: returning {Result}", result);
            return result;
        }

        if (desired < firstAvailable - 0.01f && finalAvailable + 0.01f >= desired)
        {
            Log.Debug("[Grid] ShouldReMeasureAxis returning false: desired < firstAvailable - 0.01f && finalAvailable + 0.01f >= desired");
            return false;
        }

        Log.Debug("[Grid] ShouldReMeasureAxis returning true");
        return true;
    }

    private int CountFrameworkChildren()
    {
        var count = 0;
        foreach (var child in Children)
        {
            if (child is FrameworkElement)
            {
                count++;
            }
        }

        return count;
    }

    private static bool HasAutoDefinition(IReadOnlyList<DefinitionSnapshot> definitions, int start, int span)
    {
        var end = Math.Min(definitions.Count, start + span);
        for (var i = start; i < end; i++)
        {
            if (definitions[i].Length.IsAuto)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasStarDefinition(IReadOnlyList<DefinitionSnapshot> definitions, int start, int span)
    {
        var end = Math.Min(definitions.Count, start + span);
        for (var i = start; i < end; i++)
        {
            if (definitions[i].Length.IsStar)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasExplicitSize(float value)
    {
        return !float.IsNaN(value);
    }

    private void InvalidateChildLayoutMetadataCache()
    {
        Log.Debug("[Grid] InvalidateChildLayoutMetadataCache called, setting _childLayoutMetadataDirty=true");
        _childLayoutMetadataDirty = true;
    }

    private Vector2 MeasureChildOrReuseCachedState(
        int childMeasureIndex,
        in ChildLayoutMetadata metadata,
        Vector2 availableSize)
    {
        Log.Debug("[Grid] MeasureChildOrReuseCachedState entered: index={Index}, availableSize={AvailableSize}", childMeasureIndex, availableSize);
        if (!metadata.Child.NeedsMeasure &&
            childMeasureIndex >= 0 &&
            childMeasureIndex < _cachedChildMeasureStates.Length &&
            CanReuseCachedMeasure(_cachedChildMeasureStates[childMeasureIndex], metadata.Child, availableSize))
        {
            Log.Debug("[Grid] MeasureChildOrReuseCachedState reusing cached state for index={Index}, cachedDesiredSize={CachedDesiredSize}", childMeasureIndex, _cachedChildMeasureStates[childMeasureIndex].DesiredSize);
            return _cachedChildMeasureStates[childMeasureIndex].DesiredSize;
        }

        Log.Debug("[Grid] MeasureChildOrReuseCachedState measuring child at index={Index}", childMeasureIndex);
        metadata.Child.Measure(availableSize);
        if (childMeasureIndex >= 0 && childMeasureIndex < _cachedChildMeasureStates.Length)
        {
            _cachedChildMeasureStates[childMeasureIndex] = new CachedChildMeasureState(
                metadata.Child,
                availableSize,
                metadata.Child.DesiredSize,
                metadata.HasExplicitWidth,
                metadata.HasExplicitHeight,
                float.IsPositiveInfinity(availableSize.X),
                float.IsPositiveInfinity(availableSize.Y),
                true);
        }

        Log.Debug("[Grid] MeasureChildOrReuseCachedState exiting with desiredSize={DesiredSize}", metadata.Child.DesiredSize);
        return metadata.Child.DesiredSize;
    }

    private static bool CanReuseCachedMeasure(
        in CachedChildMeasureState cachedState,
        FrameworkElement child,
        Vector2 availableSize)
    {
        Log.Debug("[Grid] CanReuseCachedMeasure entered");
        if (!cachedState.IsValid || !ReferenceEquals(cachedState.Child, child))
        {
            Log.Debug("[Grid] CanReuseCachedMeasure returning false: IsValid={IsValid}, ReferenceEquals={ReferenceEquals}", cachedState.IsValid, ReferenceEquals(cachedState.Child, child));
            return false;
        }

        var xResult = !ShouldReMeasureAxis(
            cachedState.AvailableSize.X,
            availableSize.X,
            cachedState.DesiredSize.X,
            cachedState.HasExplicitWidth,
            cachedState.WidthWasUnconstrained);
        var yResult = !ShouldReMeasureAxis(
            cachedState.AvailableSize.Y,
            availableSize.Y,
            cachedState.DesiredSize.Y,
            cachedState.HasExplicitHeight,
            cachedState.HeightWasUnconstrained);
        Log.Debug("[Grid] CanReuseCachedMeasure returning {Result} (x={XResult}, y={YResult})", xResult && yResult, xResult, yResult);
        return xResult && yResult;
    }

    private static bool AreSizesClose(Vector2 first, Vector2 second)
    {
        return AreFloatsClose(first.X, second.X) && AreFloatsClose(first.Y, second.Y);
    }

    private static bool AreFloatsClose(float first, float second)
    {
        if (float.IsNaN(first) || float.IsNaN(second))
        {
            return float.IsNaN(first) && float.IsNaN(second);
        }

        if (float.IsInfinity(first) || float.IsInfinity(second))
        {
            return float.IsPositiveInfinity(first) == float.IsPositiveInfinity(second) &&
                   float.IsNegativeInfinity(first) == float.IsNegativeInfinity(second);
        }

        return MathF.Abs(first - second) < 0.01f;
    }

    private static void PrepareDefinitionSnapshots(List<DefinitionSnapshot> target, int definitionCount)
    {
        Log.Debug("[Grid] PrepareDefinitionSnapshots entered: target.Count={TargetCount}, definitionCount={DefinitionCount}", target.Count, definitionCount);
        var requiredCount = definitionCount == 0 ? 1 : definitionCount;
        while (target.Count < requiredCount)
        {
            target.Add(new DefinitionSnapshot(GridLength.Star, 0f, float.PositiveInfinity, null));
            Log.Debug("[Grid] PrepareDefinitionSnapshots added default snapshot, target.Count={Count}", target.Count);
        }

        if (target.Count > requiredCount)
        {
            Log.Debug("[Grid] PrepareDefinitionSnapshots removing {Count} excess items", target.Count - requiredCount);
            target.RemoveRange(requiredCount, target.Count - requiredCount);
        }
    }

    private static CellInfo NormalizeCell(UIElement child, int rowCount, int columnCount)
    {
        var row = CoerceIndex(GetRow(child), rowCount);
        var column = CoerceIndex(GetColumn(child), columnCount);
        var rowSpan = CoerceSpan(GetRowSpan(child), row, rowCount);
        var columnSpan = CoerceSpan(GetColumnSpan(child), column, columnCount);
        Log.Debug("[Grid] NormalizeCell: child row={Row}, column={Column}, rowSpan={RowSpan}, columnSpan={ColumnSpan} -> coerced row={CoercedRow}, column={CoercedColumn}, rowSpan={CoercedRowSpan}, columnSpan={CoercedColumnSpan}",
            GetRow(child), GetColumn(child), GetRowSpan(child), GetColumnSpan(child), row, column, rowSpan, columnSpan);
        return new CellInfo(row, column, rowSpan, columnSpan);
    }

    private static int CoerceIndex(int requested, int count)
    {
        Log.Debug("[Grid] CoerceIndex: requested={Requested}, count={Count}", requested, count);
        if (count <= 0)
        {
            Log.Debug("[Grid] CoerceIndex returning 0 (count <= 0)");
            return 0;
        }

        if (requested < 0)
        {
            Log.Debug("[Grid] CoerceIndex returning 0 (requested < 0)");
            return 0;
        }

        if (requested >= count)
        {
            Log.Debug("[Grid] CoerceIndex returning {Result} (requested >= count)", count - 1);
            return count - 1;
        }

        Log.Debug("[Grid] CoerceIndex returning {Result}", requested);
        return requested;
    }

    private static int CoerceSpan(int requested, int startIndex, int count)
    {
        Log.Debug("[Grid] CoerceSpan: requested={Requested}, startIndex={StartIndex}, count={Count}", requested, startIndex, count);
        if (count <= 0)
        {
            Log.Debug("[Grid] CoerceSpan returning 1 (count <= 0)");
            return 1;
        }

        var maxSpan = count - startIndex;
        if (requested <= 0)
        {
            Log.Debug("[Grid] CoerceSpan returning 1 (requested <= 0)");
            return 1;
        }

        if (requested > maxSpan)
        {
            Log.Debug("[Grid] CoerceSpan returning {Result} (requested > maxSpan)", maxSpan);
            return maxSpan;
        }

        Log.Debug("[Grid] CoerceSpan returning {Result}", requested);
        return requested;
    }

    private static float Clamp(float value, float min, float max)
    {
        if (float.IsNaN(value))
        {
            return min;
        }

        if (float.IsPositiveInfinity(value))
        {
            return max;
        }

        if (float.IsNegativeInfinity(value))
        {
            return min;
        }

        if (value < min)
        {
            return min;
        }

        if (value > max)
        {
            return max;
        }

        return value;
    }

    private void RefreshSharedSizeScopeState()
    {
        Log.Debug("[Grid] RefreshSharedSizeScopeState entered");
        var scopeOwner = FindSharedSizeScopeOwner();
        var nextScopeState = scopeOwner != null
            ? SharedSizeScopes.GetValue(scopeOwner, static _ => new SharedSizeScopeState())
            : null;

        if (ReferenceEquals(_sharedSizeScopeState, nextScopeState))
        {
            Log.Debug("[Grid] RefreshSharedSizeScopeState early return: scope state unchanged");
            return;
        }

        Log.Information("[Grid] RefreshSharedSizeScopeState scope changed: {OldScope} -> {NewScope}", _sharedSizeScopeState?.GetType().Name, nextScopeState?.GetType().Name);
        _sharedSizeScopeState?.RemoveGrid(this);
        _sharedSizeScopeState = nextScopeState;
    }

    private void DetachFromSharedSizeScope()
    {
        Log.Debug("[Grid] DetachFromSharedSizeScope called");
        _sharedSizeScopeState?.RemoveGrid(this);
        _sharedSizeScopeState = null;
    }

    private UIElement? FindSharedSizeScopeOwner()
    {
        Log.Debug("[Grid] FindSharedSizeScopeOwner entered");
        for (UIElement? current = this; current != null; current = current.GetInvalidationParent())
        {
            if (GetIsSharedSizeScope(current))
            {
                Log.Debug("[Grid] FindSharedSizeScopeOwner found owner: {Owner}", current.GetType().Name);
                return current;
            }
        }

        Log.Debug("[Grid] FindSharedSizeScopeOwner found no owner");
        return null;
    }

    private void ApplySharedSizes(IReadOnlyList<DefinitionSnapshot> definitions, bool isColumnAxis)
    {
        Log.Debug("[Grid] ApplySharedSizes entered: isColumnAxis={IsColumnAxis}, definitions.Count={Count}, scopeState={ScopeState}",
            isColumnAxis, definitions.Count, _sharedSizeScopeState?.GetType().Name);
        if (_sharedSizeScopeState == null)
        {
            Log.Debug("[Grid] ApplySharedSizes early return: no shared size scope");
            return;
        }

        for (var i = 0; i < definitions.Count; i++)
        {
            var group = definitions[i].SharedSizeGroup;
            if (string.IsNullOrEmpty(group))
            {
                continue;
            }

            definitions[i].ApplySharedSize(_sharedSizeScopeState.GetSharedSize(group, isColumnAxis));
            Log.Debug("[Grid] ApplySharedSizes definition[{Index}] applied shared size group={Group}", i, group);
        }
    }

    private void PublishSharedSizes(IReadOnlyList<DefinitionSnapshot> definitions, bool isColumnAxis)
    {
        Log.Debug("[Grid] PublishSharedSizes entered: isColumnAxis={IsColumnAxis}, definitions.Count={Count}, scopeState={ScopeState}",
            isColumnAxis, definitions.Count, _sharedSizeScopeState?.GetType().Name);
        if (_sharedSizeScopeState == null)
        {
            Log.Debug("[Grid] PublishSharedSizes early return: no shared size scope");
            return;
        }

        _sharedSizeScopeState.Publish(this, definitions, isColumnAxis);
    }

    private static void InvalidateSharedSizeScopeSubtree(UIElement root)
    {
        Log.Debug("[Grid] InvalidateSharedSizeScopeSubtree entered for root={Root}", root.GetType().Name);
        if (root is Grid grid)
        {
            grid.DetachFromSharedSizeScope();
            grid.InvalidateMeasure();
        }

        foreach (var child in root.GetVisualChildren())
        {
            InvalidateSharedSizeScopeSubtree(child);
        }
    }

    private static bool HasDefinitionType(
        IReadOnlyList<DefinitionSnapshot> definitions,
        int start,
        int end,
        Predicate<DefinitionSnapshot> match)
    {
        for (var i = start; i < end; i++)
        {
            if (match(definitions[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static float DistributeExtraSize(
        IReadOnlyList<DefinitionSnapshot> definitions,
        int start,
        int end,
        float extra,
        Predicate<DefinitionSnapshot> match,
        bool useStarWeights = false)
    {
        Log.Debug("[Grid] DistributeExtraSize entered: start={Start}, end={End}, extra={Extra}, useStarWeights={UseStarWeights}", start, end, extra, useStarWeights);
        if (extra <= 0f)
        {
            Log.Debug("[Grid] DistributeExtraSize early return: extra <= 0");
            return 0f;
        }

        while (extra > 0.01f)
        {
            var candidateCount = 0;
            var totalWeight = 0f;
            for (var i = start; i < end; i++)
            {
                var definition = definitions[i];
                if (!match(definition) || definition.Size >= definition.Max - 0.01f)
                {
                    continue;
                }

                candidateCount++;
                totalWeight += useStarWeights && definition.Length.IsStar
                    ? MathF.Max(0.0001f, definition.Length.Value)
                    : 1f;
            }

            if (candidateCount == 0 || totalWeight <= 0f)
            {
                Log.Debug("[Grid] DistributeExtraSize early return: candidateCount={CandidateCount}, totalWeight={TotalWeight}", candidateCount, totalWeight);
                return extra;
            }

            var remainingExtra = extra;
            var remainingCount = candidateCount;
            var remainingWeight = totalWeight;
            var madeProgress = false;

            Log.Debug("[Grid] DistributeExtraSize distributing: remainingExtra={RemainingExtra}, candidateCount={CandidateCount}, totalWeight={TotalWeight}", remainingExtra, candidateCount, totalWeight);
            for (var i = start; i < end && remainingExtra > 0.01f; i++)
            {
                var definition = definitions[i];
                if (!match(definition) || definition.Size >= definition.Max - 0.01f)
                {
                    continue;
                }

                var weight = useStarWeights && definition.Length.IsStar
                    ? MathF.Max(0.0001f, definition.Length.Value)
                    : 1f;
                var share = useStarWeights
                    ? remainingExtra * (weight / remainingWeight)
                    : remainingExtra / remainingCount;
                var capacity = MathF.Max(0f, definition.Max - definition.Size);
                var added = MathF.Min(share, capacity);
                if (added > 0f)
                {
                    definition.Size = Clamp(definition.Size + added, definition.EffectiveMin, definition.Max);
                    remainingExtra -= added;
                    madeProgress = true;
                    Log.Debug("[Grid] DistributeExtraSize definition[{Index}]: added={Added}, new Size={Size}, remainingExtra={RemainingExtra}", i, added, definition.Size, remainingExtra);
                }

                remainingCount--;
                remainingWeight -= weight;
            }

            extra = remainingExtra;
            if (!madeProgress)
            {
                Log.Debug("[Grid] DistributeExtraSize early return: madeProgress=false");
                return extra;
            }
        }

        Log.Debug("[Grid] DistributeExtraSize exiting with remaining extra={Extra}", extra);
        return extra;
    }

    private sealed class DefinitionSnapshot
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<DefinitionSnapshot>();

        public DefinitionSnapshot(GridLength length, float min, float max, string? sharedSizeGroup)
        {
            Reset(length, min, max, sharedSizeGroup);
        }

        public GridLength Length { get; private set; }

        public float Min { get; private set; }

        public float Max { get; private set; }

        public string? SharedSizeGroup { get; private set; }

        public float SharedSize { get; private set; }

        public float EffectiveMin => MathF.Max(Min, SharedSize);

        public float Size { get; set; }

        public void Reset(GridLength length, float min, float max, string? sharedSizeGroup)
        {
            Log.Debug("[Grid] DefinitionSnapshot.Reset called: length={Length}, min={Min}, max={Max}, sharedSizeGroup={SharedSizeGroup}",
                length, min, max, sharedSizeGroup);
            Length = length;
            Min = min;
            Max = max;
            SharedSizeGroup = sharedSizeGroup;
            SharedSize = 0f;
            Size = 0f;
        }

        public void ApplySharedSize(float sharedSize)
        {
            Log.Debug("[Grid] DefinitionSnapshot.ApplySharedSize called: sharedSize={SharedSize}, current Size={Size}, EffectiveMin={EffectiveMin}",
                sharedSize, Size, EffectiveMin);
            SharedSize = MathF.Max(0f, sharedSize);
            if (Size < EffectiveMin)
            {
                Size = EffectiveMin;
                Log.Debug("[Grid] DefinitionSnapshot.ApplySharedSize adjusted Size to EffectiveMin={EffectiveMin}", Size);
            }
        }
    }

    private readonly struct CellInfo
    {
        public CellInfo(int row, int column, int rowSpan, int columnSpan)
        {
            Row = row;
            Column = column;
            RowSpan = rowSpan;
            ColumnSpan = columnSpan;
        }

        public int Row { get; }

        public int Column { get; }

        public int RowSpan { get; }

        public int ColumnSpan { get; }
    }

    private readonly record struct ChildLayoutMetadata(
        FrameworkElement Child,
        CellInfo Cell,
        bool HasAutoWidth,
        bool HasAutoHeight,
        bool HasStarWidth,
        bool HasStarHeight,
        bool HasExplicitWidth,
        bool HasExplicitHeight);

    private readonly record struct FirstPassMeasureRecord(
        CellInfo Cell,
        Vector2 AvailableSize,
        Vector2 DesiredSize,
        bool HasExplicitWidth,
        bool HasExplicitHeight,
        bool WidthWasUnconstrained,
        bool HeightWasUnconstrained);

    private readonly record struct CachedChildMeasureState(
        FrameworkElement Child,
        Vector2 AvailableSize,
        Vector2 DesiredSize,
        bool HasExplicitWidth,
        bool HasExplicitHeight,
        bool WidthWasUnconstrained,
        bool HeightWasUnconstrained,
        bool IsValid);

    internal static GridTimingSnapshot GetTimingSnapshotForTests()
    {
        Log.Debug("[Grid] GetTimingSnapshotForTests called");
        return new GridTimingSnapshot(_measureOverrideElapsedTicks, _arrangeOverrideElapsedTicks);
    }

    internal static void ResetTimingForTests()
    {
        Log.Debug("[Grid] ResetTimingForTests called");
        _measureOverrideElapsedTicks = 0;
        _arrangeOverrideElapsedTicks = 0;
    }

    private sealed class SharedSizeScopeState
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<SharedSizeScopeState>();
        private readonly Dictionary<string, SharedAxisState> _columnGroups = new(StringComparer.Ordinal);
        private readonly Dictionary<string, SharedAxisState> _rowGroups = new(StringComparer.Ordinal);

        public float GetSharedSize(string sharedSizeGroup, bool isColumnAxis)
        {
            var registry = isColumnAxis ? _columnGroups : _rowGroups;
            return registry.TryGetValue(sharedSizeGroup, out var axisState)
                ? axisState.MaxSize
                : 0f;
        }

        public void Publish(Grid grid, IReadOnlyList<DefinitionSnapshot> definitions, bool isColumnAxis)
        {
            Log.Debug("[Grid] SharedSizeScopeState.Publish called: isColumnAxis={IsColumnAxis}, definitions.Count={Count}", isColumnAxis, definitions.Count);
            var registry = isColumnAxis ? _columnGroups : _rowGroups;
            RemoveGridFromRegistry(grid, registry);

            var contributions = new Dictionary<string, float>(StringComparer.Ordinal);
            for (var i = 0; i < definitions.Count; i++)
            {
                var group = definitions[i].SharedSizeGroup;
                if (string.IsNullOrEmpty(group))
                {
                    continue;
                }

                var size = definitions[i].Size;
                if (contributions.TryGetValue(group, out var existing))
                {
                    contributions[group] = MathF.Max(existing, size);
                }
                else
                {
                    contributions[group] = size;
                }
                Log.Debug("[Grid] SharedSizeScopeState.Publish collected contribution: group={Group}, size={Size}", group, size);
            }

            foreach (var contribution in contributions)
            {
                if (!registry.TryGetValue(contribution.Key, out var axisState))
                {
                    axisState = new SharedAxisState();
                    registry[contribution.Key] = axisState;
                    Log.Debug("[Grid] SharedSizeScopeState.Publish created new SharedAxisState for group={Group}", contribution.Key);
                }

                if (axisState.UpdateContribution(grid, contribution.Value))
                {
                    Log.Debug("[Grid] SharedSizeScopeState.Publish axisState updated, invalidating members for group={Group}", contribution.Key);
                    axisState.InvalidateMembers();
                }
            }

            RemoveEmptyStates(registry);
        }

        public void RemoveGrid(Grid grid)
        {
            Log.Debug("[Grid] SharedSizeScopeState.RemoveGrid called");
            RemoveGridFromRegistry(grid, _columnGroups);
            RemoveGridFromRegistry(grid, _rowGroups);
            RemoveEmptyStates(_columnGroups);
            RemoveEmptyStates(_rowGroups);
        }

        private static void RemoveGridFromRegistry(Grid grid, Dictionary<string, SharedAxisState> registry)
        {
            Log.Debug("[Grid] SharedSizeScopeState.RemoveGridFromRegistry called");
            foreach (var axisState in registry.Values)
            {
                if (axisState.RemoveContribution(grid))
                {
                    Log.Debug("[Grid] SharedSizeScopeState.RemoveGridFromRegistry axisState removed contribution, invalidating members");
                    axisState.InvalidateMembers();
                }
            }
        }

        private static void RemoveEmptyStates(Dictionary<string, SharedAxisState> registry)
        {
            var emptyGroups = new List<string>();
            foreach (var pair in registry)
            {
                if (pair.Value.IsEmpty)
                {
                    emptyGroups.Add(pair.Key);
                }
            }

            if (emptyGroups.Count > 0)
            {
                Log.Debug("[Grid] SharedSizeScopeState.RemoveEmptyStates removing {Count} empty groups", emptyGroups.Count);
            }
            for (var i = 0; i < emptyGroups.Count; i++)
            {
                registry.Remove(emptyGroups[i]);
            }
        }
    }

    private sealed class SharedAxisState
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<SharedAxisState>();
        private readonly Dictionary<Grid, float> _contributions = new();

        public float MaxSize { get; private set; }

        public bool IsEmpty => _contributions.Count == 0;

        public bool UpdateContribution(Grid grid, float size)
        {
            Log.Debug("[Grid] SharedAxisState.UpdateContribution called: grid={Grid}, size={Size}", grid.GetType().Name, size);
            _contributions[grid] = size;
            return RecalculateMaxSize();
        }

        public bool RemoveContribution(Grid grid)
        {
            Log.Debug("[Grid] SharedAxisState.RemoveContribution called");
            if (!_contributions.Remove(grid))
            {
                Log.Debug("[Grid] SharedAxisState.RemoveContribution early return: grid not found");
                return false;
            }

            return RecalculateMaxSize();
        }

        public void InvalidateMembers()
        {
            Log.Debug("[Grid] SharedAxisState.InvalidateMembers called for {Count} grids", _contributions.Count);
            foreach (var grid in _contributions.Keys)
            {
                grid.InvalidateMeasure();
                grid.InvalidateArrange();
            }
        }

        private bool RecalculateMaxSize()
        {
            Log.Debug("[Grid] SharedAxisState.RecalculateMaxSize called");
            var nextMax = 0f;
            foreach (var contribution in _contributions.Values)
            {
                if (contribution > nextMax)
                {
                    nextMax = contribution;
                }
            }

            if (MathF.Abs(MaxSize - nextMax) < 0.01f)
            {
                Log.Debug("[Grid] SharedAxisState.RecalculateMaxSize early return: MaxSize unchanged={MaxSize}", MaxSize);
                return false;
            }

            MaxSize = nextMax;
            Log.Information("[Grid] SharedAxisState.RecalculateMaxSize updated MaxSize={MaxSize}", MaxSize);
            return true;
        }
    }
}

internal readonly record struct GridTimingSnapshot(
    long MeasureOverrideElapsedTicks,
    long ArrangeOverrideElapsedTicks);
