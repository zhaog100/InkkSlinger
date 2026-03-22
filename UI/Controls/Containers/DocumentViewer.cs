using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class DocumentViewer : Control, ITextInputControl, IRenderDirtyBoundsHintProvider, IHyperlinkHoverHost, IUiRootUpdateParticipant
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentViewer>();

    public static readonly RoutedEvent DocumentChangedEvent = new(nameof(DocumentChanged), RoutingStrategy.Bubble);
    public static readonly RoutedEvent HyperlinkNavigateEvent = new(nameof(HyperlinkNavigate), RoutingStrategy.Bubble);
    public static readonly RoutedEvent PageCountChangedEvent = new(nameof(PageCountChanged), RoutingStrategy.Bubble);
    public static readonly RoutedEvent PageViewChangedEvent = new(nameof(PageViewChanged), RoutingStrategy.Bubble);

    public static readonly DependencyProperty DocumentProperty =
        DependencyProperty.Register(
            nameof(Document),
            typeof(FlowDocument),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is DocumentViewer viewer)
                    {
                        Log.Debug("[DocumentViewer] DocumentProperty property changed, oldDocument={OldDocument}, newDocument={NewDocument}", args.OldValue as FlowDocument, args.NewValue as FlowDocument);
                        viewer.OnDocumentPropertyChanged(args.OldValue as FlowDocument, args.NewValue as FlowDocument);
                    }
                },
                coerceValueCallback: static (_, value) => value as FlowDocument ?? CreateDefaultDocument()));

    public static readonly DependencyProperty ZoomProperty =
        DependencyProperty.Register(
            nameof(Zoom),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(
                100f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is DocumentViewer viewer)
                    {
                        Log.Debug("[DocumentViewer] ZoomProperty property changed");
                        viewer.OnZoomChanged();
                    }
                }));

    public static readonly DependencyProperty MinZoomProperty =
        DependencyProperty.Register(
            nameof(MinZoom),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(
                20f,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is DocumentViewer viewer)
                    {
                        Log.Debug("[DocumentViewer] MinZoomProperty property changed");
                        viewer.OnZoomBoundsChanged();
                    }
                }));

    public static readonly DependencyProperty MaxZoomProperty =
        DependencyProperty.Register(
            nameof(MaxZoom),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(
                500f,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is DocumentViewer viewer)
                    {
                        Log.Debug("[DocumentViewer] MaxZoomProperty property changed");
                        viewer.OnZoomBoundsChanged();
                    }
                }));

    public static readonly DependencyProperty ZoomIncrementProperty =
        DependencyProperty.Register(
            nameof(ZoomIncrement),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(10f));

    public static readonly DependencyProperty HorizontalOffsetProperty =
        DependencyProperty.Register(
            nameof(HorizontalOffset),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VerticalOffsetProperty =
        DependencyProperty.Register(
            nameof(VerticalOffset),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ExtentWidthProperty =
        DependencyProperty.Register(
            nameof(ExtentWidth),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ExtentHeightProperty =
        DependencyProperty.Register(
            nameof(ExtentHeight),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ViewportWidthProperty =
        DependencyProperty.Register(
            nameof(ViewportWidth),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ViewportHeightProperty =
        DependencyProperty.Register(
            nameof(ViewportHeight),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PageCountProperty =
        DependencyProperty.Register(
            nameof(PageCount),
            typeof(int),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MasterPageNumberProperty =
        DependencyProperty.Register(
            nameof(MasterPageNumber),
            typeof(int),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CanIncreaseZoomProperty =
        DependencyProperty.Register(
            nameof(CanIncreaseZoom),
            typeof(bool),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty CanDecreaseZoomProperty =
        DependencyProperty.Register(
            nameof(CanDecreaseZoom),
            typeof(bool),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty CanGoToNextPageProperty =
        DependencyProperty.Register(
            nameof(CanGoToNextPage),
            typeof(bool),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty CanGoToPreviousPageProperty =
        DependencyProperty.Register(
            nameof(CanGoToPreviousPage),
            typeof(bool),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(false));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(new Color(28, 28, 28), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(new Color(162, 162, 162), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(1f, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(new Thickness(8f, 5f, 8f, 5f), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextWrappingProperty =
        DependencyProperty.Register(
            nameof(TextWrapping),
            typeof(TextWrapping),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(TextWrapping.Wrap, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectionBrushProperty =
        DependencyProperty.Register(
            nameof(SelectionBrush),
            typeof(Color),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(new Color(66, 124, 211, 180), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CaretBrushProperty =
        DependencyProperty.Register(
            nameof(CaretBrush),
            typeof(Color),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsMouseOverProperty =
        DependencyProperty.Register(
            nameof(IsMouseOver),
            typeof(bool),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsFocusedProperty =
        DependencyProperty.Register(
            nameof(IsFocused),
            typeof(bool),
            typeof(DocumentViewer),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly DocumentLayoutEngine _layoutEngine = new();
    private readonly DocumentViewportLayoutCache _layoutCache = new();
    private readonly DocumentViewerInteractionState _interactionState = new();
    private DocumentLayoutResult? _lastMeasuredLayout;
    private DocumentLayoutResult? _lastRenderedLayout;
    private DocumentPageMap _pageMap = DocumentPageMap.Empty;
    private int _caretIndex;
    private int _selectionAnchor;
    private float _horizontalOffset;
    private float _verticalOffset;
    private float _caretBlinkSeconds;
    private bool _isCaretVisible = true;
    private bool _isSelectingWithPointer;
    private bool _pointerSelectionMoved;
    private Hyperlink? _pendingPointerHyperlink;
    private Hyperlink? _hoveredHyperlink;
    private readonly Dictionary<Hyperlink, Style?> _appliedImplicitHyperlinkStyles = new();
    private bool _hasPendingRenderDirtyBoundsHint;
    private LayoutRect _pendingRenderDirtyBoundsHint;

    public DocumentViewer()
    {
        Log.Debug("[DocumentViewer] DocumentViewer constructor entered");
        try
        {
            SetValue(DocumentProperty, CreateDefaultDocument());
            Log.Debug("[DocumentViewer] DocumentViewer set default document");
            RegisterCommandBindings();
            Log.Debug("[DocumentViewer] DocumentViewer registered command bindings");
            RegisterInputBindings();
            Log.Debug("[DocumentViewer] DocumentViewer registered input bindings");
            RefreshPageMetrics();
            Log.Debug("[DocumentViewer] DocumentViewer constructor completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] DocumentViewer constructor encountered an exception");
            throw;
        }
    }

    public event EventHandler<RoutedSimpleEventArgs> DocumentChanged
    {
        add
        {
            Log.Debug("[DocumentViewer] DocumentChanged event handler added");
            AddHandler(DocumentChangedEvent, value);
        }
        remove
        {
            Log.Debug("[DocumentViewer] DocumentChanged event handler removed");
            RemoveHandler(DocumentChangedEvent, value);
        }
    }

    public event EventHandler<HyperlinkNavigateRoutedEventArgs> HyperlinkNavigate
    {
        add
        {
            Log.Debug("[DocumentViewer] HyperlinkNavigate event handler added");
            AddHandler(HyperlinkNavigateEvent, value);
        }
        remove
        {
            Log.Debug("[DocumentViewer] HyperlinkNavigate event handler removed");
            RemoveHandler(HyperlinkNavigateEvent, value);
        }
    }

    public event EventHandler<RoutedSimpleEventArgs> PageCountChanged
    {
        add
        {
            Log.Debug("[DocumentViewer] PageCountChanged event handler added");
            AddHandler(PageCountChangedEvent, value);
        }
        remove
        {
            Log.Debug("[DocumentViewer] PageCountChanged event handler removed");
            RemoveHandler(PageCountChangedEvent, value);
        }
    }

    public event EventHandler<RoutedSimpleEventArgs> PageViewChanged
    {
        add
        {
            Log.Debug("[DocumentViewer] PageViewChanged event handler added");
            AddHandler(PageViewChangedEvent, value);
        }
        remove
        {
            Log.Debug("[DocumentViewer] PageViewChanged event handler removed");
            RemoveHandler(PageViewChangedEvent, value);
        }
    }

    public FlowDocument Document
    {
        get
        {
            var value = GetValue<FlowDocument>(DocumentProperty) ?? CreateDefaultDocument();
            Log.Debug("[DocumentViewer] Document getter returned document={HasDocument}", value != null);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] Document setter called with value={HasDocument}", value != null);
            SetValue(DocumentProperty, value);
        }
    }

    public float Zoom
    {
        get
        {
            var value = GetValue<float>(ZoomProperty);
            Log.Debug("[DocumentViewer] Zoom getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] Zoom setter called with value={Value}", value);
            SetValue(ZoomProperty, value);
        }
    }

    public float MinZoom
    {
        get
        {
            var value = GetValue<float>(MinZoomProperty);
            Log.Debug("[DocumentViewer] MinZoom getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] MinZoom setter called with value={Value}", value);
            SetValue(MinZoomProperty, value);
        }
    }

    public float MaxZoom
    {
        get
        {
            var value = GetValue<float>(MaxZoomProperty);
            Log.Debug("[DocumentViewer] MaxZoom getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] MaxZoom setter called with value={Value}", value);
            SetValue(MaxZoomProperty, value);
        }
    }

    public float ZoomIncrement
    {
        get
        {
            var value = GetValue<float>(ZoomIncrementProperty);
            Log.Debug("[DocumentViewer] ZoomIncrement getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] ZoomIncrement setter called with value={Value}", value);
            SetValue(ZoomIncrementProperty, value);
        }
    }

    public float HorizontalOffset
    {
        get
        {
            var value = GetValue<float>(HorizontalOffsetProperty);
            Log.Debug("[DocumentViewer] HorizontalOffset getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] HorizontalOffset setter called with value={Value}", value);
            SetValue(HorizontalOffsetProperty, value);
        }
    }

    public float VerticalOffset
    {
        get
        {
            var value = GetValue<float>(VerticalOffsetProperty);
            Log.Debug("[DocumentViewer] VerticalOffset getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] VerticalOffset setter called with value={Value}", value);
            SetValue(VerticalOffsetProperty, value);
        }
    }

    public float ExtentWidth
    {
        get
        {
            var value = GetValue<float>(ExtentWidthProperty);
            Log.Debug("[DocumentViewer] ExtentWidth getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] ExtentWidth setter called with value={Value}", value);
            SetValue(ExtentWidthProperty, value);
        }
    }

    public float ExtentHeight
    {
        get
        {
            var value = GetValue<float>(ExtentHeightProperty);
            Log.Debug("[DocumentViewer] ExtentHeight getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] ExtentHeight setter called with value={Value}", value);
            SetValue(ExtentHeightProperty, value);
        }
    }

    public float ViewportWidth
    {
        get
        {
            var value = GetValue<float>(ViewportWidthProperty);
            Log.Debug("[DocumentViewer] ViewportWidth getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] ViewportWidth setter called with value={Value}", value);
            SetValue(ViewportWidthProperty, value);
        }
    }

    public float ViewportHeight
    {
        get
        {
            var value = GetValue<float>(ViewportHeightProperty);
            Log.Debug("[DocumentViewer] ViewportHeight getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] ViewportHeight setter called with value={Value}", value);
            SetValue(ViewportHeightProperty, value);
        }
    }

    public int PageCount
    {
        get
        {
            var value = GetValue<int>(PageCountProperty);
            Log.Debug("[DocumentViewer] PageCount getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] PageCount setter called with value={Value}", value);
            SetValue(PageCountProperty, value);
        }
    }

    public int MasterPageNumber
    {
        get
        {
            var value = GetValue<int>(MasterPageNumberProperty);
            Log.Debug("[DocumentViewer] MasterPageNumber getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] MasterPageNumber setter called with value={Value}", value);
            SetValue(MasterPageNumberProperty, value);
        }
    }

    public bool CanIncreaseZoom
    {
        get
        {
            var value = GetValue<bool>(CanIncreaseZoomProperty);
            Log.Debug("[DocumentViewer] CanIncreaseZoom getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] CanIncreaseZoom setter called with value={Value}", value);
            SetValue(CanIncreaseZoomProperty, value);
        }
    }

    public bool CanDecreaseZoom
    {
        get
        {
            var value = GetValue<bool>(CanDecreaseZoomProperty);
            Log.Debug("[DocumentViewer] CanDecreaseZoom getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] CanDecreaseZoom setter called with value={Value}", value);
            SetValue(CanDecreaseZoomProperty, value);
        }
    }

    public bool CanGoToNextPage
    {
        get
        {
            var value = GetValue<bool>(CanGoToNextPageProperty);
            Log.Debug("[DocumentViewer] CanGoToNextPage getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] CanGoToNextPage setter called with value={Value}", value);
            SetValue(CanGoToNextPageProperty, value);
        }
    }

    public bool CanGoToPreviousPage
    {
        get
        {
            var value = GetValue<bool>(CanGoToPreviousPageProperty);
            Log.Debug("[DocumentViewer] CanGoToPreviousPage getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] CanGoToPreviousPage setter called with value={Value}", value);
            SetValue(CanGoToPreviousPageProperty, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[DocumentViewer] Foreground getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] Foreground setter called with value={Value}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[DocumentViewer] Background getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] Background setter called with value={Value}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[DocumentViewer] BorderBrush getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] BorderBrush setter called with value={Value}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[DocumentViewer] BorderThickness getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] BorderThickness setter called with value={Value}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get
        {
            var value = GetValue<Thickness>(PaddingProperty);
            Log.Debug("[DocumentViewer] Padding getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] Padding setter called with value={Value}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public TextWrapping TextWrapping
    {
        get
        {
            var value = GetValue<TextWrapping>(TextWrappingProperty);
            Log.Debug("[DocumentViewer] TextWrapping getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] TextWrapping setter called with value={Value}", value);
            SetValue(TextWrappingProperty, value);
        }
    }

    public Color SelectionBrush
    {
        get
        {
            var value = GetValue<Color>(SelectionBrushProperty);
            Log.Debug("[DocumentViewer] SelectionBrush getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] SelectionBrush setter called with value={Value}", value);
            SetValue(SelectionBrushProperty, value);
        }
    }

    public Color CaretBrush
    {
        get
        {
            var value = GetValue<Color>(CaretBrushProperty);
            Log.Debug("[DocumentViewer] CaretBrush getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DocumentViewer] CaretBrush setter called with value={Value}", value);
            SetValue(CaretBrushProperty, value);
        }
    }

    public new bool IsMouseOver
    {
        get
        {
            var value = GetValue<bool>(IsMouseOverProperty);
            Log.Debug("[DocumentViewer] IsMouseOver getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] IsMouseOver setter called with value={Value}", value);
            SetValue(IsMouseOverProperty, value);
        }
    }

    public new bool IsFocused
    {
        get
        {
            var value = GetValue<bool>(IsFocusedProperty);
            Log.Debug("[DocumentViewer] IsFocused getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[DocumentViewer] IsFocused setter called with value={Value}", value);
            SetValue(IsFocusedProperty, value);
        }
    }

    public int CaretIndex => _caretIndex;
    public int SelectionStart => Math.Min(_selectionAnchor, _caretIndex);
    public int SelectionLength => Math.Abs(_caretIndex - _selectionAnchor);

    private float ZoomScale
    {
        get
        {
            var (effectiveMinZoom, effectiveMaxZoom) = GetEffectiveZoomBounds();
            var scale = Math.Clamp(Zoom, effectiveMinZoom, effectiveMaxZoom) / 100f;
            Log.Debug("[DocumentViewer] ZoomScale computed effectiveMinZoom={EffectiveMinZoom}, effectiveMaxZoom={EffectiveMaxZoom}, scale={Scale}", effectiveMinZoom, effectiveMaxZoom, scale);
            return scale;
        }
    }

    public void NextPage()
    {
        Log.Information("[DocumentViewer] NextPage entered, MasterPageNumber={MasterPageNumber}, PageCount={PageCount}", MasterPageNumber, PageCount);
        try
        {
            if (_pageMap.TryGetPage(MasterPageNumber + 1, out var page))
            {
                Log.Debug("[DocumentViewer] NextPage found page {PageNumber}, scrolling to offset={Offset}", MasterPageNumber + 1, page.Top * ZoomScale);
                ScrollToVerticalOffset(page.Top * ZoomScale);
            }
            else
            {
                Log.Warning("[DocumentViewer] NextPage failed to get page {PageNumber}, pageCount={PageCount}", MasterPageNumber + 1, _pageMap.PageCount);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] NextPage encountered an exception");
            throw;
        }
    }

    public void PreviousPage()
    {
        Log.Information("[DocumentViewer] PreviousPage entered, MasterPageNumber={MasterPageNumber}, PageCount={PageCount}", MasterPageNumber, PageCount);
        try
        {
            if (_pageMap.TryGetPage(MasterPageNumber - 1, out var page))
            {
                Log.Debug("[DocumentViewer] PreviousPage found page {PageNumber}, scrolling to offset={Offset}", MasterPageNumber - 1, page.Top * ZoomScale);
                ScrollToVerticalOffset(page.Top * ZoomScale);
            }
            else
            {
                Log.Warning("[DocumentViewer] PreviousPage failed to get page {PageNumber}, pageCount={PageCount}", MasterPageNumber - 1, _pageMap.PageCount);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] PreviousPage encountered an exception");
            throw;
        }
    }

    public void FirstPage()
    {
        Log.Information("[DocumentViewer] FirstPage entered, PageCount={PageCount}", PageCount);
        try
        {
            if (_pageMap.TryGetPage(1, out var page))
            {
                Log.Debug("[DocumentViewer] FirstPage found page 1, scrolling to offset={Offset}", page.Top * ZoomScale);
                ScrollToVerticalOffset(page.Top * ZoomScale);
            }
            else
            {
                Log.Warning("[DocumentViewer] FirstPage failed to get page 1, pageCount={PageCount}", _pageMap.PageCount);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] FirstPage encountered an exception");
            throw;
        }
    }

    public void LastPage()
    {
        Log.Information("[DocumentViewer] LastPage entered, PageCount={PageCount}", PageCount);
        try
        {
            if (_pageMap.TryGetPage(_pageMap.PageCount, out var page))
            {
                Log.Debug("[DocumentViewer] LastPage found page {PageNumber}, scrolling to offset={Offset}", _pageMap.PageCount, page.Top * ZoomScale);
                ScrollToVerticalOffset(page.Top * ZoomScale);
            }
            else
            {
                Log.Warning("[DocumentViewer] LastPage failed to get page {PageNumber}, pageCount={PageCount}", _pageMap.PageCount, _pageMap.PageCount);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] LastPage encountered an exception");
            throw;
        }
    }

    public void GoToPage(int pageNumber)
    {
        Log.Information("[DocumentViewer] GoToPage entered, pageNumber={PageNumber}, PageCount={PageCount}", pageNumber, PageCount);
        try
        {
            if (_pageMap.TryGetPage(pageNumber, out var page))
            {
                Log.Debug("[DocumentViewer] GoToPage found page {PageNumber}, scrolling to offset={Offset}", pageNumber, page.Top * ZoomScale);
                ScrollToVerticalOffset(page.Top * ZoomScale);
            }
            else
            {
                Log.Warning("[DocumentViewer] GoToPage failed to get page {PageNumber}, pageCount={PageCount}", pageNumber, _pageMap.PageCount);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] GoToPage encountered an exception");
            throw;
        }
    }

    public void IncreaseZoom()
    {
        Log.Information("[DocumentViewer] IncreaseZoom entered, currentZoom={Zoom}, MaxZoom={MaxZoom}, ZoomIncrement={ZoomIncrement}", Zoom, MaxZoom, ZoomIncrement);
        try
        {
            var newZoom = Math.Min(MaxZoom, Zoom + Math.Max(1f, ZoomIncrement));
            Log.Debug("[DocumentViewer] IncreaseZoom computed newZoom={NewZoom}", newZoom);
            Zoom = newZoom;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] IncreaseZoom encountered an exception");
            throw;
        }
    }

    public void DecreaseZoom()
    {
        Log.Information("[DocumentViewer] DecreaseZoom entered, currentZoom={Zoom}, MinZoom={MinZoom}, ZoomIncrement={ZoomIncrement}", Zoom, MinZoom, ZoomIncrement);
        try
        {
            var newZoom = Math.Max(MinZoom, Zoom - Math.Max(1f, ZoomIncrement));
            Log.Debug("[DocumentViewer] DecreaseZoom computed newZoom={NewZoom}", newZoom);
            Zoom = newZoom;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] DecreaseZoom encountered an exception");
            throw;
        }
    }

    public void FitToWidth()
    {
        Log.Information("[DocumentViewer] FitToWidth entered");
        try
        {
            var textRect = GetTextRect();
            Log.Debug("[DocumentViewer] FitToWidth textRect={TextRect}", textRect);
            if (textRect.Width <= 0f)
            {
                Log.Warning("[DocumentViewer] FitToWidth early exit, textRect.Width={Width} <= 0", textRect.Width);
                return;
            }

            var layout = BuildOrGetLayout(float.PositiveInfinity);
            Log.Debug("[DocumentViewer] FitToWidth layout ContentWidth={ContentWidth}", layout.ContentWidth);
            if (layout.ContentWidth <= 0f)
            {
                Log.Warning("[DocumentViewer] FitToWidth early exit, layout.ContentWidth={ContentWidth} <= 0", layout.ContentWidth);
                return;
            }

            var fitted = (textRect.Width / layout.ContentWidth) * 100f;
            Log.Debug("[DocumentViewer] FitToWidth computed fitted={Fitted}", fitted);
            Zoom = Math.Clamp(fitted, MinZoom, MaxZoom);
            Log.Information("[DocumentViewer] FitToWidth completed, fittedZoom={Zoom}", Zoom);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] FitToWidth encountered an exception");
            throw;
        }
    }

    public void SelectAll()
    {
        Log.Information("[DocumentViewer] SelectAll entered");
        try
        {
            var length = GetText().Length;
            Log.Debug("[DocumentViewer] SelectAll text length={Length}", length);
            _selectionAnchor = 0;
            _caretIndex = length;
            Log.Debug("[DocumentViewer] SelectAll set _selectionAnchor=0, _caretIndex={CaretIndex}", _caretIndex);
            EnsureCaretVisible();
            Log.Debug("[DocumentViewer] SelectAll EnsureCaretVisible completed");
            InvalidateVisual();
            Log.Debug("[DocumentViewer] SelectAll completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] SelectAll encountered an exception");
            throw;
        }
    }

    public void Copy()
    {
        Log.Information("[DocumentViewer] Copy entered, SelectionLength={SelectionLength}", SelectionLength);
        try
        {
            if (SelectionLength <= 0)
            {
                Log.Warning("[DocumentViewer] Copy early exit, SelectionLength={SelectionLength} <= 0", SelectionLength);
                return;
            }

            var text = GetText();
            var start = SelectionStart;
            var length = SelectionLength;
            Log.Debug("[DocumentViewer] Copy text={Text}, start={Start}, length={Length}", text.Substring(start, Math.Min(length, text.Length - start)), start, length);
            TextClipboard.SetText(text.Substring(start, length));
            Log.Debug("[DocumentViewer] Copy set clipboard text");

            var fragmentXml = FlowDocumentSerializer.SerializeRange(Document, start, start + length);
            TextClipboard.SetData(FlowDocumentSerializer.ClipboardFormat, fragmentXml);
            TextClipboard.SetData("Xaml", fragmentXml);
            Log.Debug("[DocumentViewer] Copy set clipboard data formats");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] Copy encountered an exception");
            throw;
        }
    }

    public void ScrollToVerticalOffset(float offset)
    {
        Log.Information("[DocumentViewer] ScrollToVerticalOffset entered, offset={Offset}", offset);
        try
        {
            SetOffsets(_horizontalOffset, offset);
            Log.Debug("[DocumentViewer] ScrollToVerticalOffset completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] ScrollToVerticalOffset encountered an exception");
            throw;
        }
    }

    public void ScrollToHorizontalOffset(float offset)
    {
        Log.Information("[DocumentViewer] ScrollToHorizontalOffset entered, offset={Offset}", offset);
        try
        {
            SetOffsets(offset, _verticalOffset);
            Log.Debug("[DocumentViewer] ScrollToHorizontalOffset completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] ScrollToHorizontalOffset encountered an exception");
            throw;
        }
    }

    public bool HandleTextInputFromInput(char character)
    {
        Log.Debug("[DocumentViewer] HandleTextInputFromInput entered, character={Character}", character);
        _ = character;
        Log.Debug("[DocumentViewer] HandleTextInputFromInput returning false");
        return false;
    }

    public bool HandleKeyDownFromInput(Keys key, ModifierKeys modifiers)
    {
        Log.Debug("[DocumentViewer] HandleKeyDownFromInput entered, key={Key}, modifiers={Modifiers}, IsEnabled={IsEnabled}, IsFocused={IsFocused}", key, modifiers, IsEnabled, IsFocused);
        try
        {
            if (!IsEnabled || !IsFocused)
            {
                Log.Warning("[DocumentViewer] HandleKeyDownFromInput early exit, IsEnabled={IsEnabled}, IsFocused={IsFocused}", IsEnabled, IsFocused);
                return false;
            }

            var shift = (modifiers & ModifierKeys.Shift) != 0;
            var ctrl = (modifiers & ModifierKeys.Control) != 0;
            Log.Debug("[DocumentViewer] HandleKeyDownFromInput shift={Shift}, ctrl={Ctrl}", shift, ctrl);

            switch (key)
            {
                case Keys.Left:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.Left");
                    MoveCaretByCharacter(-1, shift, ctrl);
                    return true;
                case Keys.Right:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.Right");
                    MoveCaretByCharacter(1, shift, ctrl);
                    return true;
                case Keys.Up:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.Up");
                    MoveCaretByLine(moveUp: true, shift);
                    return true;
                case Keys.Down:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.Down");
                    MoveCaretByLine(moveUp: false, shift);
                    return true;
                case Keys.Home:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.Home, ctrl={Ctrl}", ctrl);
                    if (ctrl)
                    {
                        SetCaret(0, shift);
                    }
                    else
                    {
                        MoveCaretToLineBoundary(moveToLineStart: true, shift);
                    }
                    return true;
                case Keys.End:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.End, ctrl={Ctrl}", ctrl);
                    if (ctrl)
                    {
                        SetCaret(GetText().Length, shift);
                    }
                    else
                    {
                        MoveCaretToLineBoundary(moveToLineStart: false, shift);
                    }
                    return true;
                case Keys.PageUp:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.PageUp, shift={Shift}", shift);
                    if (shift)
                    {
                        ExpandSelectionByPage(up: true);
                    }
                    else
                    {
                        PreviousPage();
                        CollapseSelectionAtCaret();
                    }
                    return true;
                case Keys.PageDown:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.PageDown, shift={Shift}", shift);
                    if (shift)
                    {
                        ExpandSelectionByPage(up: false);
                    }
                    else
                    {
                        NextPage();
                        CollapseSelectionAtCaret();
                    }
                    return true;
                case Keys.A when ctrl:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.A+Ctrl");
                    SelectAll();
                    return true;
                case Keys.C when ctrl:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.C+Ctrl");
                    Copy();
                    return true;
                case Keys.Enter when ctrl:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput Keys.Enter+Ctrl");
                    return TryActivateHyperlinkAtSelection();
                default:
                    Log.Debug("[DocumentViewer] HandleKeyDownFromInput key={Key} not handled by switch, delegating to InputGestureService", key);
                    return InputGestureService.Execute(key, modifiers, this, this);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] HandleKeyDownFromInput encountered an exception");
            throw;
        }
    }

    public bool HandlePointerDownFromInput(Vector2 pointerPosition, bool extendSelection)
    {
        Log.Debug("[DocumentViewer] HandlePointerDownFromInput entered, pointerPosition={PointerPosition}, extendSelection={ExtendSelection}, IsEnabled={IsEnabled}", pointerPosition, extendSelection, IsEnabled);
        try
        {
            if (!IsEnabled)
            {
                Log.Warning("[DocumentViewer] HandlePointerDownFromInput early exit, IsEnabled={IsEnabled}", IsEnabled);
                return false;
            }

            var textRect = GetTextRect();
            Log.Debug("[DocumentViewer] HandlePointerDownFromInput textRect={TextRect}", textRect);
            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            var offset = DocumentViewportController.HitTestDocumentOffset(layout, pointerPosition, textRect, _horizontalOffset, _verticalOffset, ZoomScale);
            Log.Debug("[DocumentViewer] HandlePointerDownFromInput offset={Offset}", offset);
            _pendingPointerHyperlink = DocumentViewportController.ResolveHyperlinkAtOffset(Document, offset);
            Log.Debug("[DocumentViewer] HandlePointerDownFromInput pending hyperlink={Hyperlink}", _pendingPointerHyperlink != null);

            var clickCount = _interactionState.RegisterPointerDown(offset);
            Log.Debug("[DocumentViewer] HandlePointerDownFromInput clickCount={ClickCount}", clickCount);
            if (clickCount == 3)
            {
                Log.Debug("[DocumentViewer] HandlePointerDownFromInput triple click, selecting paragraph");
                SelectParagraphAt(offset);
            }
            else if (clickCount == 2)
            {
                Log.Debug("[DocumentViewer] HandlePointerDownFromInput double click, selecting word");
                SelectWordAt(offset);
            }
            else
            {
                Log.Debug("[DocumentViewer] HandlePointerDownFromInput single click, setting caret");
                SetCaret(offset, extendSelection);
            }

            _pointerSelectionMoved = false;
            _isSelectingWithPointer = true;
            _caretBlinkSeconds = 0f;
            _isCaretVisible = true;
            Log.Debug("[DocumentViewer] HandlePointerDownFromInput updated state, _isSelectingWithPointer={IsSelectingWithPointer}", _isSelectingWithPointer);
            InvalidateVisual();
            Log.Debug("[DocumentViewer] HandlePointerDownFromInput completed, returning true");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] HandlePointerDownFromInput encountered an exception");
            throw;
        }
    }

    public bool HandlePointerMoveFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[DocumentViewer] HandlePointerMoveFromInput entered, pointerPosition={PointerPosition}, IsEnabled={IsEnabled}, IsFocused={IsFocused}, _isSelectingWithPointer={IsSelectingWithPointer}", pointerPosition, IsEnabled, IsFocused, _isSelectingWithPointer);
        try
        {
            if (!IsEnabled || !IsFocused || !_isSelectingWithPointer)
            {
                Log.Warning("[DocumentViewer] HandlePointerMoveFromInput early exit, IsEnabled={IsEnabled}, IsFocused={IsFocused}, _isSelectingWithPointer={IsSelectingWithPointer}", IsEnabled, IsFocused, _isSelectingWithPointer);
                return false;
            }

            var textRect = GetTextRect();
            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            var offset = DocumentViewportController.HitTestDocumentOffset(layout, pointerPosition, textRect, _horizontalOffset, _verticalOffset, ZoomScale);
            Log.Debug("[DocumentViewer] HandlePointerMoveFromInput offset={Offset}", offset);
            _caretIndex = offset;
            _pointerSelectionMoved = true;
            Log.Debug("[DocumentViewer] HandlePointerMoveFromInput updated _caretIndex={CaretIndex}, _pointerSelectionMoved={PointerSelectionMoved}", _caretIndex, _pointerSelectionMoved);
            EnsureCaretVisible();
            _caretBlinkSeconds = 0f;
            _isCaretVisible = true;
            Log.Debug("[DocumentViewer] HandlePointerMoveFromInput updated caret visibility");
            InvalidateVisual();
            Log.Debug("[DocumentViewer] HandlePointerMoveFromInput completed, returning true");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] HandlePointerMoveFromInput encountered an exception");
            throw;
        }
    }

    public bool HandlePointerUpFromInput()
    {
        Log.Debug("[DocumentViewer] HandlePointerUpFromInput entered, _isSelectingWithPointer={IsSelectingWithPointer}, _pointerSelectionMoved={PointerSelectionMoved}, _pendingPointerHyperlink={HasHyperlink}", _isSelectingWithPointer, _pointerSelectionMoved, _pendingPointerHyperlink != null);
        try
        {
            if (!_isSelectingWithPointer)
            {
                Log.Warning("[DocumentViewer] HandlePointerUpFromInput early exit, _isSelectingWithPointer={IsSelectingWithPointer}", _isSelectingWithPointer);
                return false;
            }

            _isSelectingWithPointer = false;
            Log.Debug("[DocumentViewer] HandlePointerUpFromInput cleared _isSelectingWithPointer");
            if (!_pointerSelectionMoved && SelectionLength == 0 && _pendingPointerHyperlink != null)
            {
                Log.Debug("[DocumentViewer] HandlePointerUpFromInput activating hyperlink={Hyperlink}", _pendingPointerHyperlink);
                TryActivateHyperlink(_pendingPointerHyperlink);
            }

            _pendingPointerHyperlink = null;
            Log.Debug("[DocumentViewer] HandlePointerUpFromInput completed, returning true");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] HandlePointerUpFromInput encountered an exception");
            throw;
        }
    }

    public bool HandleMouseWheelFromInput(int delta)
    {
        Log.Debug("[DocumentViewer] HandleMouseWheelFromInput entered, delta={Delta}, IsEnabled={IsEnabled}", delta, IsEnabled);
        try
        {
            if (!IsEnabled || delta == 0)
            {
                Log.Warning("[DocumentViewer] HandleMouseWheelFromInput early exit, IsEnabled={IsEnabled}, delta={Delta}", IsEnabled, delta);
                return false;
            }

            var before = _verticalOffset;
            Log.Debug("[DocumentViewer] HandleMouseWheelFromInput before offset={Before}", before);
            _verticalOffset -= MathF.Sign(delta) * DocumentViewerInteractionState.ResolveLineScrollAmount(this);
            Log.Debug("[DocumentViewer] HandleMouseWheelFromInput after raw offset={Offset}", _verticalOffset);
            ClampOffsetsForCurrentLayout();
            Log.Debug("[DocumentViewer] HandleMouseWheelFromInput after clamp offset={Offset}", _verticalOffset);
            if (MathF.Abs(before - _verticalOffset) <= 0.01f)
            {
                Log.Warning("[DocumentViewer] HandleMouseWheelFromInput early exit, offset change={Change} <= 0.01", MathF.Abs(before - _verticalOffset));
                return false;
            }

            SetOffsets(_horizontalOffset, _verticalOffset);
            Log.Debug("[DocumentViewer] HandleMouseWheelFromInput completed, returning true");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] HandleMouseWheelFromInput encountered an exception");
            throw;
        }
    }

    public void SetMouseOverFromInput(bool isMouseOver)
    {
        Log.Debug("[DocumentViewer] SetMouseOverFromInput entered, isMouseOver={IsMouseOver}, current IsMouseOver={CurrentIsMouseOver}", isMouseOver, IsMouseOver);
        try
        {
            if (IsMouseOver == isMouseOver)
            {
                Log.Debug("[DocumentViewer] SetMouseOverFromInput early exit, no change");
                return;
            }

            IsMouseOver = isMouseOver;
            Log.Debug("[DocumentViewer] SetMouseOverFromInput updated IsMouseOver");
            if (!isMouseOver)
            {
                Log.Debug("[DocumentViewer] SetMouseOverFromInput clearing hovered hyperlink");
                SetHoveredHyperlink(null);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] SetMouseOverFromInput encountered an exception");
            throw;
        }
    }

    public void SetFocusedFromInput(bool isFocused)
    {
        Log.Debug("[DocumentViewer] SetFocusedFromInput entered, isFocused={IsFocused}, current IsFocused={CurrentIsFocused}", isFocused, IsFocused);
        try
        {
            if (IsFocused == isFocused)
            {
                Log.Debug("[DocumentViewer] SetFocusedFromInput early exit, no change");
                return;
            }

            IsFocused = isFocused;
            Log.Debug("[DocumentViewer] SetFocusedFromInput updated IsFocused");
            _caretBlinkSeconds = 0f;
            _isCaretVisible = isFocused;
            _isSelectingWithPointer = false;
            Log.Debug("[DocumentViewer] SetFocusedFromInput updated _isSelectingWithPointer=false, _isCaretVisible={IsCaretVisible}", _isCaretVisible);
            if (isFocused)
            {
                Log.Debug("[DocumentViewer] SetFocusedFromInput calling EnsureCaretVisible");
                EnsureCaretVisible();
            }

            InvalidateVisual();
            Log.Debug("[DocumentViewer] SetFocusedFromInput completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] SetFocusedFromInput encountered an exception");
            throw;
        }
    }

    public void UpdateHoveredHyperlinkFromPointer(Vector2 pointerPosition)
    {
        Log.Debug("[DocumentViewer] UpdateHoveredHyperlinkFromPointer entered, pointerPosition={PointerPosition}, IsEnabled={IsEnabled}", pointerPosition, IsEnabled);
        try
        {
            if (!IsEnabled)
            {
                Log.Warning("[DocumentViewer] UpdateHoveredHyperlinkFromPointer early exit, IsEnabled={IsEnabled}", IsEnabled);
                SetHoveredHyperlink(null);
                return;
            }

            var textRect = GetTextRect();
            Log.Debug("[DocumentViewer] UpdateHoveredHyperlinkFromPointer textRect={TextRect}", textRect);
            if (pointerPosition.X < textRect.X ||
                pointerPosition.Y < textRect.Y ||
                pointerPosition.X > textRect.X + textRect.Width ||
                pointerPosition.Y > textRect.Y + textRect.Height)
            {
                Log.Warning("[DocumentViewer] UpdateHoveredHyperlinkFromPointer pointer outside text rect, clearing hyperlink");
                SetHoveredHyperlink(null);
                return;
            }

            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            var offset = DocumentViewportController.HitTestDocumentOffset(layout, pointerPosition, textRect, _horizontalOffset, _verticalOffset, ZoomScale);
            Log.Debug("[DocumentViewer] UpdateHoveredHyperlinkFromPointer offset={Offset}", offset);
            var hyperlink = DocumentViewportController.ResolveHyperlinkAtOffset(Document, offset);
            Log.Debug("[DocumentViewer] UpdateHoveredHyperlinkFromPointer resolved hyperlink={Hyperlink}", hyperlink != null);
            SetHoveredHyperlink(hyperlink);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] UpdateHoveredHyperlinkFromPointer encountered an exception");
            throw;
        }
    }

    public bool TryConsumeRenderDirtyBoundsHint(out LayoutRect bounds)
    {
        Log.Debug("[DocumentViewer] TryConsumeRenderDirtyBoundsHint entered, _hasPendingRenderDirtyBoundsHint={HasHint}", _hasPendingRenderDirtyBoundsHint);
        if (!_hasPendingRenderDirtyBoundsHint)
        {
            bounds = default;
            Log.Debug("[DocumentViewer] TryConsumeRenderDirtyBoundsHint returning false, no hint");
            return false;
        }

        bounds = _pendingRenderDirtyBoundsHint;
        _hasPendingRenderDirtyBoundsHint = false;
        Log.Debug("[DocumentViewer] TryConsumeRenderDirtyBoundsHint returning true, bounds={Bounds}", bounds);
        return true;
    }

    public override void InvalidateVisual()
    {
        Log.Debug("[DocumentViewer] InvalidateVisual entered");
        _hasPendingRenderDirtyBoundsHint = false;
        Log.Debug("[DocumentViewer] InvalidateVisual cleared _hasPendingRenderDirtyBoundsHint");
        base.InvalidateVisual();
        Log.Debug("[DocumentViewer] InvalidateVisual completed");
    }

    public override void Update(GameTime gameTime)
    {
        Log.Debug("[DocumentViewer] Update entered, gameTime={GameTime}", gameTime.TotalGameTime);
        try
        {
            base.Update(gameTime);
            Log.Debug("[DocumentViewer] Update base completed");
            UpdateDocumentViewerState(gameTime);
            Log.Debug("[DocumentViewer] Update completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] Update encountered an exception");
            throw;
        }
    }

    bool IUiRootUpdateParticipant.IsFrameUpdateActive => IsFocused;

    void IUiRootUpdateParticipant.UpdateFromUiRoot(GameTime gameTime)
    {
        Log.Debug("[DocumentViewer] IUiRootUpdateParticipant.UpdateFromUiRoot entered, gameTime={GameTime}", gameTime.TotalGameTime);
        RecordUpdateCallFromUiRoot();
        Log.Debug("[DocumentViewer] IUiRootUpdateParticipant.UpdateFromUiRoot recorded call");
        UpdateDocumentViewerState(gameTime);
        Log.Debug("[DocumentViewer] IUiRootUpdateParticipant.UpdateFromUiRoot completed");
    }

    private void UpdateDocumentViewerState(GameTime gameTime)
    {
        Log.Debug("[DocumentViewer] UpdateDocumentViewerState entered, IsFocused={IsFocused}", IsFocused);
        if (!IsFocused)
        {
            Log.Debug("[DocumentViewer] UpdateDocumentViewerState early exit, not focused");
            return;
        }

        _caretBlinkSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;
        Log.Debug("[DocumentViewer] UpdateDocumentViewerState _caretBlinkSeconds={CaretBlinkSeconds}", _caretBlinkSeconds);
        if (_caretBlinkSeconds >= 0.5f)
        {
            _caretBlinkSeconds = 0f;
            _isCaretVisible = !_isCaretVisible;
            Log.Debug("[DocumentViewer] UpdateDocumentViewerState toggled caret, _isCaretVisible={IsCaretVisible}", _isCaretVisible);
            InvalidateVisual();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[DocumentViewer] MeasureOverride entered, availableSize={AvailableSize}", availableSize);
        try
        {
            var textRect = GetTextRectForMeasure(availableSize);
            Log.Debug("[DocumentViewer] MeasureOverride textRect={TextRect}", textRect);
            var availableDocumentWidth = textRect.Width <= 0f ? float.PositiveInfinity : textRect.Width / ZoomScale;
            Log.Debug("[DocumentViewer] MeasureOverride availableDocumentWidth={AvailableDocumentWidth}", availableDocumentWidth);
            var layout = BuildOrGetLayout(availableDocumentWidth);
            _lastMeasuredLayout = layout;
            Log.Debug("[DocumentViewer] MeasureOverride layout built, ContentWidth={ContentWidth}, ContentHeight={ContentHeight}", layout.ContentWidth, layout.ContentHeight);

            UpdateViewportAndExtent(layout, textRect.Width, textRect.Height);
            Log.Debug("[DocumentViewer] MeasureOverride UpdateViewportAndExtent completed");

            var result = new Vector2(
                (layout.ContentWidth * ZoomScale) + Padding.Horizontal + (BorderThickness * 2f),
                (layout.ContentHeight * ZoomScale) + Padding.Vertical + (BorderThickness * 2f));
            Log.Debug("[DocumentViewer] MeasureOverride returning={Result}", result);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] MeasureOverride encountered an exception");
            throw;
        }
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[DocumentViewer] OnRender entered, spriteBatch={SpriteBatch}", spriteBatch);
        try
        {
            UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background * Opacity);
            Log.Debug("[DocumentViewer] OnRender drew background");
            if (BorderThickness > 0f)
            {
                Log.Debug("[DocumentViewer] OnRender drawing border, thickness={Thickness}", BorderThickness);
                UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush * Opacity);
            }

            var textRect = GetTextRect();
            Log.Debug("[DocumentViewer] OnRender textRect={TextRect}", textRect);
            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            Log.Debug("[DocumentViewer] OnRender layout built");
            UpdateViewportAndExtent(layout, textRect.Width, textRect.Height);
            Log.Debug("[DocumentViewer] OnRender UpdateViewportAndExtent completed");
            ClampOffsetsForCurrentLayout(layout, textRect);
            Log.Debug("[DocumentViewer] OnRender ClampOffsetsForCurrentLayout completed");

            DrawSelection(spriteBatch, textRect, layout);
            Log.Debug("[DocumentViewer] OnRender DrawSelection completed");

            Log.Debug("[DocumentViewer] OnRender iterating layout runs, count={Count}", layout.Runs.Count);
            for (var i = 0; i < layout.Runs.Count; i++)
            {
                var run = layout.Runs[i];
                Log.Debug("[DocumentViewer] OnRender processing run index={Index}", i);
                if (string.IsNullOrEmpty(run.Text))
                {
                    Log.Debug("[DocumentViewer] OnRender run index={Index} skipped, empty text", i);
                    continue;
                }

                var localX = (run.Bounds.X * ZoomScale) - _horizontalOffset;
                var localY = (run.Bounds.Y * ZoomScale) - _verticalOffset;
                var position = new Vector2(textRect.X + localX, textRect.Y + localY);
                var runHeight = run.Bounds.Height * ZoomScale;
                Log.Debug("[DocumentViewer] OnRender run index={Index} position={Position}, runHeight={RunHeight}", i, position, runHeight);
                if (position.Y + runHeight < textRect.Y || position.Y > textRect.Y + textRect.Height)
                {
                    Log.Debug("[DocumentViewer] OnRender run index={Index} skipped, outside viewport", i);
                    continue;
                }

                var color = ResolveRunColor(run.Style);
                Log.Debug("[DocumentViewer] OnRender run index={Index} resolved color={Color}", i, color);
                DrawRunString(spriteBatch, run.Text, position, color * Opacity, run.Style);
                Log.Debug("[DocumentViewer] OnRender drew run index={Index}", i);

                if (run.Style.IsUnderline)
                {
                    Log.Debug("[DocumentViewer] OnRender run index={Index} drawing underline", i);
                    var underlineY = position.Y + runHeight - 1f;
                    UiDrawing.DrawFilledRect(
                        spriteBatch,
                        new LayoutRect(position.X, underlineY, Math.Max(1f, run.Bounds.Width * ZoomScale), 1f),
                        color * Opacity);
                }
            }

            DrawTableBorders(spriteBatch, textRect, layout);
            Log.Debug("[DocumentViewer] OnRender DrawTableBorders completed");
            DrawPageSeparators(spriteBatch, textRect);
            Log.Debug("[DocumentViewer] OnRender DrawPageSeparators completed");

            if (IsFocused && _isCaretVisible)
            {
                Log.Debug("[DocumentViewer] OnRender drawing caret");
                DrawCaret(spriteBatch, textRect, layout);
            }

            CaptureDirtyHint(layout, textRect);
            _lastRenderedLayout = layout;
            Log.Debug("[DocumentViewer] OnRender completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] OnRender encountered an exception");
            throw;
        }
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[DocumentViewer] TryGetClipRect entered");
        clipRect = LayoutSlot;
        Log.Debug("[DocumentViewer] TryGetClipRect returning true, clipRect={ClipRect}", clipRect);
        return true;
    }

    protected override void OnResourceScopeChanged(object? sender, ResourceDictionaryChangedEventArgs e)
    {
        Log.Debug("[DocumentViewer] OnResourceScopeChanged entered, sender={Sender}", sender);
        base.OnResourceScopeChanged(sender, e);
        ApplyHyperlinkImplicitStyles();
        Log.Debug("[DocumentViewer] OnResourceScopeChanged completed");
    }

    private static FlowDocument CreateDefaultDocument()
    {
        Log.Debug("[DocumentViewer] CreateDefaultDocument entered");
        var document = new FlowDocument();
        var paragraph = new Paragraph();
        paragraph.Inlines.Add(new Run(string.Empty));
        document.Blocks.Add(paragraph);
        Log.Debug("[DocumentViewer] CreateDefaultDocument returning new empty document");
        return document;
    }

    private void RegisterCommandBindings()
    {
        Log.Debug("[DocumentViewer] RegisterCommandBindings entered");
        try
        {
            CommandBindings.Add(new CommandBinding(NavigationCommands.NextPage, (_, _) => NextPage(), (_, args) => args.CanExecute = CanGoToNextPage));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added NextPage binding");
            CommandBindings.Add(new CommandBinding(NavigationCommands.PreviousPage, (_, _) => PreviousPage(), (_, args) => args.CanExecute = CanGoToPreviousPage));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added PreviousPage binding");
            CommandBindings.Add(new CommandBinding(NavigationCommands.FirstPage, (_, _) => FirstPage(), (_, args) => args.CanExecute = PageCount > 0 && MasterPageNumber > 1));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added FirstPage binding");
            CommandBindings.Add(new CommandBinding(NavigationCommands.LastPage, (_, _) => LastPage(), (_, args) => args.CanExecute = PageCount > 0 && MasterPageNumber < PageCount));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added LastPage binding");
            CommandBindings.Add(
                new CommandBinding(
                    NavigationCommands.GoToPage,
                    (_, args) =>
                    {
                        Log.Debug("[DocumentViewer] RegisterCommandBindings GoToPage executed, parameter={Parameter}", args.Parameter);
                        if (TryConvertToInt(args.Parameter, out var pageNumber))
                        {
                            GoToPage(pageNumber);
                        }
                    },
                    (_, args) => args.CanExecute = TryConvertToInt(args.Parameter, out var pageNumber) && pageNumber >= 1 && pageNumber <= PageCount));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added GoToPage binding");

            CommandBindings.Add(new CommandBinding(NavigationCommands.IncreaseZoom, (_, _) => IncreaseZoom(), (_, args) => args.CanExecute = CanIncreaseZoom));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added IncreaseZoom binding");
            CommandBindings.Add(new CommandBinding(NavigationCommands.DecreaseZoom, (_, _) => DecreaseZoom(), (_, args) => args.CanExecute = CanDecreaseZoom));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added DecreaseZoom binding");
            CommandBindings.Add(new CommandBinding(NavigationCommands.FitToWidth, (_, _) => FitToWidth(), (_, args) => args.CanExecute = true));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added FitToWidth binding");

            CommandBindings.Add(new CommandBinding(EditingCommands.Copy, (_, _) => Copy(), (_, args) => args.CanExecute = SelectionLength > 0));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added Copy binding");
            CommandBindings.Add(new CommandBinding(EditingCommands.SelectAll, (_, _) => SelectAll(), (_, args) => args.CanExecute = true));
            Log.Debug("[DocumentViewer] RegisterCommandBindings added SelectAll binding");

            CommandBindings.Add(new CommandBinding(EditingCommands.Cut, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.Paste, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.ToggleBold, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.ToggleItalic, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.ToggleUnderline, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.IncreaseListLevel, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.DecreaseListLevel, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.InsertTable, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.SplitCell, (_, _) => { }, (_, args) => args.CanExecute = false));
            CommandBindings.Add(new CommandBinding(EditingCommands.MergeCells, (_, _) => { }, (_, args) => args.CanExecute = false));
            Log.Debug("[DocumentViewer] RegisterCommandBindings completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] RegisterCommandBindings encountered an exception");
            throw;
        }
    }

    private void RegisterInputBindings()
    {
        Log.Debug("[DocumentViewer] RegisterInputBindings entered");
        try
        {
            AddKeyBinding(Keys.C, ModifierKeys.Control, EditingCommands.Copy);
            Log.Debug("[DocumentViewer] RegisterInputBindings added Ctrl+C binding");
            AddKeyBinding(Keys.A, ModifierKeys.Control, EditingCommands.SelectAll);
            Log.Debug("[DocumentViewer] RegisterInputBindings added Ctrl+A binding");
            AddKeyBinding(Keys.PageDown, ModifierKeys.None, NavigationCommands.NextPage);
            Log.Debug("[DocumentViewer] RegisterInputBindings added PageDown binding");
            AddKeyBinding(Keys.PageUp, ModifierKeys.None, NavigationCommands.PreviousPage);
            Log.Debug("[DocumentViewer] RegisterInputBindings added PageUp binding");
            Log.Debug("[DocumentViewer] RegisterInputBindings completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] RegisterInputBindings encountered an exception");
            throw;
        }
    }

    private void AddKeyBinding(Keys key, ModifierKeys modifiers, RoutedCommand command)
    {
        Log.Debug("[DocumentViewer] AddKeyBinding entered, key={Key}, modifiers={Modifiers}, command={Command}", key, modifiers, command);
        InputBindings.Add(new KeyBinding
        {
            Key = key,
            Modifiers = modifiers,
            Command = command
        });
        Log.Debug("[DocumentViewer] AddKeyBinding completed");
    }

    private void OnDocumentPropertyChanged(FlowDocument? oldDocument, FlowDocument? newDocument)
    {
        Log.Debug("[DocumentViewer] OnDocumentPropertyChanged entered, oldDocument={OldDocument}, newDocument={NewDocument}", oldDocument != null, newDocument != null);
        try
        {
            SetHoveredHyperlink(null);
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged cleared hovered hyperlink");
            if (oldDocument != null)
            {
                Log.Debug("[DocumentViewer] OnDocumentPropertyChanged removing old document change handler");
                oldDocument.Changed -= OnDocumentChanged;
            }

            if (newDocument != null)
            {
                Log.Debug("[DocumentViewer] OnDocumentPropertyChanged adding new document change handler");
                newDocument.Changed += OnDocumentChanged;
            }

            ClampSelectionToTextLength();
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged ClampSelectionToTextLength completed");
            ApplyHyperlinkImplicitStyles();
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged ApplyHyperlinkImplicitStyles completed");
            _layoutCache.Invalidate();
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged invalidated layout cache");
            _lastMeasuredLayout = null;
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged cleared _lastMeasuredLayout");
            InvalidateMeasure();
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged InvalidateMeasure completed");
            InvalidateVisual();
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged InvalidateVisual completed");
            RaiseRoutedEventInternal(DocumentChangedEvent, new RoutedSimpleEventArgs(DocumentChangedEvent));
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged raised DocumentChangedEvent");
            RefreshPageMetrics();
            Log.Debug("[DocumentViewer] OnDocumentPropertyChanged RefreshPageMetrics completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] OnDocumentPropertyChanged encountered an exception");
            throw;
        }
    }

    private void OnDocumentChanged(object? sender, EventArgs e)
    {
        Log.Debug("[DocumentViewer] OnDocumentChanged entered, sender={Sender}", sender);
        _ = sender;
        _ = e;
        try
        {
            ClampSelectionToTextLength();
            Log.Debug("[DocumentViewer] OnDocumentChanged ClampSelectionToTextLength completed");
            ApplyHyperlinkImplicitStyles();
            Log.Debug("[DocumentViewer] OnDocumentChanged ApplyHyperlinkImplicitStyles completed");
            _layoutCache.Invalidate();
            Log.Debug("[DocumentViewer] OnDocumentChanged invalidated layout cache");
            InvalidateMeasure();
            Log.Debug("[DocumentViewer] OnDocumentChanged InvalidateMeasure completed");
            InvalidateVisual();
            Log.Debug("[DocumentViewer] OnDocumentChanged InvalidateVisual completed");
            RaiseRoutedEventInternal(DocumentChangedEvent, new RoutedSimpleEventArgs(DocumentChangedEvent));
            Log.Debug("[DocumentViewer] OnDocumentChanged raised DocumentChangedEvent");
            RefreshPageMetrics();
            Log.Debug("[DocumentViewer] OnDocumentChanged RefreshPageMetrics completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] OnDocumentChanged encountered an exception");
            throw;
        }
    }

    private void OnZoomChanged()
    {
        Log.Debug("[DocumentViewer] OnZoomChanged entered, Zoom={Zoom}", Zoom);
        try
        {
            var (effectiveMinZoom, effectiveMaxZoom) = GetEffectiveZoomBounds();
            Log.Debug("[DocumentViewer] OnZoomChanged effective bounds min={MinZoom}, max={MaxZoom}", effectiveMinZoom, effectiveMaxZoom);
            var coerced = Math.Clamp(Zoom, effectiveMinZoom, effectiveMaxZoom);
            Log.Debug("[DocumentViewer] OnZoomChanged coerced={Coerced}", coerced);
            if (Math.Abs(coerced - Zoom) > 0.001f)
            {
                Log.Warning("[DocumentViewer] OnZoomChanged coerced value differs, updating Zoom={Coerced}", coerced);
                Zoom = coerced;
                return;
            }

            Log.Debug("[DocumentViewer] OnZoomChanged refresh zoom capabilities and clamping offsets");
            RefreshZoomCapabilities();
            Log.Debug("[DocumentViewer] OnZoomChanged RefreshZoomCapabilities completed");
            ClampOffsetsForCurrentLayout();
            Log.Debug("[DocumentViewer] OnZoomChanged ClampOffsetsForCurrentLayout completed");
            RefreshPageMetrics();
            Log.Debug("[DocumentViewer] OnZoomChanged RefreshPageMetrics completed");
            InvalidateMeasure();
            Log.Debug("[DocumentViewer] OnZoomChanged InvalidateMeasure completed");
            InvalidateVisual();
            Log.Debug("[DocumentViewer] OnZoomChanged completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] OnZoomChanged encountered an exception");
            throw;
        }
    }

    private void OnZoomBoundsChanged()
    {
        Log.Debug("[DocumentViewer] OnZoomBoundsChanged entered, Zoom={Zoom}, MinZoom={MinZoom}, MaxZoom={MaxZoom}", Zoom, MinZoom, MaxZoom);
        try
        {
            var (effectiveMinZoom, effectiveMaxZoom) = GetEffectiveZoomBounds();
            Log.Debug("[DocumentViewer] OnZoomBoundsChanged effective bounds min={MinZoom}, max={MaxZoom}", effectiveMinZoom, effectiveMaxZoom);
            var coerced = Math.Clamp(Zoom, effectiveMinZoom, effectiveMaxZoom);
            Log.Debug("[DocumentViewer] OnZoomBoundsChanged coerced={Coerced}", coerced);
            if (Math.Abs(coerced - Zoom) > 0.001f)
            {
                Log.Warning("[DocumentViewer] OnZoomBoundsChanged coerced value differs, updating Zoom={Coerced}", coerced);
                Zoom = coerced;
                return;
            }

            RefreshZoomCapabilities();
            Log.Debug("[DocumentViewer] OnZoomBoundsChanged RefreshZoomCapabilities completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] OnZoomBoundsChanged encountered an exception");
            throw;
        }
    }

    private DocumentLayoutResult BuildOrGetLayout(float availableWidth)
    {
        Log.Debug("[DocumentViewer] BuildOrGetLayout entered, availableWidth={AvailableWidth}", availableWidth);
        try
        {
            var normalizedWidth = TextWrapping == TextWrapping.NoWrap || availableWidth <= 0f
                ? float.PositiveInfinity
                : availableWidth;
            Log.Debug("[DocumentViewer] BuildOrGetLayout normalizedWidth={NormalizedWidth}, TextWrapping={TextWrapping}", normalizedWidth, TextWrapping);
            var text = GetText();
            Log.Debug("[DocumentViewer] BuildOrGetLayout text length={TextLength}", text.Length);
            var signature = HashCode.Combine(
                RuntimeHelpers.GetHashCode(Document),
                StringComparer.Ordinal.GetHashCode(text),
                UiTextRenderer.ResolveTypography(this, FontSize),
                (int)TextWrapping,
                (int)MathF.Round(normalizedWidth * 100f));
            Log.Debug("[DocumentViewer] BuildOrGetLayout signature={Signature}", signature);
            var typography = UiTextRenderer.ResolveTypography(this, FontSize);
            Log.Debug("[DocumentViewer] BuildOrGetLayout typography={Typography}", typography);
            var lineHeight = Math.Max(1f, UiTextRenderer.GetLineHeight(typography));
            Log.Debug("[DocumentViewer] BuildOrGetLayout lineHeight={LineHeight}", lineHeight);
            var key = new DocumentViewportLayoutCache.CacheKey(
                signature,
                normalizedWidth,
                TextWrapping,
                typography.GetHashCode(),
                lineHeight,
                Foreground);
            Log.Debug("[DocumentViewer] BuildOrGetLayout cache key created");

            if (_layoutCache.TryGet(key, out var cached))
            {
                Log.Debug("[DocumentViewer] BuildOrGetLayout cache hit");
                return cached;
            }

            Log.Debug("[DocumentViewer] BuildOrGetLayout cache miss, building layout");
            var settings = new DocumentLayoutSettings(
                AvailableWidth: normalizedWidth,
                Typography: typography,
                Wrapping: TextWrapping,
                Foreground: Foreground,
                LineHeight: lineHeight,
                ListIndent: lineHeight * 1.2f,
                ListMarkerGap: 4f,
                TableCellPadding: 4f,
                TableBorderThickness: 1f);
            var built = _layoutEngine.Layout(Document, settings);
            Log.Debug("[DocumentViewer] BuildOrGetLayout built layout, lineCount={LineCount}", built.Lines.Count);
            _layoutCache.Store(key, built);
            Log.Debug("[DocumentViewer] BuildOrGetLayout stored in cache");
            return built;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] BuildOrGetLayout encountered an exception");
            throw;
        }
    }

    private void UpdateViewportAndExtent(DocumentLayoutResult layout, float viewportWidth, float viewportHeight)
    {
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent entered, viewportWidth={ViewportWidth}, viewportHeight={ViewportHeight}", viewportWidth, viewportHeight);
        var scaledExtentWidth = layout.ContentWidth * ZoomScale;
        var scaledExtentHeight = layout.ContentHeight * ZoomScale;
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent scaled extent width={Width}, height={Height}", scaledExtentWidth, scaledExtentHeight);
        SetIfChanged(ExtentWidthProperty, ExtentWidth, scaledExtentWidth);
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent ExtentWidth updated");
        SetIfChanged(ExtentHeightProperty, ExtentHeight, scaledExtentHeight);
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent ExtentHeight updated");
        SetIfChanged(ViewportWidthProperty, ViewportWidth, Math.Max(0f, viewportWidth));
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent ViewportWidth updated");
        SetIfChanged(ViewportHeightProperty, ViewportHeight, Math.Max(0f, viewportHeight));
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent ViewportHeight updated");

        ClampOffsetsForCurrentLayout(layout, new LayoutRect(0f, 0f, Math.Max(0f, viewportWidth), Math.Max(0f, viewportHeight)));
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent ClampOffsetsForCurrentLayout completed");
        RefreshPageMetrics(layout, viewportHeight);
        Log.Debug("[DocumentViewer] UpdateViewportAndExtent RefreshPageMetrics completed");
    }

    private void RefreshPageMetrics(DocumentLayoutResult? layoutOverride = null, float viewportHeightOverride = float.NaN)
    {
        Log.Debug("[DocumentViewer] RefreshPageMetrics entered, layoutOverride={HasLayout}, viewportHeightOverride={ViewportHeight}", layoutOverride != null, viewportHeightOverride);
        var textRect = GetTextRect();
        Log.Debug("[DocumentViewer] RefreshPageMetrics textRect={TextRect}", textRect);
        var layout = layoutOverride ?? BuildOrGetLayout(textRect.Width / ZoomScale);
        Log.Debug("[DocumentViewer] RefreshPageMetrics using layout, ContentHeight={ContentHeight}", layout.ContentHeight);
        var viewportHeight = float.IsNaN(viewportHeightOverride) ? textRect.Height : viewportHeightOverride;
        Log.Debug("[DocumentViewer] RefreshPageMetrics viewportHeight={ViewportHeight}", viewportHeight);
        _pageMap = DocumentViewportController.BuildPageMap(layout, viewportHeight, ZoomScale);
        Log.Debug("[DocumentViewer] RefreshPageMetrics pageMap built, PageCount={PageCount}", _pageMap.PageCount);

        var oldPageCount = PageCount;
        var oldPage = MasterPageNumber;
        var oldCanNext = CanGoToNextPage;
        var oldCanPrev = CanGoToPreviousPage;
        Log.Debug("[DocumentViewer] RefreshPageMetrics old values pageCount={PageCount}, page={Page}, canNext={CanNext}, canPrev={CanPrev}", oldPageCount, oldPage, oldCanNext, oldCanPrev);

        PageCount = _pageMap.PageCount;
        Log.Debug("[DocumentViewer] RefreshPageMetrics PageCount={PageCount}", PageCount);
        MasterPageNumber = _pageMap.ResolveCurrentPageNumber(_verticalOffset / ZoomScale);
        Log.Debug("[DocumentViewer] RefreshPageMetrics MasterPageNumber={MasterPageNumber}", MasterPageNumber);
        CanGoToNextPage = PageCount > 0 && MasterPageNumber < PageCount;
        CanGoToPreviousPage = PageCount > 0 && MasterPageNumber > 1;
        Log.Debug("[DocumentViewer] RefreshPageMetrics CanGoToNextPage={CanNext}, CanGoToPreviousPage={CanPrev}", CanGoToNextPage, CanGoToPreviousPage);
        RefreshZoomCapabilities();
        Log.Debug("[DocumentViewer] RefreshPageMetrics RefreshZoomCapabilities completed");

        if (oldPageCount != PageCount)
        {
            Log.Information("[DocumentViewer] RefreshPageMetrics PageCount changed from {OldPageCount} to {NewPageCount}, raising PageCountChangedEvent", oldPageCount, PageCount);
            RaiseRoutedEventInternal(PageCountChangedEvent, new RoutedSimpleEventArgs(PageCountChangedEvent));
        }

        if (oldPage != MasterPageNumber || oldCanNext != CanGoToNextPage || oldCanPrev != CanGoToPreviousPage)
        {
            Log.Information("[DocumentViewer] RefreshPageMetrics Page view changed (page={OldPage}->{NewPage}, canNext={OldCanNext}->{NewCanNext}, canPrev={OldCanPrev}->{NewCanPrev}), raising PageViewChangedEvent", oldPage, MasterPageNumber, oldCanNext, CanGoToNextPage, oldCanPrev, CanGoToPreviousPage);
            RaiseRoutedEventInternal(PageViewChangedEvent, new RoutedSimpleEventArgs(PageViewChangedEvent));
        }
    }

    private void ClampOffsetsForCurrentLayout()
    {
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout (no-arg) entered");
        var textRect = GetTextRect();
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout textRect={TextRect}", textRect);
        var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
        ClampOffsetsForCurrentLayout(layout, textRect);
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout (no-arg) completed");
    }

    private void ClampOffsetsForCurrentLayout(DocumentLayoutResult layout, LayoutRect textRect)
    {
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout entered, horizontalOffset={HorizontalOffset}, verticalOffset={VerticalOffset}, layoutWidth={LayoutWidth}, layoutHeight={LayoutHeight}", _horizontalOffset, _verticalOffset, layout.ContentWidth, layout.ContentHeight);
        var h = _horizontalOffset / ZoomScale;
        var v = _verticalOffset / ZoomScale;
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout scaled h={H}, v={V}", h, v);
        DocumentViewportController.ClampOffsets(ref h, ref v, layout, textRect.Width / ZoomScale, textRect.Height / ZoomScale);
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout after clamp h={H}, v={V}", h, v);
        _horizontalOffset = h * ZoomScale;
        _verticalOffset = v * ZoomScale;
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout final _horizontalOffset={HorizontalOffset}, _verticalOffset={VerticalOffset}", _horizontalOffset, _verticalOffset);

        SetIfChanged(HorizontalOffsetProperty, HorizontalOffset, _horizontalOffset);
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout HorizontalOffsetProperty updated");
        SetIfChanged(VerticalOffsetProperty, VerticalOffset, _verticalOffset);
        Log.Debug("[DocumentViewer] ClampOffsetsForCurrentLayout VerticalOffsetProperty updated");
    }

    private void SetOffsets(float horizontal, float vertical)
    {
        Log.Debug("[DocumentViewer] SetOffsets entered, horizontal={Horizontal}, vertical={Vertical}", horizontal, vertical);
        _horizontalOffset = horizontal;
        _verticalOffset = vertical;
        Log.Debug("[DocumentViewer] SetOffsets updated internal offsets");
        ClampOffsetsForCurrentLayout();
        Log.Debug("[DocumentViewer] SetOffsets ClampOffsetsForCurrentLayout completed");
        RefreshPageMetrics();
        Log.Debug("[DocumentViewer] SetOffsets RefreshPageMetrics completed");
        InvalidateVisual();
        Log.Debug("[DocumentViewer] SetOffsets completed");
    }

    private void RefreshZoomCapabilities()
    {
        Log.Debug("[DocumentViewer] RefreshZoomCapabilities entered, Zoom={Zoom}", Zoom);
        var (effectiveMinZoom, effectiveMaxZoom) = GetEffectiveZoomBounds();
        Log.Debug("[DocumentViewer] RefreshZoomCapabilities effective bounds min={MinZoom}, max={MaxZoom}", effectiveMinZoom, effectiveMaxZoom);
        CanIncreaseZoom = Zoom < effectiveMaxZoom - 0.001f;
        CanDecreaseZoom = Zoom > effectiveMinZoom + 0.001f;
        Log.Debug("[DocumentViewer] RefreshZoomCapabilities completed, CanIncreaseZoom={CanIncrease}, CanDecreaseZoom={CanDecrease}", CanIncreaseZoom, CanDecreaseZoom);
    }

    private (float Min, float Max) GetEffectiveZoomBounds()
    {
        Log.Debug("[DocumentViewer] GetEffectiveZoomBounds entered, MinZoom={MinZoom}, MaxZoom={MaxZoom}", MinZoom, MaxZoom);
        var effectiveMinZoom = Math.Max(1f, MinZoom);
        var effectiveMaxZoom = Math.Max(effectiveMinZoom, MaxZoom);
        Log.Debug("[DocumentViewer] GetEffectiveZoomBounds returning min={Min}, max={Max}", effectiveMinZoom, effectiveMaxZoom);
        return (effectiveMinZoom, effectiveMaxZoom);
    }

    private void MoveCaretByCharacter(int direction, bool extendSelection, bool byWord)
    {
        Log.Debug("[DocumentViewer] MoveCaretByCharacter entered, direction={Direction}, extendSelection={ExtendSelection}, byWord={ByWord}, _caretIndex={CaretIndex}", direction, extendSelection, byWord, _caretIndex);
        try
        {
            var text = GetText();
            Log.Debug("[DocumentViewer] MoveCaretByCharacter text length={TextLength}", text.Length);
            var target = byWord
                ? direction < 0 ? FindPreviousWordBoundary(text, _caretIndex) : FindNextWordBoundary(text, _caretIndex)
                : Math.Clamp(_caretIndex + direction, 0, text.Length);
            Log.Debug("[DocumentViewer] MoveCaretByCharacter target={Target}", target);
            SetCaret(target, extendSelection);
            Log.Debug("[DocumentViewer] MoveCaretByCharacter completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] MoveCaretByCharacter encountered an exception");
            throw;
        }
    }

    private static int FindPreviousWordBoundary(string text, int index)
    {
        Log.Debug("[DocumentViewer] FindPreviousWordBoundary entered, text length={TextLength}, index={Index}", text.Length, index);
        var i = Math.Clamp(index, 0, text.Length);
        Log.Debug("[DocumentViewer] FindPreviousWordBoundary clamped i={I}", i);
        while (i > 0 && char.IsWhiteSpace(text[i - 1]))
        {
            i--;
            Log.Debug("[DocumentViewer] FindPreviousWordBoundary skipped whitespace, i={I}", i);
        }

        while (i > 0 && !char.IsWhiteSpace(text[i - 1]))
        {
            i--;
            Log.Debug("[DocumentViewer] FindPreviousWordBoundary skipped word char, i={I}", i);
        }

        Log.Debug("[DocumentViewer] FindPreviousWordBoundary returning i={I}", i);
        return i;
    }

    private static int FindNextWordBoundary(string text, int index)
    {
        Log.Debug("[DocumentViewer] FindNextWordBoundary entered, text length={TextLength}, index={Index}", text.Length, index);
        var i = Math.Clamp(index, 0, text.Length);
        Log.Debug("[DocumentViewer] FindNextWordBoundary clamped i={I}", i);
        while (i < text.Length && !char.IsWhiteSpace(text[i]))
        {
            i++;
            Log.Debug("[DocumentViewer] FindNextWordBoundary skipped word char, i={I}", i);
        }

        while (i < text.Length && char.IsWhiteSpace(text[i]))
        {
            i++;
            Log.Debug("[DocumentViewer] FindNextWordBoundary skipped whitespace, i={I}", i);
        }

        Log.Debug("[DocumentViewer] FindNextWordBoundary returning i={I}", i);
        return i;
    }

    private void MoveCaretByLine(bool moveUp, bool extendSelection)
    {
        Log.Debug("[DocumentViewer] MoveCaretByLine entered, moveUp={MoveUp}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", moveUp, extendSelection, _caretIndex);
        try
        {
            var textRect = GetTextRect();
            Log.Debug("[DocumentViewer] MoveCaretByLine textRect={TextRect}", textRect);
            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            Log.Debug("[DocumentViewer] MoveCaretByLine layout built");
            if (!layout.TryGetCaretPosition(_caretIndex, out var currentPos))
            {
                Log.Warning("[DocumentViewer] MoveCaretByLine early exit, TryGetCaretPosition failed");
                return;
            }

            Log.Debug("[DocumentViewer] MoveCaretByLine currentPos={CurrentPos}", currentPos);
            var currentLineIndex = FindLineIndexForOffset(layout, _caretIndex);
            Log.Debug("[DocumentViewer] MoveCaretByLine currentLineIndex={CurrentLineIndex}", currentLineIndex);
            if (currentLineIndex < 0)
            {
                Log.Warning("[DocumentViewer] MoveCaretByLine early exit, currentLineIndex={CurrentLineIndex} < 0", currentLineIndex);
                return;
            }

            var targetLineIndex = Math.Clamp(currentLineIndex + (moveUp ? -1 : 1), 0, layout.Lines.Count - 1);
            Log.Debug("[DocumentViewer] MoveCaretByLine targetLineIndex={TargetLineIndex}", targetLineIndex);
            var targetLine = layout.Lines[targetLineIndex];
            var localX = currentPos.X - targetLine.TextStartX;
            Log.Debug("[DocumentViewer] MoveCaretByLine localX={LocalX}", localX);
            var targetColumn = FindColumnFromX(targetLine, localX);
            Log.Debug("[DocumentViewer] MoveCaretByLine targetColumn={TargetColumn}", targetColumn);
            SetCaret(targetLine.StartOffset + targetColumn, extendSelection);
            Log.Debug("[DocumentViewer] MoveCaretByLine completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] MoveCaretByLine encountered an exception");
            throw;
        }
    }

    private void MoveCaretToLineBoundary(bool moveToLineStart, bool extendSelection)
    {
        Log.Debug("[DocumentViewer] MoveCaretToLineBoundary entered, moveToLineStart={MoveToLineStart}, extendSelection={ExtendSelection}", moveToLineStart, extendSelection);
        try
        {
            var textRect = GetTextRect();
            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            var lineIndex = FindLineIndexForOffset(layout, _caretIndex);
            Log.Debug("[DocumentViewer] MoveCaretToLineBoundary lineIndex={LineIndex}", lineIndex);
            if (lineIndex < 0)
            {
                Log.Warning("[DocumentViewer] MoveCaretToLineBoundary early exit, lineIndex={LineIndex} < 0", lineIndex);
                return;
            }

            var line = layout.Lines[lineIndex];
            var caretOffset = moveToLineStart ? line.StartOffset : line.StartOffset + line.Length;
            Log.Debug("[DocumentViewer] MoveCaretToLineBoundary caretOffset={CaretOffset}", caretOffset);
            SetCaret(caretOffset, extendSelection);
            Log.Debug("[DocumentViewer] MoveCaretToLineBoundary completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] MoveCaretToLineBoundary encountered an exception");
            throw;
        }
    }

    private void ExpandSelectionByPage(bool up)
    {
        Log.Debug("[DocumentViewer] ExpandSelectionByPage entered, up={Up}, _caretIndex={CaretIndex}", up, _caretIndex);
        try
        {
            var textRect = GetTextRect();
            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            if (!layout.TryGetCaretPosition(_caretIndex, out var currentPos))
            {
                Log.Warning("[DocumentViewer] ExpandSelectionByPage early exit, TryGetCaretPosition failed");
                return;
            }

            var pageDelta = textRect.Height / ZoomScale;
            Log.Debug("[DocumentViewer] ExpandSelectionByPage pageDelta={PageDelta}", pageDelta);
            var probe = new Vector2(currentPos.X, Math.Max(0f, currentPos.Y + (up ? -pageDelta : pageDelta)));
            Log.Debug("[DocumentViewer] ExpandSelectionByPage probe={Probe}", probe);
            SetCaret(layout.HitTestOffset(probe), extendSelection: true);
            Log.Debug("[DocumentViewer] ExpandSelectionByPage completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] ExpandSelectionByPage encountered an exception");
            throw;
        }
    }

    private int FindLineIndexForOffset(DocumentLayoutResult layout, int offset)
    {
        Log.Debug("[DocumentViewer] FindLineIndexForOffset entered, offset={Offset}, lineCount={LineCount}", offset, layout.Lines.Count);
        for (var i = 0; i < layout.Lines.Count; i++)
        {
            var line = layout.Lines[i];
            var start = line.StartOffset;
            var end = line.StartOffset + line.Length;
            Log.Debug("[DocumentViewer] FindLineIndexForOffset checking line {Index}, start={Start}, end={End}", i, start, end);
            if (offset >= start && offset <= end)
            {
                Log.Debug("[DocumentViewer] FindLineIndexForOffset returning index={Index}", i);
                return i;
            }
        }

        Log.Debug("[DocumentViewer] FindLineIndexForOffset no match, returning Lines.Count-1={Index}", layout.Lines.Count - 1);
        return layout.Lines.Count - 1;
    }

    private static int FindColumnFromX(DocumentLayoutLine line, float localX)
    {
        Log.Debug("[DocumentViewer] FindColumnFromX entered, localX={LocalX}, prefixWidths count={Count}", localX, line.PrefixWidths.Length);
        for (var i = 0; i < line.PrefixWidths.Length - 1; i++)
        {
            var left = line.PrefixWidths[i];
            var right = line.PrefixWidths[i + 1];
            var mid = left + ((right - left) * 0.5f);
            Log.Debug("[DocumentViewer] FindColumnFromX i={I}, left={Left}, right={Right}, mid={Mid}", i, left, right, mid);
            if (localX <= mid)
            {
                Log.Debug("[DocumentViewer] FindColumnFromX returning column={Column}", i);
                return i;
            }
        }

        Log.Debug("[DocumentViewer] FindColumnFromX returning line.Length={Length}", line.Length);
        return line.Length;
    }

    private void SetCaret(int index, bool extendSelection)
    {
        Log.Debug("[DocumentViewer] SetCaret entered, index={Index}, extendSelection={ExtendSelection}, current _caretIndex={CaretIndex}, _selectionAnchor={SelectionAnchor}", index, extendSelection, _caretIndex, _selectionAnchor);
        try
        {
            var textLength = GetText().Length;
            _caretIndex = Math.Clamp(index, 0, textLength);
            Log.Debug("[DocumentViewer] SetCaret clamped _caretIndex={CaretIndex}", _caretIndex);
            if (!extendSelection)
            {
                _selectionAnchor = _caretIndex;
                Log.Debug("[DocumentViewer] SetCaret reset _selectionAnchor={SelectionAnchor}", _selectionAnchor);
            }

            EnsureCaretVisible();
            Log.Debug("[DocumentViewer] SetCaret EnsureCaretVisible completed");
            _caretBlinkSeconds = 0f;
            _isCaretVisible = true;
            Log.Debug("[DocumentViewer] SetCaret reset blink state");
            RefreshPageMetrics();
            Log.Debug("[DocumentViewer] SetCaret RefreshPageMetrics completed");
            InvalidateVisual();
            Log.Debug("[DocumentViewer] SetCaret completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] SetCaret encountered an exception");
            throw;
        }
    }

    private void CollapseSelectionAtCaret()
    {
        Log.Debug("[DocumentViewer] CollapseSelectionAtCaret entered, _selectionAnchor={SelectionAnchor}, _caretIndex={CaretIndex}", _selectionAnchor, _caretIndex);
        _selectionAnchor = _caretIndex;
        Log.Debug("[DocumentViewer] CollapseSelectionAtCaret completed, _selectionAnchor={SelectionAnchor}", _selectionAnchor);
    }

    private void SelectWordAt(int offset)
    {
        Log.Debug("[DocumentViewer] SelectWordAt entered, offset={Offset}", offset);
        try
        {
            var (start, length) = DocumentViewerInteractionState.SelectWord(GetText(), offset);
            Log.Debug("[DocumentViewer] SelectWordAt word start={Start}, length={Length}", start, length);
            _selectionAnchor = start;
            _caretIndex = start + length;
            Log.Debug("[DocumentViewer] SelectWordAt _selectionAnchor={SelectionAnchor}, _caretIndex={CaretIndex}", _selectionAnchor, _caretIndex);
            EnsureCaretVisible();
            Log.Debug("[DocumentViewer] SelectWordAt completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] SelectWordAt encountered an exception");
            throw;
        }
    }

    private void SelectParagraphAt(int offset)
    {
        Log.Debug("[DocumentViewer] SelectParagraphAt entered, offset={Offset}", offset);
        try
        {
            var (start, length) = DocumentViewerInteractionState.SelectParagraph(GetText(), offset);
            Log.Debug("[DocumentViewer] SelectParagraphAt paragraph start={Start}, length={Length}", start, length);
            _selectionAnchor = start;
            _caretIndex = start + length;
            Log.Debug("[DocumentViewer] SelectParagraphAt _selectionAnchor={SelectionAnchor}, _caretIndex={CaretIndex}", _selectionAnchor, _caretIndex);
            EnsureCaretVisible();
            Log.Debug("[DocumentViewer] SelectParagraphAt completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] SelectParagraphAt encountered an exception");
            throw;
        }
    }

    private void EnsureCaretVisible()
    {
        Log.Debug("[DocumentViewer] EnsureCaretVisible entered, _caretIndex={CaretIndex}", _caretIndex);
        try
        {
            var textRect = GetTextRect();
            Log.Debug("[DocumentViewer] EnsureCaretVisible textRect={TextRect}", textRect);
            if (textRect.Width <= 0f || textRect.Height <= 0f)
            {
                Log.Warning("[DocumentViewer] EnsureCaretVisible early exit, textRect has zero area");
                return;
            }

            var layout = BuildOrGetLayout(textRect.Width / ZoomScale);
            Log.Debug("[DocumentViewer] EnsureCaretVisible layout built");
            if (!layout.TryGetCaretPosition(_caretIndex, out var caretPos))
            {
                Log.Warning("[DocumentViewer] EnsureCaretVisible early exit, TryGetCaretPosition failed");
                return;
            }

            Log.Debug("[DocumentViewer] EnsureCaretVisible caretPos={CaretPos}", caretPos);
            var caretX = caretPos.X * ZoomScale;
            var caretY = caretPos.Y * ZoomScale;
            var lineHeight = UiTextRenderer.GetLineHeight(this, FontSize) * ZoomScale;
            Log.Debug("[DocumentViewer] EnsureCaretVisible scaled caretX={CaretX}, caretY={CaretY}, lineHeight={LineHeight}", caretX, caretY, lineHeight);

            if (caretX < _horizontalOffset)
            {
                Log.Debug("[DocumentViewer] EnsureCaretVisible adjusting horizontal offset left, _horizontalOffset={OldOffset} -> {NewOffset}", _horizontalOffset, caretX);
                _horizontalOffset = caretX;
            }
            else if (caretX > _horizontalOffset + textRect.Width - 6f)
            {
                Log.Debug("[DocumentViewer] EnsureCaretVisible adjusting horizontal offset right");
                _horizontalOffset = caretX - textRect.Width + 6f;
            }

            if (caretY < _verticalOffset)
            {
                Log.Debug("[DocumentViewer] EnsureCaretVisible adjusting vertical offset up, _verticalOffset={OldOffset} -> {NewOffset}", _verticalOffset, caretY);
                _verticalOffset = caretY;
            }
            else if (caretY + lineHeight > _verticalOffset + textRect.Height)
            {
                Log.Debug("[DocumentViewer] EnsureCaretVisible adjusting vertical offset down");
                _verticalOffset = (caretY + lineHeight) - textRect.Height;
            }

            ClampOffsetsForCurrentLayout(layout, textRect);
            Log.Debug("[DocumentViewer] EnsureCaretVisible completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] EnsureCaretVisible encountered an exception");
            throw;
        }
    }

    private void ClampSelectionToTextLength()
    {
        Log.Debug("[DocumentViewer] ClampSelectionToTextLength entered, _caretIndex={CaretIndex}, _selectionAnchor={SelectionAnchor}", _caretIndex, _selectionAnchor);
        var length = GetText().Length;
        Log.Debug("[DocumentViewer] ClampSelectionToTextLength text length={Length}", length);
        _caretIndex = Math.Clamp(_caretIndex, 0, length);
        _selectionAnchor = Math.Clamp(_selectionAnchor, 0, length);
        Log.Debug("[DocumentViewer] ClampSelectionToTextLength completed, _caretIndex={CaretIndex}, _selectionAnchor={SelectionAnchor}", _caretIndex, _selectionAnchor);
    }

    private string GetText()
    {
        Log.Debug("[DocumentViewer] GetText entered");
        var result = DocumentEditing.GetText(Document);
        Log.Debug("[DocumentViewer] GetText returning text length={Length}", result.Length);
        return result;
    }

    private void DrawSelection(SpriteBatch spriteBatch, LayoutRect textRect, DocumentLayoutResult layout)
    {
        Log.Debug("[DocumentViewer] DrawSelection entered, SelectionLength={SelectionLength}", SelectionLength);
        if (SelectionLength <= 0)
        {
            Log.Debug("[DocumentViewer] DrawSelection early exit, SelectionLength={SelectionLength} <= 0", SelectionLength);
            return;
        }

        var rects = layout.BuildSelectionRects(SelectionStart, SelectionLength);
        Log.Debug("[DocumentViewer] DrawSelection built {Count} selection rects", rects.Count);
        for (var i = 0; i < rects.Count; i++)
        {
            var rect = rects[i];
            Log.Debug("[DocumentViewer] DrawSelection processing rect index={Index}", i);
            var scaled = new LayoutRect(
                textRect.X + (rect.X * ZoomScale) - _horizontalOffset,
                textRect.Y + (rect.Y * ZoomScale) - _verticalOffset,
                Math.Max(1f, rect.Width * ZoomScale),
                Math.Max(1f, rect.Height * ZoomScale));
            Log.Debug("[DocumentViewer] DrawSelection scaled rect={Scaled}", scaled);
            UiDrawing.DrawFilledRect(spriteBatch, scaled, SelectionBrush * Opacity);
        }

        Log.Debug("[DocumentViewer] DrawSelection completed");
    }

    private void DrawCaret(SpriteBatch spriteBatch, LayoutRect textRect, DocumentLayoutResult layout)
    {
        Log.Debug("[DocumentViewer] DrawCaret entered, _caretIndex={CaretIndex}", _caretIndex);
        if (!layout.TryGetCaretPosition(_caretIndex, out var caretPosition))
        {
            Log.Warning("[DocumentViewer] DrawCaret early exit, TryGetCaretPosition failed");
            return;
        }

        Log.Debug("[DocumentViewer] DrawCaret caretPosition={CaretPosition}", caretPosition);
        var x = textRect.X + (caretPosition.X * ZoomScale) - _horizontalOffset;
        var y = textRect.Y + (caretPosition.Y * ZoomScale) - _verticalOffset;
        var height = UiTextRenderer.GetLineHeight(this, FontSize) * ZoomScale;
        Log.Debug("[DocumentViewer] DrawCaret drawing at x={X}, y={Y}, height={Height}", x, y, height);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(x, y, 1f, Math.Max(1f, height)), CaretBrush * Opacity);
        Log.Debug("[DocumentViewer] DrawCaret completed");
    }

    private void DrawTableBorders(SpriteBatch spriteBatch, LayoutRect textRect, DocumentLayoutResult layout)
    {
        Log.Debug("[DocumentViewer] DrawTableBorders entered, cellCount={CellCount}", layout.TableCellBounds.Count);
        for (var i = 0; i < layout.TableCellBounds.Count; i++)
        {
            var cell = layout.TableCellBounds[i];
            Log.Debug("[DocumentViewer] DrawTableBorders processing cell index={Index}", i);
            var rect = new LayoutRect(
                textRect.X + (cell.X * ZoomScale) - _horizontalOffset,
                textRect.Y + (cell.Y * ZoomScale) - _verticalOffset,
                cell.Width * ZoomScale,
                cell.Height * ZoomScale);
            Log.Debug("[DocumentViewer] DrawTableBorders cell rect={Rect}", rect);
            UiDrawing.DrawRectStroke(spriteBatch, rect, 1f, BorderBrush * Opacity);
        }

        Log.Debug("[DocumentViewer] DrawTableBorders completed");
    }

    private void DrawPageSeparators(SpriteBatch spriteBatch, LayoutRect textRect)
    {
        Log.Debug("[DocumentViewer] DrawPageSeparators entered, _pageMap.PageCount={PageCount}", _pageMap.PageCount);
        if (_pageMap.PageCount <= 1)
        {
            Log.Debug("[DocumentViewer] DrawPageSeparators early exit, PageCount={PageCount} <= 1", _pageMap.PageCount);
            return;
        }

        Log.Debug("[DocumentViewer] DrawPageSeparators iterating pages, starting from page 1");
        for (var i = 1; i < _pageMap.Pages.Count; i++)
        {
            var page = _pageMap.Pages[i];
            Log.Debug("[DocumentViewer] DrawPageSeparators processing page index={Index}", i);
            var y = textRect.Y + (page.Top * ZoomScale) - _verticalOffset;
            Log.Debug("[DocumentViewer] DrawPageSeparators y={Y}", y);
            if (y < textRect.Y || y > textRect.Y + textRect.Height)
            {
                Log.Debug("[DocumentViewer] DrawPageSeparators skipping page index={Index}, y={Y} outside viewport", i, y);
                continue;
            }

            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(textRect.X, y, Math.Max(1f, textRect.Width), 1f),
                new Color(80, 80, 80) * Opacity);
        }

        Log.Debug("[DocumentViewer] DrawPageSeparators completed");
    }

    private void CaptureDirtyHint(DocumentLayoutResult current, LayoutRect textRect)
    {
        Log.Debug("[DocumentViewer] CaptureDirtyHint entered, _lastRenderedLayout={HasLastLayout}", _lastRenderedLayout != null);
        if (_lastRenderedLayout == null || _lastRenderedLayout.Lines.Count == 0 || current.Lines.Count == 0)
        {
            Log.Debug("[DocumentViewer] CaptureDirtyHint early exit, no previous layout or empty lines");
            return;
        }

        var dirty = false;
        var minX = float.MaxValue;
        var minY = float.MaxValue;
        var maxX = float.MinValue;
        var maxY = float.MinValue;
        Log.Debug("[DocumentViewer] CaptureDirtyHint initialized bounds trackers");
        var lineCount = Math.Max(_lastRenderedLayout.Lines.Count, current.Lines.Count);
        Log.Debug("[DocumentViewer] CaptureDirtyHint lineCount={LineCount}", lineCount);
        for (var i = 0; i < lineCount; i++)
        {
            var hasOld = i < _lastRenderedLayout.Lines.Count;
            var hasNew = i < current.Lines.Count;
            Log.Debug("[DocumentViewer] CaptureDirtyHint line {Index}, hasOld={HasOld}, hasNew={HasNew}", i, hasOld, hasNew);
            if (hasOld && hasNew)
            {
                var oldLine = _lastRenderedLayout.Lines[i];
                var newLine = current.Lines[i];
                if (string.Equals(oldLine.Text, newLine.Text, StringComparison.Ordinal) &&
                    oldLine.StartOffset == newLine.StartOffset &&
                    Math.Abs(oldLine.Bounds.Y - newLine.Bounds.Y) < 0.01f)
                {
                    Log.Debug("[DocumentViewer] CaptureDirtyHint line {Index} unchanged, skipping", i);
                    continue;
                }

                Log.Debug("[DocumentViewer] CaptureDirtyHint line {Index} changed, including old and new bounds", i);
                Include(oldLine.Bounds);
                Include(newLine.Bounds);
                continue;
            }

            if (hasOld)
            {
                Log.Debug("[DocumentViewer] CaptureDirtyHint line {Index} old only, including bounds", i);
                Include(_lastRenderedLayout.Lines[i].Bounds);
            }

            if (hasNew)
            {
                Log.Debug("[DocumentViewer] CaptureDirtyHint line {Index} new only, including bounds", i);
                Include(current.Lines[i].Bounds);
            }
        }

        if (!dirty)
        {
            Log.Debug("[DocumentViewer] CaptureDirtyHint no dirty lines, early exit");
            return;
        }

        Log.Debug("[DocumentViewer] CaptureDirtyHint dirty, minX={MinX}, minY={MinY}, maxX={MaxX}, maxY={MaxY}", minX, minY, maxX, maxY);
        var local = new LayoutRect(minX, minY, Math.Max(1f, maxX - minX), Math.Max(1f, maxY - minY));
        Log.Debug("[DocumentViewer] CaptureDirtyHint local rect={Local}", local);
        _pendingRenderDirtyBoundsHint = new LayoutRect(
            textRect.X + (local.X * ZoomScale) - _horizontalOffset,
            textRect.Y + (local.Y * ZoomScale) - _verticalOffset,
            local.Width * ZoomScale,
            local.Height * ZoomScale);
        Log.Debug("[DocumentViewer] CaptureDirtyHint _pendingRenderDirtyBoundsHint={Hint}", _pendingRenderDirtyBoundsHint);
        _hasPendingRenderDirtyBoundsHint = true;
        Log.Debug("[DocumentViewer] CaptureDirtyHint completed");

        void Include(LayoutRect rect)
        {
            dirty = true;
            minX = Math.Min(minX, rect.X);
            minY = Math.Min(minY, rect.Y);
            maxX = Math.Max(maxX, rect.X + rect.Width);
            maxY = Math.Max(maxY, rect.Y + rect.Height);
        }
    }

    private Color ResolveRunColor(DocumentLayoutStyle style)
    {
        Log.Debug("[DocumentViewer] ResolveRunColor entered, style.IsHyperlink={IsHyperlink}, ForegroundOverride={HasOverride}", style.IsHyperlink, style.ForegroundOverride.HasValue);
        if (style.ForegroundOverride.HasValue)
        {
            Log.Debug("[DocumentViewer] ResolveRunColor returning foreground override={Color}", style.ForegroundOverride.Value);
            return style.ForegroundOverride.Value;
        }

        if (style.IsHyperlink)
        {
            Log.Debug("[DocumentViewer] ResolveRunColor returning hyperlink color");
            return new Color(117, 181, 255);
        }

        Log.Debug("[DocumentViewer] ResolveRunColor returning foreground={Foreground}", Foreground);
        return Foreground;
    }

    private static UiTextStyleOverride ToStyleOverride(DocumentLayoutStyle style)
    {
        Log.Debug("[DocumentViewer] ToStyleOverride entered, IsBold={IsBold}, IsItalic={IsItalic}", style.IsBold, style.IsItalic);
        var value = UiTextStyleOverride.None;
        if (style.IsBold)
        {
            value |= UiTextStyleOverride.Bold;
        }

        if (style.IsItalic)
        {
            value |= UiTextStyleOverride.Italic;
        }

        Log.Debug("[DocumentViewer] ToStyleOverride returning={Value}", value);
        return value;
    }

    private void DrawRunString(SpriteBatch spriteBatch, string text, Vector2 position, Color color, DocumentLayoutStyle style)
    {
        Log.Debug("[DocumentViewer] DrawRunString entered, text={Text}, position={Position}, color={Color}", text, position, color);
        UiTextRenderer.DrawString(
            spriteBatch,
            UiTextRenderer.ResolveTypography(this, FontSize * ZoomScale, ToStyleOverride(style)),
            text,
            position,
            color,
            opaqueBackground: false);
        Log.Debug("[DocumentViewer] DrawRunString completed");
    }

    private LayoutRect GetTextRect()
    {
        Log.Debug("[DocumentViewer] GetTextRect entered, LayoutSlot={LayoutSlot}, BorderThickness={BorderThickness}, Padding={Padding}", LayoutSlot, BorderThickness, Padding);
        var result = new LayoutRect(
            LayoutSlot.X + BorderThickness + Padding.Left,
            LayoutSlot.Y + BorderThickness + Padding.Top,
            Math.Max(0f, LayoutSlot.Width - (BorderThickness * 2f) - Padding.Horizontal),
            Math.Max(0f, LayoutSlot.Height - (BorderThickness * 2f) - Padding.Vertical));
        Log.Debug("[DocumentViewer] GetTextRect returning={Result}", result);
        return result;
    }

    private LayoutRect GetTextRectForMeasure(Vector2 available)
    {
        Log.Debug("[DocumentViewer] GetTextRectForMeasure entered, available={Available}", available);
        var result = new LayoutRect(
            0f,
            0f,
            Math.Max(0f, available.X - (BorderThickness * 2f) - Padding.Horizontal),
            Math.Max(0f, available.Y - (BorderThickness * 2f) - Padding.Vertical));
        Log.Debug("[DocumentViewer] GetTextRectForMeasure returning={Result}", result);
        return result;
    }

    private bool TryActivateHyperlinkAtSelection()
    {
        Log.Debug("[DocumentViewer] TryActivateHyperlinkAtSelection entered, SelectionLength={SelectionLength}, _caretIndex={CaretIndex}", SelectionLength, _caretIndex);
        try
        {
            var offset = SelectionLength > 0 ? SelectionStart : _caretIndex;
            Log.Debug("[DocumentViewer] TryActivateHyperlinkAtSelection offset={Offset}", offset);
            var hyperlink = DocumentViewportController.ResolveHyperlinkAtOffset(Document, offset);
            Log.Debug("[DocumentViewer] TryActivateHyperlinkAtSelection resolved hyperlink={Hyperlink}", hyperlink != null);
            if (hyperlink == null)
            {
                Log.Warning("[DocumentViewer] TryActivateHyperlinkAtSelection no hyperlink at offset");
                return false;
            }

            var result = TryActivateHyperlink(hyperlink);
            Log.Debug("[DocumentViewer] TryActivateHyperlinkAtSelection returning={Result}", result);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] TryActivateHyperlinkAtSelection encountered an exception");
            throw;
        }
    }

    private bool TryActivateHyperlink(Hyperlink hyperlink)
    {
        Log.Debug("[DocumentViewer] TryActivateHyperlink entered, hyperlink={Hyperlink}, NavigateUri={NavigateUri}", hyperlink, hyperlink.NavigateUri);
        try
        {
            if (CommandSourceExecution.TryExecute(hyperlink, this))
            {
                Log.Debug("[DocumentViewer] TryActivateHyperlink command executed successfully");
                return true;
            }

            if (string.IsNullOrWhiteSpace(hyperlink.NavigateUri))
            {
                Log.Warning("[DocumentViewer] TryActivateHyperlink empty NavigateUri, returning false");
                return false;
            }

            Log.Information("[DocumentViewer] TryActivateHyperlink raising HyperlinkNavigateEvent for uri={Uri}", hyperlink.NavigateUri);
            RaiseRoutedEventInternal(HyperlinkNavigateEvent, new HyperlinkNavigateRoutedEventArgs(HyperlinkNavigateEvent, hyperlink.NavigateUri));
            Log.Debug("[DocumentViewer] TryActivateHyperlink completed, returning true");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] TryActivateHyperlink encountered an exception");
            throw;
        }
    }

    private void SetHoveredHyperlink(Hyperlink? hyperlink)
    {
        Log.Debug("[DocumentViewer] SetHoveredHyperlink entered, hyperlink={Hyperlink}, current _hoveredHyperlink={CurrentHyperlink}", hyperlink != null, _hoveredHyperlink != null);
        if (ReferenceEquals(_hoveredHyperlink, hyperlink))
        {
            Log.Debug("[DocumentViewer] SetHoveredHyperlink early exit, same hyperlink");
            return;
        }

        if (_hoveredHyperlink != null)
        {
            Log.Debug("[DocumentViewer] SetHoveredHyperlink clearing old hyperlink IsMouseOver");
            _hoveredHyperlink.IsMouseOver = false;
        }

        _hoveredHyperlink = hyperlink;
        Log.Debug("[DocumentViewer] SetHoveredHyperlink updated _hoveredHyperlink");
        if (_hoveredHyperlink != null)
        {
            Log.Debug("[DocumentViewer] SetHoveredHyperlink setting new hyperlink IsMouseOver=true");
            _hoveredHyperlink.IsMouseOver = true;
        }

        _layoutCache.Invalidate();
        Log.Debug("[DocumentViewer] SetHoveredHyperlink invalidated layout cache");
        InvalidateVisual();
        Log.Debug("[DocumentViewer] SetHoveredHyperlink completed");
    }

    private void ApplyHyperlinkImplicitStyles()
    {
        Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles entered");
        try
        {
            var currentHyperlinks = new HashSet<Hyperlink>();
            Style? implicitStyle = null;
            if (TryFindResource(typeof(Hyperlink), out var resource) && resource is Style hyperlinkStyle)
            {
                implicitStyle = hyperlinkStyle;
                Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles found implicit style");
            }
            else
            {
                Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles no implicit style found");
            }

            foreach (var hyperlink in DocumentViewportController.EnumerateHyperlinks(Document))
            {
                Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles processing hyperlink={Hyperlink}", hyperlink);
                currentHyperlinks.Add(hyperlink);
                ApplyHyperlinkImplicitStyle(hyperlink, implicitStyle);
            }

            var staleHyperlinks = new List<Hyperlink>();
            Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles checking for stale hyperlinks, tracked count={Count}", _appliedImplicitHyperlinkStyles.Count);
            foreach (var pair in _appliedImplicitHyperlinkStyles)
            {
                if (!currentHyperlinks.Contains(pair.Key))
                {
                    Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles found stale hyperlink={Hyperlink}", pair.Key);
                    staleHyperlinks.Add(pair.Key);
                }
            }

            Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles removing {Count} stale hyperlinks", staleHyperlinks.Count);
            for (var i = 0; i < staleHyperlinks.Count; i++)
            {
                RemoveTrackedHyperlinkImplicitStyle(staleHyperlinks[i]);
            }

            if (_hoveredHyperlink != null && !currentHyperlinks.Contains(_hoveredHyperlink))
            {
                Log.Warning("[DocumentViewer] ApplyHyperlinkImplicitStyles clearing _hoveredHyperlink, no longer in document");
                _hoveredHyperlink = null;
            }

            Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyles completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] ApplyHyperlinkImplicitStyles encountered an exception");
            throw;
        }
    }

    private void ApplyHyperlinkImplicitStyle(Hyperlink hyperlink, Style? implicitStyle)
    {
        Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyle entered, hyperlink={Hyperlink}, implicitStyle={HasStyle}", hyperlink, implicitStyle != null);
        try
        {
            if (implicitStyle == null)
            {
                Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyle early exit, no implicit style");
                RemoveTrackedHyperlinkImplicitStyle(hyperlink);
                return;
            }

            if (_appliedImplicitHyperlinkStyles.TryGetValue(hyperlink, out var trackedStyle))
            {
                Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyle hyperlink is tracked, trackedStyle={TrackedStyle}", trackedStyle != null);
                if (hyperlink.GetValueSource(TextElement.StyleProperty) == DependencyPropertyValueSource.Local &&
                    !ReferenceEquals(hyperlink.Style, trackedStyle))
                {
                    Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyle local style differs from tracked, removing from tracking");
                    _appliedImplicitHyperlinkStyles.Remove(hyperlink);
                    return;
                }
            }
            else if (hyperlink.GetValueSource(TextElement.StyleProperty) == DependencyPropertyValueSource.Local)
            {
                Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyle hyperlink has local style, not applying implicit style");
                return;
            }

            if (!ReferenceEquals(hyperlink.Style, implicitStyle))
            {
                Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyle applying implicit style");
                hyperlink.Style = implicitStyle;
            }

            _appliedImplicitHyperlinkStyles[hyperlink] = implicitStyle;
            Log.Debug("[DocumentViewer] ApplyHyperlinkImplicitStyle completed, hyperlink tracked");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentViewer] ApplyHyperlinkImplicitStyle encountered an exception");
            throw;
        }
    }

    private void RemoveTrackedHyperlinkImplicitStyle(Hyperlink hyperlink)
    {
        Log.Debug("[DocumentViewer] RemoveTrackedHyperlinkImplicitStyle entered, hyperlink={Hyperlink}", hyperlink);
        if (_appliedImplicitHyperlinkStyles.TryGetValue(hyperlink, out var trackedStyle))
        {
            Log.Debug("[DocumentViewer] RemoveTrackedHyperlinkImplicitStyle found tracked style");
            if (hyperlink.GetValueSource(TextElement.StyleProperty) == DependencyPropertyValueSource.Local &&
                ReferenceEquals(hyperlink.Style, trackedStyle))
            {
                Log.Debug("[DocumentViewer] RemoveTrackedHyperlinkImplicitStyle clearing local style");
                hyperlink.ClearValue(TextElement.StyleProperty);
            }

            _appliedImplicitHyperlinkStyles.Remove(hyperlink);
            Log.Debug("[DocumentViewer] RemoveTrackedHyperlinkImplicitStyle removed from tracking");
        }
        else
        {
            Log.Debug("[DocumentViewer] RemoveTrackedHyperlinkImplicitStyle hyperlink not tracked");
        }
    }

    private static bool TryConvertToInt(object? value, out int pageNumber)
    {
        Log.Debug("[DocumentViewer] TryConvertToInt entered, value={Value}", value);
        switch (value)
        {
            case int i:
                pageNumber = i;
                Log.Debug("[DocumentViewer] TryConvertToInt parsed as int, pageNumber={PageNumber}", pageNumber);
                return true;
            case string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed):
                pageNumber = parsed;
                Log.Debug("[DocumentViewer] TryConvertToInt parsed as string, pageNumber={PageNumber}", pageNumber);
                return true;
            default:
                pageNumber = 0;
                Log.Debug("[DocumentViewer] TryConvertToInt failed, returning false");
                return false;
        }
    }

    private void SetIfChanged(DependencyProperty property, float current, float value)
    {
        Log.Debug("[DocumentViewer] SetIfChanged entered, property={Property}, current={Current}, value={Value}", property.Name, current, value);
        if (Math.Abs(current - value) <= 0.01f)
        {
            Log.Debug("[DocumentViewer] SetIfChanged early exit, change <= 0.01");
            return;
        }

        Log.Debug("[DocumentViewer] SetIfChanged setting property {Property} to {Value}", property.Name, value);
        SetValue(property, value);
    }

    private void RecordUpdateCallFromUiRoot()
    {
        Log.Debug("[DocumentViewer] RecordUpdateCallFromUiRoot entered");
    }
}
