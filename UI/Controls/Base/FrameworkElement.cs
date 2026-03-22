using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class FrameworkElement : UIElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<FrameworkElement>();

    static FrameworkElement()
    {
        Log.Debug("[FrameworkElement] Static constructor initializing");
        ClipToBoundsProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
        Log.Debug("[FrameworkElement] Static constructor completed, ClipToBoundsProperty metadata overridden");
    }

    [ThreadStatic]
    private static List<long>? _activeMeasureChildTickStack;

    private readonly Dictionary<DependencyProperty, object> _dynamicResourceBindings = new();
    private FrameworkElement? _resourceParent;
    private NameScope? _nameScope;
    private Style? _activeImplicitStyle;
    private bool _isApplyingImplicitStyle;

    public static readonly DependencyProperty NameProperty =
        DependencyProperty.Register(nameof(Name), typeof(string), typeof(FrameworkElement), new FrameworkPropertyMetadata(string.Empty));

    public static readonly DependencyProperty DataContextProperty =
        DependencyProperty.Register(
            nameof(DataContext),
            typeof(object),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty WidthProperty =
        DependencyProperty.Register(
            nameof(Width),
            typeof(float),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(float.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure),
            static value => value is float f && (float.IsNaN(f) || f >= 0f));

    public static readonly DependencyProperty HeightProperty =
        DependencyProperty.Register(
            nameof(Height),
            typeof(float),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(float.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure),
            static value => value is float f && (float.IsNaN(f) || f >= 0f));

    public static readonly DependencyProperty MinWidthProperty =
        DependencyProperty.Register(
            nameof(MinWidth),
            typeof(float),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsMeasure),
            static value => value is float f && f >= 0f);

    public static readonly DependencyProperty MinHeightProperty =
        DependencyProperty.Register(
            nameof(MinHeight),
            typeof(float),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsMeasure),
            static value => value is float f && f >= 0f);

    public static readonly DependencyProperty MaxWidthProperty =
        DependencyProperty.Register(
            nameof(MaxWidth),
            typeof(float),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(float.PositiveInfinity, FrameworkPropertyMetadataOptions.AffectsMeasure),
            static value => value is float f && f > 0f);

    public static readonly DependencyProperty MaxHeightProperty =
        DependencyProperty.Register(
            nameof(MaxHeight),
            typeof(float),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(float.PositiveInfinity, FrameworkPropertyMetadataOptions.AffectsMeasure),
            static value => value is float f && f > 0f);

    public static readonly DependencyProperty MarginProperty =
        DependencyProperty.Register(
            nameof(Margin),
            typeof(Thickness),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(Thickness.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty HorizontalAlignmentProperty =
        DependencyProperty.Register(
            nameof(HorizontalAlignment),
            typeof(HorizontalAlignment),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(HorizontalAlignment.Stretch, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VerticalAlignmentProperty =
        DependencyProperty.Register(
            nameof(VerticalAlignment),
            typeof(VerticalAlignment),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(VerticalAlignment.Stretch, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty StyleProperty =
        DependencyProperty.Register(
            nameof(Style),
            typeof(Style),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BindingGroupProperty =
        DependencyProperty.Register(
            nameof(BindingGroup),
            typeof(BindingGroup),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty FontFamilyProperty =
        DependencyProperty.Register(
            nameof(FontFamily),
            typeof(string),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty FontSizeProperty =
        DependencyProperty.Register(
            nameof(FontSize),
            typeof(float),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(
                12f,
                FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontWeightProperty =
        DependencyProperty.Register(
            nameof(FontWeight),
            typeof(string),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata("Normal", FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty FontStyleProperty =
        DependencyProperty.Register(
            nameof(FontStyle),
            typeof(string),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata("Normal", FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty CursorProperty =
        DependencyProperty.Register(
            nameof(Cursor),
            typeof(string),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(string.Empty));

    public static readonly DependencyProperty SnapsToDevicePixelsProperty =
        DependencyProperty.Register(
            nameof(SnapsToDevicePixels),
            typeof(bool),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty UseLayoutRoundingProperty =
        DependencyProperty.Register(
            nameof(UseLayoutRounding),
            typeof(bool),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty FocusableProperty =
        DependencyProperty.Register(
            nameof(Focusable),
            typeof(bool),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty RecognizesAccessKeyProperty =
        DependencyProperty.Register(
            nameof(RecognizesAccessKey),
            typeof(bool),
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(false));

    private bool _isMeasureValid;
    private bool _isArrangeValid;
    private Vector2 _previousAvailableSize = new(float.NaN, float.NaN);
    private LayoutRect _arrangeRect;
    private int _measureCallCount;
    private int _arrangeCallCount;
    private int _measureWorkCount;
    private int _arrangeWorkCount;
    private long _measureElapsedTicks;
    private long _measureExclusiveElapsedTicks;
    private long _arrangeElapsedTicks;

    public FrameworkElement()
    {
        Resources.Changed += OnResourcesChanged;
    }

    public event EventHandler? Initialized;

    public event EventHandler? Loaded;

    public event EventHandler? Unloaded;

    public event EventHandler? LayoutUpdated;

    internal event EventHandler? ResourceScopeInvalidated;

    public string Name
    {
        get => GetValue<string>(NameProperty) ?? string.Empty;
        set => SetValue(NameProperty, value);
    }

    public object? DataContext
    {
        get => GetValue(DataContextProperty);
        set => SetValue(DataContextProperty, value);
    }

    public float Width
    {
        get => GetValue<float>(WidthProperty);
        set => SetValue(WidthProperty, value);
    }

    public float Height
    {
        get => GetValue<float>(HeightProperty);
        set => SetValue(HeightProperty, value);
    }

    public float MinWidth
    {
        get => GetValue<float>(MinWidthProperty);
        set => SetValue(MinWidthProperty, value);
    }

    public float MinHeight
    {
        get => GetValue<float>(MinHeightProperty);
        set => SetValue(MinHeightProperty, value);
    }

    public float MaxWidth
    {
        get => GetValue<float>(MaxWidthProperty);
        set => SetValue(MaxWidthProperty, value);
    }

    public float MaxHeight
    {
        get => GetValue<float>(MaxHeightProperty);
        set => SetValue(MaxHeightProperty, value);
    }

    public Thickness Margin
    {
        get => GetValue<Thickness>(MarginProperty);
        set => SetValue(MarginProperty, value);
    }

    public HorizontalAlignment HorizontalAlignment
    {
        get => GetValue<HorizontalAlignment>(HorizontalAlignmentProperty);
        set => SetValue(HorizontalAlignmentProperty, value);
    }

    public VerticalAlignment VerticalAlignment
    {
        get => GetValue<VerticalAlignment>(VerticalAlignmentProperty);
        set => SetValue(VerticalAlignmentProperty, value);
    }

    public Style? Style
    {
        get => GetValue<Style>(StyleProperty);
        set => SetValue(StyleProperty, value);
    }

    public BindingGroup? BindingGroup
    {
        get => GetValue<BindingGroup>(BindingGroupProperty);
        set => SetValue(BindingGroupProperty, value);
    }

    public string FontFamily
    {
        get => GetValue<string>(FontFamilyProperty) ?? string.Empty;
        set => SetValue(FontFamilyProperty, value);
    }

    public float FontSize
    {
        get => GetValue<float>(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public string FontWeight
    {
        get => GetValue<string>(FontWeightProperty) ?? "Normal";
        set => SetValue(FontWeightProperty, value);
    }

    public string FontStyle
    {
        get => GetValue<string>(FontStyleProperty) ?? "Normal";
        set => SetValue(FontStyleProperty, value);
    }

    public string Cursor
    {
        get => GetValue<string>(CursorProperty) ?? string.Empty;
        set => SetValue(CursorProperty, value);
    }

    public bool SnapsToDevicePixels
    {
        get => GetValue<bool>(SnapsToDevicePixelsProperty);
        set => SetValue(SnapsToDevicePixelsProperty, value);
    }

    public bool UseLayoutRounding
    {
        get => GetValue<bool>(UseLayoutRoundingProperty);
        set => SetValue(UseLayoutRoundingProperty, value);
    }

    public bool Focusable
    {
        get => GetValue<bool>(FocusableProperty);
        set => SetValue(FocusableProperty, value);
    }

    public bool RecognizesAccessKey
    {
        get => GetValue<bool>(RecognizesAccessKeyProperty);
        set => SetValue(RecognizesAccessKeyProperty, value);
    }

    public InkkSlinger.ContextMenu? ContextMenu
    {
        get => InkkSlinger.ContextMenu.GetContextMenu(this);
        set => InkkSlinger.ContextMenu.SetContextMenu(this, value);
    }

    public ResourceDictionary Resources { get; } = new();

    public Vector2 DesiredSize { get; private set; }

    public Vector2 RenderSize { get; private set; }

    public float ActualWidth => RenderSize.X;

    public float ActualHeight => RenderSize.Y;

    public bool IsLoaded { get; private set; }

    public int MeasureCallCount => _measureCallCount;

    public int ArrangeCallCount => _arrangeCallCount;

    internal int MeasureWorkCount => _measureWorkCount;

    internal int ArrangeWorkCount => _arrangeWorkCount;

    internal long MeasureElapsedTicksForTests => _measureElapsedTicks;

    internal long MeasureExclusiveElapsedTicksForTests => _measureExclusiveElapsedTicks;

    internal long ArrangeElapsedTicksForTests => _arrangeElapsedTicks;

    internal NameScope? GetLocalNameScope()
    {
        Log.Debug("[FrameworkElement] GetLocalNameScope returning _nameScope={NameScopeExists}", _nameScope != null);
        return _nameScope;
    }

    internal void EnsureNameScope()
    {
        Log.Debug("[FrameworkElement] EnsureNameScope called, _nameScope was null={WasNull}", _nameScope == null);
        _nameScope ??= new NameScope();
        Log.Debug("[FrameworkElement] EnsureNameScope completed, _nameScope initialized={Initialized}", _nameScope != null);
    }

    internal void RegisterNameInLocalScope(string name, object value)
    {
        Log.Debug("[FrameworkElement] RegisterNameInLocalScope name={Name}", name);
        EnsureNameScope();
        _nameScope!.RegisterName(name, value);
        Log.Debug("[FrameworkElement] RegisterNameInLocalScope completed for name={Name}", name);
    }

    public object FindResource(object key)
    {
        Log.Debug("[FrameworkElement] FindResource key={Key}", key);
        if (TryFindResource(key, out var value))
        {
            Log.Debug("[FrameworkElement] FindResource found key={Key}", key);
            return value!;
        }

        Log.Warning("[FrameworkElement] FindResource key not found key={Key}", key);
        throw new KeyNotFoundException($"Resource key '{key}' was not found.");
    }

    public bool TryFindResource(object key, out object? resource)
    {
        Log.Debug("[FrameworkElement] TryFindResource key={Key}", key);
        var result = ResourceResolver.TryFindResource(this, key, out resource);
        Log.Debug("[FrameworkElement] TryFindResource key={Key} found={Found}", key, result);
        return result;
    }

    public void SetResourceReference(DependencyProperty dependencyProperty, object resourceKey)
    {
        Log.Debug("[FrameworkElement] SetResourceReference property={Property} resourceKey={ResourceKey}", dependencyProperty.Name, resourceKey);
        _dynamicResourceBindings[dependencyProperty] = resourceKey;
        Log.Debug("[FrameworkElement] SetResourceReference added binding for property={Property} resourceKey={ResourceKey}", dependencyProperty.Name, resourceKey);
        UpdateResourceBinding(dependencyProperty, resourceKey);
        Log.Debug("[FrameworkElement] SetResourceReference completed for property={Property}", dependencyProperty.Name);
    }

    public void Measure(Vector2 availableSize)
    {
        Log.Debug("[FrameworkElement] Measure entered with availableSize={AvailableSize}", availableSize);
        Dispatcher.VerifyAccess();
        _measureCallCount++;
        Log.Debug("[FrameworkElement] Measure callCount={MeasureCallCount}", _measureCallCount);
        var useLayoutRounding = UseLayoutRounding;
        var effectiveAvailableSize = useLayoutRounding
            ? RoundLayoutSize(availableSize)
            : availableSize;
        Log.Debug("[FrameworkElement] Measure effectiveAvailableSize={EffectiveAvailableSize} useLayoutRounding={UseLayoutRounding}", effectiveAvailableSize, useLayoutRounding);

        if (!IsVisible)
        {
            Log.Information("[FrameworkElement] Measure early return - not visible, setting DesiredSize to Zero");
            _measureWorkCount++;
            DesiredSize = new Vector2(
                0f,
                0f);
            _previousAvailableSize = effectiveAvailableSize;
            _isMeasureValid = true;
            ClearMeasureInvalidation();
            Log.Debug("[FrameworkElement] Measure completed early return for invisible element");
            return;
        }

        if (_isMeasureValid && _previousAvailableSize == effectiveAvailableSize)
        {
            Log.Debug("[FrameworkElement] Measure early return - measure valid and size unchanged previousSize={PreviousAvailableSize}", _previousAvailableSize);
            return;
        }

        if (_isMeasureValid &&
            CanReuseMeasureForAvailableSizeChange(_previousAvailableSize, effectiveAvailableSize))
        {
            Log.Debug("[FrameworkElement] Measure reusing previous measure for availableSize={EffectiveAvailableSize}", effectiveAvailableSize);
            _previousAvailableSize = effectiveAvailableSize;
            return;
        }

        _measureWorkCount++;
        Log.Debug("[FrameworkElement] Measure workCount={MeasureWorkCount}", _measureWorkCount);
        _previousAvailableSize = effectiveAvailableSize;
        var measureStart = Stopwatch.GetTimestamp();
        var measureChildTickStack = _activeMeasureChildTickStack ??= new List<long>();
        measureChildTickStack.Add(0L);

        try
        {
            Log.Debug("[FrameworkElement] Measure executing MeasureOverride");
            var margin = Margin;
            var innerAvailable = new Vector2(
                MathF.Max(0f, effectiveAvailableSize.X - margin.Horizontal),
                MathF.Max(0f, effectiveAvailableSize.Y - margin.Vertical));
            innerAvailable = ConstrainMeasureAvailableSize(innerAvailable);
            Log.Debug("[FrameworkElement] Measure innerAvailable={InnerAvailable} margin={Margin}", innerAvailable, margin);

            var measured = MeasureOverride(innerAvailable);
            Log.Debug("[FrameworkElement] MeasureOverride returned measured={Measured}", measured);
            measured = ApplyExplicitConstraints(measured);
            Log.Debug("[FrameworkElement] ApplyExplicitConstraints returned measured={Measured}", measured);
            if (useLayoutRounding)
            {
                measured = RoundLayoutSize(measured);
                Log.Debug("[FrameworkElement] After layout rounding measured={Measured}", measured);
            }

            var desired = new Vector2(
                measured.X + margin.Horizontal,
                measured.Y + margin.Vertical);
            if (useLayoutRounding)
            {
                desired = RoundLayoutSize(desired);
                Log.Debug("[FrameworkElement] After desired size rounding desired={Desired}", desired);
            }

            DesiredSize = desired;
            Log.Debug("[FrameworkElement] Measure DesiredSize set to={DesiredSize}", DesiredSize);

            _isMeasureValid = true;
            ClearMeasureInvalidation();
            Log.Debug("[FrameworkElement] Measure completed successfully");
        }
        finally
        {
            var totalMeasureTicks = Stopwatch.GetTimestamp() - measureStart;
            var lastIndex = measureChildTickStack.Count - 1;
            var childMeasureTicks = measureChildTickStack[lastIndex];
            measureChildTickStack.RemoveAt(lastIndex);

            _measureElapsedTicks += totalMeasureTicks;
            _measureExclusiveElapsedTicks += Math.Max(0L, totalMeasureTicks - childMeasureTicks);
            Log.Debug("[FrameworkElement] Measure finally block: totalTicks={TotalMeasureTicks} exclusiveTicks={MeasureExclusiveElapsedTicks}", totalMeasureTicks, _measureExclusiveElapsedTicks);

            if (measureChildTickStack.Count > 0)
            {
                measureChildTickStack[^1] += totalMeasureTicks;
                Log.Debug("[FrameworkElement] Measure accumulated ticks to parent: accumulated={AccumulatedTicks}", measureChildTickStack[^1]);
            }
        }
    }

    public void Arrange(LayoutRect finalRect)
    {
        Log.Debug("[FrameworkElement] Arrange entered with finalRect={FinalRect}", finalRect);
        Dispatcher.VerifyAccess();
        _arrangeCallCount++;
        Log.Debug("[FrameworkElement] Arrange callCount={ArrangeCallCount}", _arrangeCallCount);
        var useLayoutRounding = UseLayoutRounding;
        var effectiveFinalRect = useLayoutRounding
            ? RoundLayoutRect(finalRect)
            : finalRect;
        Log.Debug("[FrameworkElement] Arrange effectiveFinalRect={EffectiveFinalRect} useLayoutRounding={UseLayoutRounding}", effectiveFinalRect, useLayoutRounding);

        if (_isArrangeValid &&
            _isMeasureValid &&
            AreRectsEqual(_arrangeRect, effectiveFinalRect))
        {
            Log.Debug("[FrameworkElement] Arrange early return - arrange valid and rect unchanged");
            return;
        }

        _arrangeWorkCount++;
        Log.Debug("[FrameworkElement] Arrange workCount={ArrangeWorkCount}", _arrangeWorkCount);
        _arrangeRect = effectiveFinalRect;
        var arrangeStart = Stopwatch.GetTimestamp();

        if (!IsVisible)
        {
            Log.Information("[FrameworkElement] Arrange early return - not visible, setting RenderSize to Zero");
            SetLayoutSlot(effectiveFinalRect);
            RenderSize = Vector2.Zero;
            _isArrangeValid = true;
            ClearArrangeInvalidation();
            _arrangeElapsedTicks += Stopwatch.GetTimestamp() - arrangeStart;
            Log.Debug("[FrameworkElement] Arrange completed early return for invisible element");
            return;
        }

        if (!_isMeasureValid)
        {
            Log.Debug("[FrameworkElement] Arrange measure needed - _isMeasureValid=false");
            Measure(new Vector2(effectiveFinalRect.Width, effectiveFinalRect.Height));
        }
        else
        {
            var arrangeAvailableSize = new Vector2(effectiveFinalRect.Width, effectiveFinalRect.Height);
            if (ShouldReMeasureForArrange(_previousAvailableSize, arrangeAvailableSize) &&
                !CanReuseMeasureForAvailableSizeChange(_previousAvailableSize, arrangeAvailableSize))
            {
                Log.Debug("[FrameworkElement] Arrange remeasure needed for arrangeAvailableSize={ArrangeAvailableSize}", arrangeAvailableSize);
                Measure(arrangeAvailableSize);
            }
        }

        var margin = Margin;
        var clientX = effectiveFinalRect.X + margin.Left;
        var clientY = effectiveFinalRect.Y + margin.Top;
        var clientWidth = MathF.Max(0f, effectiveFinalRect.Width - margin.Horizontal);
        var clientHeight = MathF.Max(0f, effectiveFinalRect.Height - margin.Vertical);
        Log.Debug("[FrameworkElement] Arrange client area: clientX={ClientX} clientY={ClientY} clientWidth={ClientWidth} clientHeight={ClientHeight}", clientX, clientY, clientWidth, clientHeight);

        var arrangedWidth = ResolveAlignedSize(clientWidth, DesiredSize.X - margin.Horizontal, Width, HorizontalAlignment);
        var arrangedHeight = ResolveAlignedSize(clientHeight, DesiredSize.Y - margin.Vertical, Height, VerticalAlignment);
        Log.Debug("[FrameworkElement] Arrange aligned size before clamp: arrangedWidth={ArrangedWidth} arrangedHeight={ArrangedHeight}", arrangedWidth, arrangedHeight);

        arrangedWidth = Clamp(arrangedWidth, MinWidth, MaxWidth);
        arrangedHeight = Clamp(arrangedHeight, MinHeight, MaxHeight);
        Log.Debug("[FrameworkElement] Arrange after clamp: arrangedWidth={ArrangedWidth} arrangedHeight={ArrangedHeight} MinWidth={MinWidth} MaxWidth={MaxWidth} MinHeight={MinHeight} MaxHeight={MaxHeight}", arrangedWidth, arrangedHeight, MinWidth, MaxWidth, MinHeight, MaxHeight);

        var arrangedX = ResolveAlignedPosition(clientX, clientWidth, arrangedWidth, HorizontalAlignment);
        var arrangedY = ResolveAlignedPosition(clientY, clientHeight, arrangedHeight, VerticalAlignment);
        Log.Debug("[FrameworkElement] Arrange aligned position: arrangedX={ArrangedX} arrangedY={ArrangedY}", arrangedX, arrangedY);

        if (useLayoutRounding)
        {
            var roundedAlignedRect = RoundLayoutRect(new LayoutRect(arrangedX, arrangedY, arrangedWidth, arrangedHeight));
            arrangedX = roundedAlignedRect.X;
            arrangedY = roundedAlignedRect.Y;
            arrangedWidth = roundedAlignedRect.Width;
            arrangedHeight = roundedAlignedRect.Height;
            Log.Debug("[FrameworkElement] Arrange after rounding: arrangedX={ArrangedX} arrangedY={ArrangedY} arrangedWidth={ArrangedWidth} arrangedHeight={ArrangedHeight}", arrangedX, arrangedY, arrangedWidth, arrangedHeight);
        }

        // ArrangeOverride needs the final aligned origin for child layout decisions.
        SetLayoutSlot(new LayoutRect(arrangedX, arrangedY, arrangedWidth, arrangedHeight));
        RenderSize = ArrangeOverride(new Vector2(arrangedWidth, arrangedHeight));
        Log.Debug("[FrameworkElement] ArrangeOverride returned RenderSize={RenderSize}", RenderSize);
        if (useLayoutRounding)
        {
            RenderSize = RoundLayoutSize(RenderSize);
            Log.Debug("[FrameworkElement] RenderSize after rounding={RenderSize}", RenderSize);
        }

        var finalLayoutSlot = new LayoutRect(arrangedX, arrangedY, RenderSize.X, RenderSize.Y);
        if (useLayoutRounding)
        {
            finalLayoutSlot = RoundLayoutRect(finalLayoutSlot);
            RenderSize = new Vector2(finalLayoutSlot.Width, finalLayoutSlot.Height);
            Log.Debug("[FrameworkElement] Final layout slot after rounding: finalLayoutSlot={FinalLayoutSlot} RenderSize={RenderSize}", finalLayoutSlot, RenderSize);
        }

        SetLayoutSlot(finalLayoutSlot);

        _isArrangeValid = true;
        ClearArrangeInvalidation();
        Log.Debug("[FrameworkElement] Arrange LayoutUpdated event raised");
        LayoutUpdated?.Invoke(this, EventArgs.Empty);
        _arrangeElapsedTicks += Stopwatch.GetTimestamp() - arrangeStart;
        Log.Information("[FrameworkElement] Arrange completed RenderSize={RenderSize}", RenderSize);
    }

    public override void InvalidateMeasure()
    {
        Log.Debug("[FrameworkElement] InvalidateMeasure called, setting _isMeasureValid=false");
        Dispatcher.VerifyAccess();
        _isMeasureValid = false;
        base.InvalidateMeasure();
        Log.Debug("[FrameworkElement] InvalidateMeasure completed");
    }

    public override void InvalidateArrange()
    {
        Log.Debug("[FrameworkElement] InvalidateArrange called, setting _isArrangeValid=false");
        Dispatcher.VerifyAccess();
        _isArrangeValid = false;
        base.InvalidateArrange();
        Log.Debug("[FrameworkElement] InvalidateArrange completed");
    }

    public override void InvalidateVisual()
    {
        Log.Debug("[FrameworkElement] InvalidateVisual called");
        Dispatcher.VerifyAccess();
        base.InvalidateVisual();
        Log.Debug("[FrameworkElement] InvalidateVisual completed");
    }

    public void UpdateLayout()
    {
        Log.Debug("[FrameworkElement] UpdateLayout entered, _isMeasureValid={IsMeasureValid} _isArrangeValid={IsArrangeValid}", _isMeasureValid, _isArrangeValid);
        Dispatcher.VerifyAccess();
        if (_isMeasureValid && _isArrangeValid)
        {
            Log.Debug("[FrameworkElement] UpdateLayout early return - layout already valid");
            return;
        }

        if (!_isMeasureValid)
        {
            Log.Debug("[FrameworkElement] UpdateLayout calling Measure for rect={ArrangeRect}", _arrangeRect);
            Measure(new Vector2(_arrangeRect.Width, _arrangeRect.Height));
        }

        if (!_isArrangeValid)
        {
            Log.Debug("[FrameworkElement] UpdateLayout calling Arrange for rect={ArrangeRect}", _arrangeRect);
            Arrange(_arrangeRect);
        }

        var childCount = 0;
        foreach (var child in GetVisualChildren())
        {
            if (child is FrameworkElement frameworkChild)
            {
                childCount++;
                Log.Debug("[FrameworkElement] UpdateLayout recursing to child index={ChildIndex}", childCount);
                frameworkChild.UpdateLayout();
            }
        }
        Log.Debug("[FrameworkElement] UpdateLayout completed, processed {ChildCount} FrameworkElement children", childCount);
    }

    public void RaiseInitialized()
    {
        Log.Debug("[FrameworkElement] RaiseInitialized called");
        Dispatcher.VerifyAccess();
        Log.Debug("[FrameworkElement] RaiseInitialized invoking Initialized event");
        Initialized?.Invoke(this, EventArgs.Empty);
        Log.Debug("[FrameworkElement] RaiseInitialized completed");
    }

    public void RaiseLoaded()
    {
        Log.Debug("[FrameworkElement] RaiseLoaded called, current IsLoaded={IsLoaded}", IsLoaded);
        Dispatcher.VerifyAccess();
        if (IsLoaded)
        {
            Log.Debug("[FrameworkElement] RaiseLoaded early return - already loaded");
            return;
        }

        IsLoaded = true;
        Log.Debug("[FrameworkElement] RaiseLoaded IsLoaded set to true");
        AttachResourceParent(VisualParent as FrameworkElement);
        UiApplication.Current.Resources.Changed += OnApplicationResourcesChanged;
        Log.Debug("[FrameworkElement] RaiseLoaded subscribed to Application.Resources.Changed");
        RefreshResourceBindings();
        Log.Debug("[FrameworkElement] RaiseLoaded RefreshResourceBindings completed");
        UpdateImplicitStyle();
        Log.Debug("[FrameworkElement] RaiseLoaded UpdateImplicitStyle completed");
        Log.Information("[FrameworkElement] RaiseLoaded invoking Loaded event");
        Loaded?.Invoke(this, EventArgs.Empty);
        Log.Information("[FrameworkElement] RaiseLoaded completed, element is now loaded");
    }

    public void RaiseUnloaded()
    {
        Log.Debug("[FrameworkElement] RaiseUnloaded called, current IsLoaded={IsLoaded}", IsLoaded);
        Dispatcher.VerifyAccess();
        if (!IsLoaded)
        {
            Log.Debug("[FrameworkElement] RaiseUnloaded early return - not loaded");
            return;
        }

        IsLoaded = false;
        Log.Debug("[FrameworkElement] RaiseUnloaded IsLoaded set to false");
        DetachResourceParent();
        UiApplication.Current.Resources.Changed -= OnApplicationResourcesChanged;
        Log.Debug("[FrameworkElement] RaiseUnloaded unsubscribed from Application.Resources.Changed");
        Log.Information("[FrameworkElement] RaiseUnloaded invoking Unloaded event");
        Unloaded?.Invoke(this, EventArgs.Empty);
        Log.Information("[FrameworkElement] RaiseUnloaded completed, element is now unloaded");
    }

    protected virtual Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[FrameworkElement] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        Log.Debug("[FrameworkElement] MeasureOverride returning Vector2.Zero (default implementation)");
        return Vector2.Zero;
    }

    protected virtual bool CanReuseMeasureForAvailableSizeChange(Vector2 previousAvailableSize, Vector2 nextAvailableSize)
    {
        Log.Debug("[FrameworkElement] CanReuseMeasureForAvailableSizeChange previousAvailableSize={PreviousAvailableSize} nextAvailableSize={NextAvailableSize}", previousAvailableSize, nextAvailableSize);
        _ = previousAvailableSize;
        _ = nextAvailableSize;
        Log.Debug("[FrameworkElement] CanReuseMeasureForAvailableSizeChange returning false (default implementation)");
        return false;
    }

    protected virtual Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[FrameworkElement] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        Log.Debug("[FrameworkElement] ArrangeOverride returning finalSize (default implementation)");
        return finalSize;
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[FrameworkElement] OnDependencyPropertyChanged property={Property}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);

        if (ReferenceEquals(args.Property, IsVisibleProperty))
        {
            Log.Debug("[FrameworkElement] OnDependencyPropertyChanged IsVisibleProperty changed");
            var visibilityMetadata = VisibilityProperty.GetMetadata(this);
            if (visibilityMetadata.VisibilityAffectsMeasure)
            {
                Log.Debug("[FrameworkElement] OnDependencyPropertyChanged VisibilityAffectsMeasure=true, calling InvalidateMeasure");
                InvalidateMeasure();
            }
        }

        if (args.Property == StyleProperty)
        {
            Log.Debug("[FrameworkElement] OnDependencyPropertyChanged StyleProperty changed");
            if (!IsControlType() && !_isApplyingImplicitStyle)
            {
                Log.Debug("[FrameworkElement] OnDependencyPropertyChanged clearing _activeImplicitStyle");
                _activeImplicitStyle = null;
            }

            if (args.OldValue is Style oldStyle)
            {
                Log.Debug("[FrameworkElement] OnDependencyPropertyChanged detaching oldStyle");
                oldStyle.Detach(this);
            }

            if (args.NewValue is Style newStyle)
            {
                Log.Debug("[FrameworkElement] OnDependencyPropertyChanged applying newStyle");
                newStyle.Apply(this);
            }
        }
        Log.Debug("[FrameworkElement] OnDependencyPropertyChanged completed");
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[FrameworkElement] OnVisualParentChanged oldParent={OldParent} newParent={NewParent}", oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnVisualParentChanged(oldParent, newParent);

        var resourceScopeChanged = HasMaterialResourceScopeChange(oldParent, newParent);
        Log.Debug("[FrameworkElement] OnVisualParentChanged resourceScopeChanged={ResourceScopeChanged}", resourceScopeChanged);
        DetachResourceParent();
        AttachResourceParent(newParent as FrameworkElement);
        if (resourceScopeChanged)
        {
            Log.Debug("[FrameworkElement] OnVisualParentChanged refreshing resources due to scope change");
            RefreshResourceBindings();
            UpdateImplicitStyle();
            RaiseResourceScopeInvalidated();
        }
        if (oldParent is FrameworkElement oldFrameworkParent && oldFrameworkParent.IsLoaded && IsLoaded)
        {
            Log.Debug("[FrameworkElement] OnVisualParentChanged raising Unloaded due to parent unload");
            RaiseUnloaded();
        }

        if (newParent is FrameworkElement newFrameworkParent && newFrameworkParent.IsLoaded && !IsLoaded)
        {
            Log.Debug("[FrameworkElement] OnVisualParentChanged raising Loaded due to new parent loaded");
            RaiseLoaded();
        }
        Log.Debug("[FrameworkElement] OnVisualParentChanged completed");
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[FrameworkElement] OnLogicalParentChanged oldParent={OldParent} newParent={NewParent} VisualParent={VisualParent}", oldParent?.GetType().Name, newParent?.GetType().Name, VisualParent?.GetType().Name);
        base.OnLogicalParentChanged(oldParent, newParent);

        if (VisualParent != null)
        {
            Log.Debug("[FrameworkElement] OnLogicalParentChanged early return - VisualParent exists");
            return;
        }

        var resourceScopeChanged = HasMaterialResourceScopeChange(oldParent, newParent);
        Log.Debug("[FrameworkElement] OnLogicalParentChanged resourceScopeChanged={ResourceScopeChanged}", resourceScopeChanged);
        DetachResourceParent();
        AttachResourceParent(newParent as FrameworkElement);
        if (resourceScopeChanged)
        {
            Log.Debug("[FrameworkElement] OnLogicalParentChanged refreshing resources due to scope change");
            RefreshResourceBindings();
            UpdateImplicitStyle();
            RaiseResourceScopeInvalidated();
        }
        if (oldParent is FrameworkElement oldFrameworkParent && oldFrameworkParent.IsLoaded && IsLoaded)
        {
            Log.Debug("[FrameworkElement] OnLogicalParentChanged raising Unloaded due to parent unload");
            RaiseUnloaded();
        }

        if (newParent is FrameworkElement newFrameworkParent && newFrameworkParent.IsLoaded && !IsLoaded)
        {
            Log.Debug("[FrameworkElement] OnLogicalParentChanged raising Loaded due to new parent loaded");
            RaiseLoaded();
        }
        Log.Debug("[FrameworkElement] OnLogicalParentChanged completed");
    }

    private void RefreshResourceBindings()
    {
        Log.Debug("[FrameworkElement] RefreshResourceBindings called, binding count={BindingCount}", _dynamicResourceBindings.Count);
        var index = 0;
        foreach (var pair in _dynamicResourceBindings)
        {
            Log.Debug("[FrameworkElement] RefreshResourceBindings updating binding index={Index} property={Property}", index, pair.Key.Name);
            UpdateResourceBinding(pair.Key, pair.Value);
            index++;
        }
        Log.Debug("[FrameworkElement] RefreshResourceBindings completed, updated {Count} bindings", index);
    }

    private void UpdateResourceBinding(DependencyProperty dependencyProperty, object resourceKey)
    {
        Log.Debug("[FrameworkElement] UpdateResourceBinding property={Property} resourceKey={ResourceKey}", dependencyProperty.Name, resourceKey);
        if (TryFindResource(resourceKey, out var value))
        {
            Log.Debug("[FrameworkElement] UpdateResourceBinding found resource, setting property={Property}", dependencyProperty.Name);
            SetValue(dependencyProperty, value);
        }
        else
        {
            Log.Debug("[FrameworkElement] UpdateResourceBinding resource not found for key={ResourceKey}", resourceKey);
        }
    }

    private void OnResourcesChanged(object? sender, ResourceDictionaryChangedEventArgs e)
    {
        Log.Debug("[FrameworkElement] OnResourcesChanged sender={Sender} event={Event}", sender?.GetType().Name, e);
        RefreshResourceBindings();
        UpdateImplicitStyle();
        Log.Debug("[FrameworkElement] OnResourcesChanged invoking ResourceScopeInvalidated event");
        ResourceScopeInvalidated?.Invoke(this, EventArgs.Empty);
        NotifyDescendantResourcesChanged();
        Log.Debug("[FrameworkElement] OnResourcesChanged completed");
    }

    private void OnParentResourcesChanged(object? sender, ResourceDictionaryChangedEventArgs e)
    {
        Log.Debug("[FrameworkElement] OnParentResourcesChanged sender={Sender} event={Event}", sender?.GetType().Name, e);
        RefreshResourceBindings();
        UpdateImplicitStyle();
        Log.Debug("[FrameworkElement] OnParentResourcesChanged invoking ResourceScopeInvalidated event");
        ResourceScopeInvalidated?.Invoke(this, EventArgs.Empty);
        NotifyDescendantResourcesChanged();
        Log.Debug("[FrameworkElement] OnParentResourcesChanged completed");
    }

    private void OnApplicationResourcesChanged(object? sender, ResourceDictionaryChangedEventArgs e)
    {
        Log.Debug("[FrameworkElement] OnApplicationResourcesChanged sender={Sender} event={Event}", sender?.GetType().Name, e);
        RefreshResourceBindings();
        UpdateImplicitStyle();
        Log.Debug("[FrameworkElement] OnApplicationResourcesChanged invoking ResourceScopeInvalidated event");
        ResourceScopeInvalidated?.Invoke(this, EventArgs.Empty);
        NotifyDescendantResourcesChanged();
        Log.Debug("[FrameworkElement] OnApplicationResourcesChanged completed");
    }

    private void UpdateImplicitStyle()
    {
        Log.Debug("[FrameworkElement] UpdateImplicitStyle called, IsControlType={IsControlType} currentStyle={Style} activeImplicitStyle={ActiveImplicitStyle}", IsControlType(), Style != null, _activeImplicitStyle != null);
        if (IsControlType() || !ImplicitStylePolicy.ShouldApply(Style, _activeImplicitStyle))
        {
            Log.Debug("[FrameworkElement] UpdateImplicitStyle early return - control type or style policy says not to apply");
            return;
        }

        if (TryFindResource(GetType(), out var resource) && resource is Style style)
        {
            Log.Debug("[FrameworkElement] UpdateImplicitStyle found implicit style={Style}", style != null);
            if (!ReferenceEquals(Style, style))
            {
                Log.Debug("[FrameworkElement] UpdateImplicitStyle applying implicit style");
                _isApplyingImplicitStyle = true;
                try
                {
                    Style = style;
                }
                finally
                {
                    _isApplyingImplicitStyle = false;
                }
            }
            else
            {
                Log.Debug("[FrameworkElement] UpdateImplicitStyle style already applied, no change needed");
            }

            _activeImplicitStyle = style;
            Log.Debug("[FrameworkElement] UpdateImplicitStyle completed with style applied");
            return;
        }

        if (ImplicitStylePolicy.CanClearImplicit(Style, _activeImplicitStyle))
        {
            Log.Debug("[FrameworkElement] UpdateImplicitStyle clearing implicit style");
            _isApplyingImplicitStyle = true;
            try
            {
                Style = null;
            }
            finally
            {
                _isApplyingImplicitStyle = false;
            }
        }

        _activeImplicitStyle = null;
        Log.Debug("[FrameworkElement] UpdateImplicitStyle completed with no implicit style");
    }

    private bool IsControlType()
    {
        var result = this is Control;
        Log.Debug("[FrameworkElement] IsControlType returning {Result}", result);
        return result;
    }

    private void AttachResourceParent(FrameworkElement? parent)
    {
        Log.Debug("[FrameworkElement] AttachResourceParent called, current _resourceParent={CurrentParent} new parent={NewParent}", _resourceParent?.GetType().Name, parent?.GetType().Name);
        if (ReferenceEquals(_resourceParent, parent))
        {
            Log.Debug("[FrameworkElement] AttachResourceParent early return - same parent");
            return;
        }

        if (_resourceParent != null)
        {
            Log.Debug("[FrameworkElement] AttachResourceParent detaching from old parent");
            _resourceParent.Resources.Changed -= OnParentResourcesChanged;
        }

        _resourceParent = parent;
        Log.Debug("[FrameworkElement] AttachResourceParent set _resourceParent={ResourceParentType}", _resourceParent?.GetType().Name);

        if (_resourceParent != null)
        {
            Log.Debug("[FrameworkElement] AttachResourceParent attaching to new parent");
            _resourceParent.Resources.Changed += OnParentResourcesChanged;
        }
        Log.Debug("[FrameworkElement] AttachResourceParent completed");
    }

    private void DetachResourceParent()
    {
        Log.Debug("[FrameworkElement] DetachResourceParent called, _resourceParent={ResourceParent}", _resourceParent?.GetType().Name);
        if (_resourceParent == null)
        {
            Log.Debug("[FrameworkElement] DetachResourceParent early return - no parent to detach");
            return;
        }

        Log.Debug("[FrameworkElement] DetachResourceParent detaching from parent");
        _resourceParent.Resources.Changed -= OnParentResourcesChanged;
        _resourceParent = null;
        Log.Debug("[FrameworkElement] DetachResourceParent completed, _resourceParent now null");
    }

    private void NotifyDescendantResourcesChanged()
    {
        Log.Debug("[FrameworkElement] NotifyDescendantResourcesChanged called");
        var childCount = 0;
        foreach (var child in GetVisualChildren())
        {
            if (child is FrameworkElement frameworkChild)
            {
                childCount++;
                Log.Debug("[FrameworkElement] NotifyDescendantResourcesChanged processing child index={ChildIndex}", childCount);
                if (frameworkChild.RequiresDirectResourceScopeRefresh())
                {
                    Log.Debug("[FrameworkElement] NotifyDescendantResourcesChanged child={ChildIndex} requires direct refresh", childCount);
                    frameworkChild.RefreshResourceBindings();
                    frameworkChild.RaiseResourceScopeInvalidated();
                }

                frameworkChild.NotifyDescendantResourcesChanged();
            }
        }
        Log.Debug("[FrameworkElement] NotifyDescendantResourcesChanged completed, processed {ChildCount} children", childCount);
    }

    private bool RequiresDirectResourceScopeRefresh()
    {
        var result = _dynamicResourceBindings.Count > 0 ||
               HasResourceScopeInvalidatedSubscribers() ||
               ShouldRefreshImplicitStyleFromResourceScope();
        Log.Debug("[FrameworkElement] RequiresDirectResourceScopeRefresh returning {Result} (bindings={BindingCount} hasSubscribers={HasSubscribers} shouldRefreshStyle={ShouldRefresh})", result, _dynamicResourceBindings.Count, HasResourceScopeInvalidatedSubscribers(), ShouldRefreshImplicitStyleFromResourceScope());
        return result;
    }

    private bool HasResourceScopeInvalidatedSubscribers()
    {
        var result = ResourceScopeInvalidated != null;
        Log.Debug("[FrameworkElement] HasResourceScopeInvalidatedSubscribers returning {Result}", result);
        return result;
    }

    private void RaiseResourceScopeInvalidated()
    {
        Log.Debug("[FrameworkElement] RaiseResourceScopeInvalidated invoking event");
        ResourceScopeInvalidated?.Invoke(this, EventArgs.Empty);
        Log.Debug("[FrameworkElement] RaiseResourceScopeInvalidated completed");
    }

    private bool ShouldRefreshImplicitStyleFromResourceScope()
    {
        var result = !IsControlType() && ImplicitStylePolicy.ShouldApply(Style, _activeImplicitStyle);
        Log.Debug("[FrameworkElement] ShouldRefreshImplicitStyleFromResourceScope returning {Result}", result);
        return result;
    }

    private static bool HasMaterialResourceScopeChange(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[FrameworkElement] HasMaterialResourceScopeChange oldParent={OldParent} newParent={NewParent}", oldParent?.GetType().Name, newParent?.GetType().Name);
        var oldAncestors = GetEffectiveResourceAncestors(oldParent);
        var newAncestors = GetEffectiveResourceAncestors(newParent);
        Log.Debug("[FrameworkElement] HasMaterialResourceScopeChange oldAncestorCount={OldCount} newAncestorCount={NewCount}", oldAncestors.Count, newAncestors.Count);
        if (oldAncestors.Count != newAncestors.Count)
        {
            Log.Debug("[FrameworkElement] HasMaterialResourceScopeChange returning true - ancestor count differs");
            return true;
        }

        for (var index = 0; index < oldAncestors.Count; index++)
        {
            if (!ReferenceEquals(oldAncestors[index], newAncestors[index]))
            {
                Log.Debug("[FrameworkElement] HasMaterialResourceScopeChange returning true - ancestor differs at index={Index}", index);
                return true;
            }
        }

        Log.Debug("[FrameworkElement] HasMaterialResourceScopeChange returning false - no material change");
        return false;
    }

    private static List<FrameworkElement> GetEffectiveResourceAncestors(UIElement? parent)
    {
        Log.Debug("[FrameworkElement] GetEffectiveResourceAncestors parent={Parent}", parent?.GetType().Name);
        var ancestors = new List<FrameworkElement>();
        for (var current = parent; current != null; current = current.VisualParent)
        {
            if (current is not FrameworkElement frameworkElement)
            {
                continue;
            }

            if (!HasMaterialResources(frameworkElement.Resources))
            {
                continue;
            }

            ancestors.Add(frameworkElement);
        }
        Log.Debug("[FrameworkElement] GetEffectiveResourceAncestors returning {Count} ancestors", ancestors.Count);
        return ancestors;
    }

    private static bool HasMaterialResources(ResourceDictionary resources)
    {
        var result = resources.Count > 0 || resources.MergedDictionaries.Count > 0;
        Log.Debug("[FrameworkElement] HasMaterialResources returning {Result} (count={Count} mergedCount={MergedCount})", result, resources.Count, resources.MergedDictionaries.Count);
        return result;
    }

    private static float ResolveAlignedSize(
        float available,
        float desired,
        float explicitSize,
        HorizontalAlignment alignment)
    {
        Log.Debug("[FrameworkElement] ResolveAlignedSize(H) available={Available} desired={Desired} explicitSize={ExplicitSize} alignment={Alignment}", available, desired, explicitSize, alignment);
        if (!float.IsNaN(explicitSize))
        {
            Log.Debug("[FrameworkElement] ResolveAlignedSize(H) returning explicitSize={ExplicitSize}", explicitSize);
            return explicitSize;
        }

        if (alignment == HorizontalAlignment.Stretch)
        {
            Log.Debug("[FrameworkElement] ResolveAlignedSize(H) returning available={Available}", available);
            return available;
        }

        var result = MathF.Min(available, MathF.Max(0f, desired));
        Log.Debug("[FrameworkElement] ResolveAlignedSize(H) returning min={Result}", result);
        return result;
    }

    private static float ResolveAlignedSize(
        float available,
        float desired,
        float explicitSize,
        VerticalAlignment alignment)
    {
        Log.Debug("[FrameworkElement] ResolveAlignedSize(V) available={Available} desired={Desired} explicitSize={ExplicitSize} alignment={Alignment}", available, desired, explicitSize, alignment);
        if (!float.IsNaN(explicitSize))
        {
            Log.Debug("[FrameworkElement] ResolveAlignedSize(V) returning explicitSize={ExplicitSize}", explicitSize);
            return explicitSize;
        }

        if (alignment == VerticalAlignment.Stretch)
        {
            Log.Debug("[FrameworkElement] ResolveAlignedSize(V) returning available={Available}", available);
            return available;
        }

        var result = MathF.Min(available, MathF.Max(0f, desired));
        Log.Debug("[FrameworkElement] ResolveAlignedSize(V) returning min={Result}", result);
        return result;
    }

    private static float ResolveAlignedPosition(float start, float available, float size, HorizontalAlignment alignment)
    {
        Log.Debug("[FrameworkElement] ResolveAlignedPosition(H) start={Start} available={Available} size={Size} alignment={Alignment}", start, available, size, alignment);
        var result = alignment switch
        {
            HorizontalAlignment.Center => start + ((available - size) / 2f),
            HorizontalAlignment.Right => start + (available - size),
            _ => start
        };
        Log.Debug("[FrameworkElement] ResolveAlignedPosition(H) returning {Result}", result);
        return result;
    }

    private static float ResolveAlignedPosition(float start, float available, float size, VerticalAlignment alignment)
    {
        Log.Debug("[FrameworkElement] ResolveAlignedPosition(V) start={Start} available={Available} size={Size} alignment={Alignment}", start, available, size, alignment);
        var result = alignment switch
        {
            VerticalAlignment.Center => start + ((available - size) / 2f),
            VerticalAlignment.Bottom => start + (available - size),
            _ => start
        };
        Log.Debug("[FrameworkElement] ResolveAlignedPosition(V) returning {Result}", result);
        return result;
    }

    private Vector2 ApplyExplicitConstraints(Vector2 measured)
    {
        Log.Debug("[FrameworkElement] ApplyExplicitConstraints measured={Measured} Width={Width} Height={Height} MinWidth={MinWidth} MaxWidth={MaxWidth} MinHeight={MinHeight} MaxHeight={MaxHeight}", measured, Width, Height, MinWidth, MaxWidth, MinHeight, MaxHeight);
        var width = float.IsNaN(Width) ? measured.X : Width;
        var height = float.IsNaN(Height) ? measured.Y : Height;

        width = Clamp(width, MinWidth, MaxWidth);
        height = Clamp(height, MinHeight, MaxHeight);

        var result = new Vector2(width, height);
        Log.Debug("[FrameworkElement] ApplyExplicitConstraints returning {Result}", result);
        return result;
    }

    private Vector2 ConstrainMeasureAvailableSize(Vector2 available)
    {
        Log.Debug("[FrameworkElement] ConstrainMeasureAvailableSize available={Available} Width={Width} Height={Height} MinWidth={MinWidth} MaxWidth={MaxWidth} MinHeight={MinHeight} MaxHeight={MaxHeight}", available, Width, Height, MinWidth, MaxWidth, MinHeight, MaxHeight);
        var result = new Vector2(
            ResolveMeasureConstraint(available.X, Width, MinWidth, MaxWidth),
            ResolveMeasureConstraint(available.Y, Height, MinHeight, MaxHeight));
        Log.Debug("[FrameworkElement] ConstrainMeasureAvailableSize returning {Result}", result);
        return result;
    }

    private static float ResolveMeasureConstraint(float available, float explicitSize, float min, float max)
    {
        Log.Debug("[FrameworkElement] ResolveMeasureConstraint available={Available} explicitSize={ExplicitSize} min={Min} max={Max}", available, explicitSize, min, max);
        var constraint = float.IsNaN(explicitSize) ? available : explicitSize;
        Log.Debug("[FrameworkElement] ResolveMeasureConstraint initial constraint={Constraint}", constraint);

        if (float.IsFinite(max))
        {
            constraint = MathF.Min(constraint, max);
            Log.Debug("[FrameworkElement] ResolveMeasureConstraint after max clamp constraint={Constraint}", constraint);
        }

        if (float.IsFinite(constraint))
        {
            constraint = MathF.Max(constraint, min);
            Log.Debug("[FrameworkElement] ResolveMeasureConstraint after min clamp constraint={Constraint}", constraint);
        }

        Log.Debug("[FrameworkElement] ResolveMeasureConstraint returning {Constraint}", constraint);
        return constraint;
    }

    private static float Clamp(float value, float min, float max)
    {
        Log.Debug("[FrameworkElement] Clamp value={Value} min={Min} max={Max}", value, min, max);
        if (value < min)
        {
            Log.Debug("[FrameworkElement] Clamp returning min={Min} (value < min)", min);
            return min;
        }

        if (value > max)
        {
            Log.Debug("[FrameworkElement] Clamp returning max={Max} (value > max)", max);
            return max;
        }

        Log.Debug("[FrameworkElement] Clamp returning value={Value}", value);
        return value;
    }

    private static bool AreRectsEqual(LayoutRect left, LayoutRect right)
    {
        const float epsilon = 0.0001f;
        var result = MathF.Abs(left.X - right.X) <= epsilon &&
               MathF.Abs(left.Y - right.Y) <= epsilon &&
               MathF.Abs(left.Width - right.Width) <= epsilon &&
               MathF.Abs(left.Height - right.Height) <= epsilon;
        Log.Debug("[FrameworkElement] AreRectsEqual left={Left} right={Right} result={Result}", left, right, result);
        return result;
    }

    private static bool AreSizesEqual(Vector2 left, Vector2 right)
    {
        const float epsilon = 0.0001f;
        var result = MathF.Abs(left.X - right.X) <= epsilon &&
               MathF.Abs(left.Y - right.Y) <= epsilon;
        Log.Debug("[FrameworkElement] AreSizesEqual left={Left} right={Right} result={Result}", left, right, result);
        return result;
    }

    private static bool ShouldReMeasureForArrange(Vector2 measuredAvailableSize, Vector2 arrangedAvailableSize)
    {
        Log.Debug("[FrameworkElement] ShouldReMeasureForArrange measuredAvailableSize={Measured} arrangedAvailableSize={Arranged}", measuredAvailableSize, arrangedAvailableSize);
        if (!float.IsFinite(measuredAvailableSize.X) ||
            !float.IsFinite(measuredAvailableSize.Y) ||
            !float.IsFinite(arrangedAvailableSize.X) ||
            !float.IsFinite(arrangedAvailableSize.Y))
        {
            Log.Debug("[FrameworkElement] ShouldReMeasureForArrange returning false - non-finite value detected");
            return false;
        }

        var result = IsFiniteShrink(measuredAvailableSize.X, arrangedAvailableSize.X) ||
               IsFiniteShrink(measuredAvailableSize.Y, arrangedAvailableSize.Y);
        Log.Debug("[FrameworkElement] ShouldReMeasureForArrange returning {Result}", result);
        return result;
    }

    private static bool IsFiniteShrink(float previous, float next)
    {
        var result = float.IsFinite(previous) &&
               float.IsFinite(next) &&
               next + 0.0001f < previous;
        Log.Debug("[FrameworkElement] IsFiniteShrink previous={Previous} next={Next} result={Result}", previous, next, result);
        return result;
    }

    private static LayoutRect RoundLayoutRect(LayoutRect rect)
    {
        Log.Debug("[FrameworkElement] RoundLayoutRect rect={Rect}", rect);
        if (!IsFinite(rect.X) || !IsFinite(rect.Y) || !IsFinite(rect.Width) || !IsFinite(rect.Height))
        {
            var result = new LayoutRect(
                RoundLayoutScalar(rect.X),
                RoundLayoutScalar(rect.Y),
                RoundLayoutScalar(rect.Width),
                RoundLayoutScalar(rect.Height));
            Log.Debug("[FrameworkElement] RoundLayoutRect non-finite values, returning rounded rect={Result}", result);
            return result;
        }

        var left = RoundLayoutScalar(rect.X);
        var top = RoundLayoutScalar(rect.Y);
        var right = RoundLayoutScalar(rect.X + rect.Width);
        var bottom = RoundLayoutScalar(rect.Y + rect.Height);
        var resultRect = new LayoutRect(
            left,
            top,
            MathF.Max(0f, right - left),
            MathF.Max(0f, bottom - top));
        Log.Debug("[FrameworkElement] RoundLayoutRect returning {Result}", resultRect);
        return resultRect;
    }

    private static Vector2 RoundLayoutSize(Vector2 size)
    {
        Log.Debug("[FrameworkElement] RoundLayoutSize size={Size}", size);
        var result = new Vector2(
            RoundLayoutSizeScalar(size.X),
            RoundLayoutSizeScalar(size.Y));
        Log.Debug("[FrameworkElement] RoundLayoutSize returning {Result}", result);
        return result;
    }

    private static float RoundLayoutSizeScalar(float value)
    {
        Log.Debug("[FrameworkElement] RoundLayoutSizeScalar value={Value}", value);
        if (!IsFinite(value))
        {
            Log.Debug("[FrameworkElement] RoundLayoutSizeScalar returning value={Value} (not finite)", value);
            return value;
        }

        var result = MathF.Max(0f, MathF.Round(value));
        Log.Debug("[FrameworkElement] RoundLayoutSizeScalar returning {Result}", result);
        return result;
    }

    private static float RoundLayoutScalar(float value)
    {
        Log.Debug("[FrameworkElement] RoundLayoutScalar value={Value}", value);
        if (!IsFinite(value))
        {
            Log.Debug("[FrameworkElement] RoundLayoutScalar returning value={Value} (not finite)", value);
            return value;
        }

        var result = MathF.Round(value);
        Log.Debug("[FrameworkElement] RoundLayoutScalar returning {Result}", result);
        return result;
    }

    private static bool IsFinite(float value)
    {
        var result = !float.IsNaN(value) && !float.IsInfinity(value);
        Log.Debug("[FrameworkElement] IsFinite value={Value} result={Result}", value, result);
        return result;
    }

}
