using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class DataGridCell : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridCell>();

    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.Register(
            nameof(Content),
            typeof(object),
            typeof(DataGridCell),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    Log.Debug("[DataGridCell] ContentProperty changed for cell, newValue={NewValue}", args.NewValue);
                    if (dependencyObject is not DataGridCell cell || cell._isSynchronizingContentValue)
                    {
                        Log.Debug("[DataGridCell] ContentProperty change skipped: cell is null or already syncing");
                        return;
                    }

                    cell.SyncAliasValue(ContentProperty, ValueProperty, args.NewValue);
                }));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(object),
            typeof(DataGridCell),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    Log.Debug("[DataGridCell] ValueProperty changed for cell, newValue={NewValue}", args.NewValue);
                    if (dependencyObject is not DataGridCell cell || cell._isSynchronizingContentValue)
                    {
                        Log.Debug("[DataGridCell] ValueProperty change skipped: cell is null or already syncing");
                        return;
                    }

                    cell.SyncAliasValue(ValueProperty, ContentProperty, args.NewValue);
                }));

    public new static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(
            nameof(IsSelected),
            typeof(bool),
            typeof(DataGridCell),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(DataGridCell),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(DataGridCell),
            new FrameworkPropertyMetadata(new Color(24, 34, 49), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedBackgroundProperty =
        DependencyProperty.Register(
            nameof(SelectedBackground),
            typeof(Color),
            typeof(DataGridCell),
            new FrameworkPropertyMetadata(new Color(61, 99, 145), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(DataGridCell),
            new FrameworkPropertyMetadata(new Color(57, 80, 111), FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isSynchronizingContentValue;
    private DataGrid? _owner;
    private DataGridRowState? _rowState;
    private DataGridColumnState? _columnState;
    private UIElement? _editorElement;
    private Label? _templateContentLabel;
    private bool _isTemplateTypographyDirty = true;

    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    public object? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public new bool IsSelected
    {
        get => GetValue<bool>(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public new Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public Color SelectedBackground
    {
        get => GetValue<Color>(SelectedBackgroundProperty);
        set => SetValue(SelectedBackgroundProperty, value);
    }

    public new Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    internal int ColumnIndex { get; set; }

    internal DataGridRowState? RowState => _rowState;

    internal DataGridColumnState? ColumnState => _columnState;

    internal UIElement? EditingElement => _editorElement;

    internal bool ShowHorizontalGridLine { get; set; } = true;

    internal bool ShowVerticalGridLine { get; set; } = true;

    internal Color HorizontalGridLineBrush { get; set; } = new Color(57, 80, 111);

    internal Color VerticalGridLineBrush { get; set; } = new Color(57, 80, 111);

    internal bool ShowHorizontalGridLineForTesting => ShowHorizontalGridLine;

    internal bool ShowVerticalGridLineForTesting => ShowVerticalGridLine;

    internal Color HorizontalGridLineBrushForTesting => HorizontalGridLineBrush;

    internal Color VerticalGridLineBrushForTesting => VerticalGridLineBrush;

    internal void BindState(
        DataGrid owner,
        DataGridRowState rowState,
        DataGridColumnState columnState,
        bool showHorizontalGridLine,
        bool showVerticalGridLine,
        Color horizontalGridLineBrush,
        Color verticalGridLineBrush,
        bool refreshContent = true)
    {
        Log.Debug("[DataGridCell] BindState called for columnIndex={ColumnIndex}, rowItem={RowItem}, refreshContent={RefreshContent}",
            columnState.DisplayIndex, rowState.Item, refreshContent);

        _owner = owner;
        _rowState = rowState;
        _columnState = columnState;
        ColumnIndex = columnState.DisplayIndex;

        var foregroundSource = GetValueSource(ForegroundProperty);
        Log.Debug("[DataGridCell] BindState foreground source={ForegroundSource}", foregroundSource);
        if (foregroundSource == DependencyPropertyValueSource.Default)
        {
            Log.Debug("[DataGridCell] BindState applying owner foreground");
            Foreground = owner.Foreground;
        }

        ShowHorizontalGridLine = showHorizontalGridLine;
        ShowVerticalGridLine = showVerticalGridLine;
        HorizontalGridLineBrush = horizontalGridLineBrush;
        VerticalGridLineBrush = verticalGridLineBrush;

        if (refreshContent)
        {
            Log.Debug("[DataGridCell] BindState calling RefreshContentFromState");
            RefreshContentFromState();
        }

        Log.Information("[DataGridCell] BindState completed for columnIndex={ColumnIndex}", columnState.DisplayIndex);
    }

    internal void RefreshContentFromState()
    {
        Log.Debug("[DataGridCell] RefreshContentFromState called");
        if (_owner == null || _rowState == null || _columnState == null)
        {
            Log.Warning("[DataGridCell] RefreshContentFromState early return: owner={OwnerNull}, rowState={RowStateNull}, columnState={ColumnStateNull}",
                _owner == null, _rowState == null, _columnState == null);
            return;
        }

        Content = _owner.ResolveCellContent(_rowState.Item, _columnState.Column);
        Log.Debug("[DataGridCell] RefreshContentFromState resolved content, contentType={ContentType}", Content?.GetType().Name ?? "null");
        _isTemplateTypographyDirty = true;
        SyncTemplateContentTypographyIfNeeded();
    }

    internal void ApplySelectionState(bool isSelected)
    {
        Log.Debug("[DataGridCell] ApplySelectionState called with isSelected={IsSelected}", isSelected);
        IsSelected = isSelected;
        Log.Information("[DataGridCell] ApplySelectionState completed, isSelected={IsSelected}", isSelected);
    }

    internal void BeginEdit(UIElement editorElement)
    {
        Log.Debug("[DataGridCell] BeginEdit called with editorElement={EditorElementType}", editorElement.GetType().Name);
        EndEdit();
        _editorElement = editorElement;
        _editorElement.SetVisualParent(this);
        _editorElement.SetLogicalParent(this);
        Log.Debug("[DataGridCell] BeginEdit editor parent set, invalidating measure/arrange/visual");
        InvalidateMeasure();
        InvalidateArrange();
        InvalidateVisual();
        Log.Information("[DataGridCell] BeginEdit completed");
    }

    internal void EndEdit()
    {
        Log.Debug("[DataGridCell] EndEdit called");
        if (_editorElement == null)
        {
            Log.Debug("[DataGridCell] EndEdit early return: no editor element active");
            return;
        }

        Log.Debug("[DataGridCell] EndEdit clearing editor element, invalidating measure/arrange/visual");
        _editorElement.SetVisualParent(null);
        _editorElement.SetLogicalParent(null);
        _editorElement = null;
        InvalidateMeasure();
        InvalidateArrange();
        InvalidateVisual();
        Log.Information("[DataGridCell] EndEdit completed");
    }

    public override System.Collections.Generic.IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[DataGridCell] GetVisualChildren called, hasEditor={HasEditor}", _editorElement != null);
        foreach (var child in base.GetVisualChildren())
        {
            yield return child;
        }

        if (_editorElement != null)
        {
            Log.Debug("[DataGridCell] GetVisualChildren yielding editor element");
            yield return _editorElement;
        }
    }

    public override System.Collections.Generic.IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[DataGridCell] GetLogicalChildren called, hasEditor={HasEditor}", _editorElement != null);
        foreach (var child in base.GetLogicalChildren())
        {
            yield return child;
        }

        if (_editorElement != null)
        {
            Log.Debug("[DataGridCell] GetLogicalChildren yielding editor element");
            yield return _editorElement;
        }
    }

    public override void OnApplyTemplate()
    {
        Log.Debug("[DataGridCell] OnApplyTemplate called");
        base.OnApplyTemplate();
        _templateContentLabel = ResolveFallbackContentLabel();
        Log.Debug("[DataGridCell] OnApplyTemplate resolved fallback label={LabelFound}", _templateContentLabel != null);
        _isTemplateTypographyDirty = true;
        SyncTemplateContentTypographyIfNeeded();
        Log.Information("[DataGridCell] OnApplyTemplate completed");
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[DataGridCell] OnDependencyPropertyChanged property={PropertyName}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);

        var isTypographyProperty = args.Property == ContentProperty ||
            args.Property == ForegroundProperty ||
            args.Property == FrameworkElement.FontFamilyProperty ||
            args.Property == FrameworkElement.FontSizeProperty ||
            args.Property == FrameworkElement.FontWeightProperty ||
            args.Property == FrameworkElement.FontStyleProperty;

        Log.Debug("[DataGridCell] OnDependencyPropertyChanged isTypographyProperty={IsTypographyProperty}", isTypographyProperty);
        if (isTypographyProperty)
        {
            _isTemplateTypographyDirty = true;
            SyncTemplateContentTypographyIfNeeded();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[DataGridCell] MeasureOverride called with availableSize={AvailableSize}", availableSize);

        if (_editorElement is FrameworkElement editor)
        {
            Log.Debug("[DataGridCell] MeasureOverride measuring editor element");
            editor.Measure(availableSize);
        }

        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[DataGridCell] MeasureOverride base desired={Desired}", desired);

        if (HasTemplateRoot)
        {
            Log.Debug("[DataGridCell] MeasureOverride has template root, syncing typography");
            SyncTemplateContentTypographyIfNeeded();
            if (_editorElement is FrameworkElement editorElement)
            {
                Log.Debug("[DataGridCell] MeasureOverride editorElement desired={EditorDesired}", editorElement.DesiredSize);
                desired.X = System.MathF.Max(desired.X, editorElement.DesiredSize.X);
                desired.Y = System.MathF.Max(desired.Y, editorElement.DesiredSize.Y);
            }
            Log.Debug("[DataGridCell] MeasureOverride returning with template root, final={Desired}", desired);
            return desired;
        }

        if (_owner != null &&
            _columnState != null &&
            float.IsFinite(availableSize.X) &&
            float.IsFinite(availableSize.Y))
        {
            Log.Debug("[DataGridCell] MeasureOverride applying owner/clamp path");
            desired.X = System.MathF.Max(desired.X, System.MathF.Max(0f, availableSize.X));
            desired.Y = System.MathF.Max(desired.Y, System.MathF.Max(0f, availableSize.Y));
            if (_editorElement is FrameworkElement fixedSizeEditor)
            {
                Log.Debug("[DataGridCell] MeasureOverride fixedSizeEditor desired={EditorDesired}", fixedSizeEditor.DesiredSize);
                desired.X = System.MathF.Max(desired.X, fixedSizeEditor.DesiredSize.X);
                desired.Y = System.MathF.Max(desired.Y, fixedSizeEditor.DesiredSize.Y);
            }

            Log.Debug("[DataGridCell] MeasureOverride returning from clamp path, final={Desired}", desired);
            return desired;
        }

        Log.Debug("[DataGridCell] MeasureOverride applying text measurement path");
        var text = Content?.ToString() ?? string.Empty;
        var padding = Padding;
        var border = BorderThickness;
        var chromeWidth = padding.Left + padding.Right + border.Left + border.Right;
        var chromeHeight = padding.Top + padding.Bottom + border.Top + border.Bottom;
        var width = UiTextRenderer.MeasureWidth(this, text, FontSize) + chromeWidth;
        var height = UiTextRenderer.GetLineHeight(this, FontSize) + chromeHeight;
        desired.X = System.MathF.Max(desired.X, width);
        desired.Y = System.MathF.Max(desired.Y, height);
        Log.Debug("[DataGridCell] MeasureOverride text measurement: text={Text}, width={Width}, height={Height}", text, width, height);
        if (_editorElement is FrameworkElement inlineEditor)
        {
            Log.Debug("[DataGridCell] MeasureOverride inlineEditor desired={EditorDesired}", inlineEditor.DesiredSize);
            desired.X = System.MathF.Max(desired.X, inlineEditor.DesiredSize.X);
            desired.Y = System.MathF.Max(desired.Y, inlineEditor.DesiredSize.Y);
        }
        Log.Debug("[DataGridCell] MeasureOverride returning, final={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[DataGridCell] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var arranged = base.ArrangeOverride(finalSize);
        Log.Debug("[DataGridCell] ArrangeOverride base arranged={Arranged}", arranged);

        if (HasTemplateRoot)
        {
            Log.Debug("[DataGridCell] ArrangeOverride has template root, syncing typography");
            SyncTemplateContentTypographyIfNeeded();
        }

        if (_editorElement is FrameworkElement editor)
        {
            Log.Debug("[DataGridCell] ArrangeOverride arranging editor element at slot={LayoutSlot}", LayoutSlot);
            editor.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
        }
        Log.Debug("[DataGridCell] ArrangeOverride returning, final={Arranged}", arranged);
        return arranged;
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[DataGridCell] TryGetClipRect called");
        if (_owner != null && _owner.TryGetScrollableCellClipRect(ColumnIndex, out clipRect))
        {
            Log.Debug("[DataGridCell] TryGetClipRect got scrollable clip rect={ClipRect}, returning true", clipRect);
            return true;
        }

        Log.Debug("[DataGridCell] TryGetClipRect falling back to base, returning false");
        return base.TryGetClipRect(out clipRect);
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[DataGridCell] OnRender called, hasTemplateRoot={HasTemplateRoot}, isSelected={IsSelected}", HasTemplateRoot, IsSelected);
        base.OnRender(spriteBatch);

        if (!HasTemplateRoot)
        {
            Log.Debug("[DataGridCell] OnRender rendering non-templated cell");
            var hasStyleDrivenBackground = GetValueSource(BackgroundProperty) != DependencyPropertyValueSource.Default;
            Log.Debug("[DataGridCell] OnRender hasStyleDrivenBackground={HasStyleDrivenBackground}", hasStyleDrivenBackground);
            var fill = hasStyleDrivenBackground
                ? Background
                : (IsSelected ? SelectedBackground : Background);
            Log.Debug("[DataGridCell] OnRender fill color={Fill}", fill);
            UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, fill, Opacity);

            var border = BorderThickness;
            Log.Debug("[DataGridCell] OnRender border thickness={Border}", border);
            if (border.Left > 0f)
            {
                Log.Debug("[DataGridCell] OnRender drawing left border");
                UiDrawing.DrawFilledRect(
                    spriteBatch,
                    new LayoutRect(LayoutSlot.X, LayoutSlot.Y, border.Left, LayoutSlot.Height),
                    BorderBrush,
                    Opacity);
            }

            if (border.Right > 0f)
            {
                Log.Debug("[DataGridCell] OnRender drawing right border");
                UiDrawing.DrawFilledRect(
                    spriteBatch,
                    new LayoutRect(LayoutSlot.X + LayoutSlot.Width - border.Right, LayoutSlot.Y, border.Right, LayoutSlot.Height),
                    BorderBrush,
                    Opacity);
            }

            if (border.Top > 0f)
            {
                Log.Debug("[DataGridCell] OnRender drawing top border");
                UiDrawing.DrawFilledRect(
                    spriteBatch,
                    new LayoutRect(LayoutSlot.X, LayoutSlot.Y, LayoutSlot.Width, border.Top),
                    BorderBrush,
                    Opacity);
            }

            if (border.Bottom > 0f)
            {
                Log.Debug("[DataGridCell] OnRender drawing bottom border");
                UiDrawing.DrawFilledRect(
                    spriteBatch,
                    new LayoutRect(LayoutSlot.X, LayoutSlot.Y + LayoutSlot.Height - border.Bottom, LayoutSlot.Width, border.Bottom),
                    BorderBrush,
                    Opacity);
            }
        }

        if (ShowHorizontalGridLine && LayoutSlot.Width > 0f && LayoutSlot.Height > 0f)
        {
            Log.Debug("[DataGridCell] OnRender drawing horizontal grid line at y={Y}, width={Width}", LayoutSlot.Y + LayoutSlot.Height - 1f, LayoutSlot.Width);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(LayoutSlot.X, LayoutSlot.Y + LayoutSlot.Height - 1f, LayoutSlot.Width, 1f),
                HorizontalGridLineBrush,
                Opacity);
        }

        if (ShowVerticalGridLine && LayoutSlot.Width > 0f && LayoutSlot.Height > 0f)
        {
            Log.Debug("[DataGridCell] OnRender drawing vertical grid line at x={X}, height={Height}", LayoutSlot.X + LayoutSlot.Width - 1f, LayoutSlot.Height);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(LayoutSlot.X + LayoutSlot.Width - 1f, LayoutSlot.Y, 1f, LayoutSlot.Height),
                VerticalGridLineBrush,
                Opacity);
        }

        if (HasTemplateRoot)
        {
            Log.Debug("[DataGridCell] OnRender early return: has template root");
            return;
        }

        if (_editorElement != null)
        {
            Log.Debug("[DataGridCell] OnRender early return: has editor element");
            return;
        }

        var text = Content?.ToString() ?? string.Empty;
        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[DataGridCell] OnRender early return: text is null or empty");
            return;
        }

        Log.Debug("[DataGridCell] OnRender drawing text, text={Text}, length={Length}", text, text.Length);
        var padding = Padding;
        var borderThickness = BorderThickness;
        var left = LayoutSlot.X + borderThickness.Left + padding.Left;
        var top = LayoutSlot.Y + borderThickness.Top + padding.Top;
        var bottom = LayoutSlot.Y + LayoutSlot.Height - borderThickness.Bottom - padding.Bottom;
        var contentHeight = System.MathF.Max(0f, bottom - top);
        var lineHeight = UiTextRenderer.GetLineHeight(this, FontSize);
        var x = left;
        var y = top + ((contentHeight - lineHeight) / 2f);
        Log.Debug("[DataGridCell] OnRender text draw position=({X},{Y}), contentHeight={ContentHeight}, lineHeight={LineHeight}", x, y, contentHeight, lineHeight);
        UiTextRenderer.DrawString(spriteBatch, this, text, new Vector2(x, y), Foreground * Opacity, FontSize, opaqueBackground: true);
    }

    private void SyncAliasValue(DependencyProperty? sourceProperty, DependencyProperty? targetProperty, object? value)
    {
        Log.Debug("[DataGridCell] SyncAliasValue called, sourceProperty={SourceProperty}, targetProperty={TargetProperty}, value={Value}",
            sourceProperty?.Name ?? "null", targetProperty?.Name ?? "null", value);

        if (sourceProperty == null || targetProperty == null)
        {
            Log.Warning("[DataGridCell] SyncAliasValue early return: sourceProperty or targetProperty is null");
            return;
        }

        _isSynchronizingContentValue = true;
        Log.Debug("[DataGridCell] SyncAliasValue set _isSynchronizingContentValue=true");
        try
        {
            if (!Equals(GetValue(targetProperty), value))
            {
                Log.Debug("[DataGridCell] SyncAliasValue target differs, setting targetProperty={TargetProperty} to value={Value}", targetProperty.Name, value);
                SetValue(targetProperty, value);
            }
            else
            {
                Log.Debug("[DataGridCell] SyncAliasValue target already equals value, skipping set");
            }
        }
        finally
        {
            _isSynchronizingContentValue = false;
            Log.Debug("[DataGridCell] SyncAliasValue restored _isSynchronizingContentValue=false");
        }
    }

    private void SyncTemplateContentTypographyIfNeeded()
    {
        Log.Debug("[DataGridCell] SyncTemplateContentTypographyIfNeeded called, isDirty={IsDirty}", _isTemplateTypographyDirty);
        if (!_isTemplateTypographyDirty)
        {
            Log.Debug("[DataGridCell] SyncTemplateContentTypographyIfNeeded early return: not dirty");
            return;
        }

        if (ResolveFallbackContentLabel() is not { } label)
        {
            Log.Debug("[DataGridCell] SyncTemplateContentTypographyIfNeeded early return: no fallback label found");
            return;
        }

        Log.Debug("[DataGridCell] SyncTemplateContentTypographyIfNeeded label found, current label.Foreground={LabelForeground}, cell.Foreground={CellForeground}",
            label.Foreground, Foreground);
        if (label.Foreground != Foreground)
        {
            Log.Debug("[DataGridCell] SyncTemplateContentTypographyIfNeeded updating label foreground to cell foreground");
            label.Foreground = Foreground;
        }

        _isTemplateTypographyDirty = false;
        Log.Debug("[DataGridCell] SyncTemplateContentTypographyIfNeeded completed, marked clean");
    }

    internal (Color Foreground, string FontFamily, float FontSize, string FontWeight, string FontStyle) GetDisplayedTypography()
    {
        Log.Debug("[DataGridCell] GetDisplayedTypography called");
        if (ResolveFallbackContentLabel() is { } label)
        {
            var result = (label.Foreground, label.FontFamily, label.FontSize, label.FontWeight, label.FontStyle);
            Log.Debug("[DataGridCell] GetDisplayedTypography returning from label, foreground={Foreground}", result.Item1);
            return result;
        }

        var fallback = (Foreground, FontFamily, FontSize, FontWeight, FontStyle);
        Log.Debug("[DataGridCell] GetDisplayedTypography returning fallback values, foreground={Foreground}", fallback.Item1);
        return fallback;
    }

    private Label? ResolveFallbackContentLabel()
    {
        Log.Debug("[DataGridCell] ResolveFallbackContentLabel called, hasTemplateRoot={HasTemplateRoot}, cachedLabel={CachedLabelNull}",
            HasTemplateRoot, _templateContentLabel == null);

        if (!HasTemplateRoot)
        {
            Log.Debug("[DataGridCell] ResolveFallbackContentLabel early return: no template root, clearing cached label");
            _templateContentLabel = null;
            return null;
        }

        if (_templateContentLabel != null)
        {
            Log.Debug("[DataGridCell] ResolveFallbackContentLabel returning cached label");
            return _templateContentLabel;
        }

        Log.Debug("[DataGridCell] ResolveFallbackContentLabel searching visual tree for Label");
        var childCount = 0;
        foreach (var child in GetVisualChildren())
        {
            childCount++;
            if (child is not Border border)
            {
                Log.Debug("[DataGridCell] ResolveFallbackContentLabel child[{Index}] is not Border, skipping", childCount - 1);
                continue;
            }

            Log.Debug("[DataGridCell] ResolveFallbackContentLabel searching border child[{Index}]", childCount - 1);
            foreach (var borderChild in border.GetVisualChildren())
            {
                if (borderChild is not ContentPresenter presenter)
                {
                    Log.Debug("[DataGridCell] ResolveFallbackContentLabel border child is not ContentPresenter, skipping");
                    continue;
                }

                Log.Debug("[DataGridCell] ResolveFallbackContentLabel searching ContentPresenter");
                foreach (var presented in presenter.GetVisualChildren())
                {
                    if (presented is Label contentLabel)
                    {
                        Log.Debug("[DataGridCell] ResolveFallbackContentLabel found Label, caching and returning");
                        _templateContentLabel = contentLabel;
                        return contentLabel;
                    }
                }
            }
        }

        Log.Debug("[DataGridCell] ResolveFallbackContentLabel exhausted visual tree ({ChildCount} children), returning null", childCount);
        return null;
    }
}
