using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class Shape : FrameworkElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Shape>();

    private static int _renderCacheHitCount;
    private static int _renderCacheMissCount;

    private Geometry? _cachedGeometry;
    private IReadOnlyList<GeometryFigure> _cachedTransformedFigures = Array.Empty<GeometryFigure>();
    private int _cachedRenderVersion = -1;
    private int _cachedLayoutVersion = -1;
    private LayoutRect _cachedLayoutSlot;
    private Stretch _cachedStretch;

    static Shape()
    {
        Log.Debug("[Shape] Static constructor initializing Shape metadata");
        var baseMetadata = UIElement.VisibilityProperty.GetMetadata(typeof(UIElement));
        UIElement.VisibilityProperty.OverrideMetadata(
            typeof(Shape),
            new FrameworkPropertyMetadata(
                baseMetadata.DefaultValue,
                baseMetadata.Options & ~FrameworkPropertyMetadataOptions.VisibilityAffectsMeasure,
                baseMetadata.PropertyChangedCallback,
                baseMetadata.CoerceValueCallback));
        Log.Debug("[Shape] Static constructor completed, VisibilityAffectsMeasure disabled");
    }

    public static readonly DependencyProperty FillProperty =
        DependencyProperty.Register(
            nameof(Fill),
            typeof(Color),
            typeof(Shape),
            new FrameworkPropertyMetadata(new Color(0, 0, 0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty =
        DependencyProperty.Register(
            nameof(Stroke),
            typeof(Color),
            typeof(Shape),
            new FrameworkPropertyMetadata(new Color(0, 0, 0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(
            nameof(StrokeThickness),
            typeof(float),
            typeof(Shape),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float f && f >= 0f ? f : 0f));

    public static readonly DependencyProperty StretchProperty =
        DependencyProperty.Register(
            nameof(Stretch),
            typeof(Stretch),
            typeof(Shape),
            new FrameworkPropertyMetadata(
                Stretch.Fill,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public Color Fill
    {
        get => GetValue<Color>(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public Color Stroke
    {
        get => GetValue<Color>(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public float StrokeThickness
    {
        get => GetValue<float>(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public Stretch Stretch
    {
        get => GetValue<Stretch>(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    protected abstract Geometry? DefiningGeometry { get; }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Shape] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var geometry = DefiningGeometry;
        if (geometry == null)
        {
            Log.Debug("[Shape] MeasureOverride early return: DefiningGeometry is null, returning Vector2.Zero");
            return Vector2.Zero;
        }

        var bounds = GetBounds(geometry.GetFlattenedFigures());
        Log.Debug("[Shape] MeasureOverride bounds={Bounds}", bounds);
        if (bounds.Width <= 0f && bounds.Height <= 0f)
        {
            var result = new Vector2(StrokeThickness, StrokeThickness);
            Log.Debug("[Shape] MeasureOverride bounds non-positive, returning stroke thickness size={Result}", result);
            return result;
        }

        var finalResult = new Vector2(
            bounds.Width + StrokeThickness,
            bounds.Height + StrokeThickness);
        Log.Debug("[Shape] MeasureOverride completed with size={Result}", finalResult);
        return finalResult;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Shape] OnRender called");
        base.OnRender(spriteBatch);
        RenderGeometry(spriteBatch, DefiningGeometry);
        Log.Debug("[Shape] OnRender completed");
    }

    protected void RenderGeometry(SpriteBatch spriteBatch, Geometry? geometry)
    {
        Log.Debug("[Shape] RenderGeometry called with geometry={Geometry}", geometry);
        if (geometry == null)
        {
            Log.Debug("[Shape] RenderGeometry early return: geometry is null");
            return;
        }

        var transformed = ResolveTransformedFigures(geometry);
        Log.Debug("[Shape] RenderGeometry transformed figure count={FigureCount}", transformed.Count);
        if (transformed.Count == 0)
        {
            Log.Debug("[Shape] RenderGeometry early return: no transformed figures");
            return;
        }

        foreach (var figure in transformed)
        {
            Log.Debug("[Shape] RenderGeometry processing figure: IsClosed={IsClosed}, PointCount={PointCount}, FillA={FillA}", figure.IsClosed, figure.Points.Count, Fill.A);
            if (figure.IsClosed && Fill.A > 0 && figure.Points.Count >= 3)
            {
                Log.Debug("[Shape] RenderGeometry drawing filled polygon with {PointCount} points", figure.Points.Count);
                UiDrawing.DrawFilledPolygon(spriteBatch, figure.Points, Fill, Opacity);
            }

            if (Stroke.A > 0 && StrokeThickness > 0f && figure.Points.Count >= 2)
            {
                Log.Debug("[Shape] RenderGeometry drawing polyline with {PointCount} points, strokeThickness={StrokeThickness}", figure.Points.Count, StrokeThickness);
                UiDrawing.DrawPolyline(spriteBatch, figure.Points, figure.IsClosed, StrokeThickness, Stroke, Opacity);
            }
        }

        Log.Debug("[Shape] RenderGeometry completed");
    }

    internal static int GetRenderCacheHitCountForTests()
    {
        Log.Debug("[Shape] GetRenderCacheHitCountForTests returning={Count}", _renderCacheHitCount);
        return _renderCacheHitCount;
    }

    internal static int GetRenderCacheMissCountForTests()
    {
        Log.Debug("[Shape] GetRenderCacheMissCountForTests returning={Count}", _renderCacheMissCount);
        return _renderCacheMissCount;
    }

    internal static void ResetRenderCacheMetricsForTests()
    {
        Log.Information("[Shape] ResetRenderCacheMetricsForTests resetting cache metrics");
        _renderCacheHitCount = 0;
        _renderCacheMissCount = 0;
        Log.Information("[Shape] ResetRenderCacheMetricsForTests completed: hitCount=0, missCount=0");
    }

    internal void PrimeRenderCacheForTests()
    {
        Log.Debug("[Shape] PrimeRenderCacheForTests called");
        var geometry = DefiningGeometry;
        if (geometry == null)
        {
            Log.Debug("[Shape] PrimeRenderCacheForTests early return: DefiningGeometry is null");
            return;
        }

        _ = ResolveTransformedFigures(geometry);
        Log.Debug("[Shape] PrimeRenderCacheForTests completed");
    }

    private IReadOnlyList<GeometryFigure> ResolveTransformedFigures(Geometry geometry)
    {
        Log.Debug("[Shape] ResolveTransformedFigures called with geometry={Geometry}", geometry);
        if (_cachedRenderVersion == RenderVersionStamp &&
            _cachedLayoutVersion == LayoutVersionStamp &&
            ReferenceEquals(_cachedGeometry, geometry) &&
            _cachedStretch == Stretch &&
            AreRectsEqual(_cachedLayoutSlot, LayoutSlot))
        {
            _renderCacheHitCount++;
            Log.Debug("[Shape] ResolveTransformedFigures cache HIT, hitCount={HitCount}, returning cached figures count={Count}", _renderCacheHitCount, _cachedTransformedFigures.Count);
            return _cachedTransformedFigures;
        }

        _renderCacheMissCount++;
        Log.Debug("[Shape] ResolveTransformedFigures cache MISS, missCount={MissCount}", _renderCacheMissCount);
        var figures = geometry.GetFlattenedFigures();
        Log.Debug("[Shape] ResolveTransformedFigures got {Count} flattened figures", figures.Count);
        _cachedGeometry = geometry;
        _cachedLayoutSlot = LayoutSlot;
        _cachedStretch = Stretch;
        _cachedRenderVersion = RenderVersionStamp;
        _cachedLayoutVersion = LayoutVersionStamp;
        _cachedTransformedFigures = figures.Count == 0
            ? Array.Empty<GeometryFigure>()
            : TransformFiguresToLayout(figures, LayoutSlot, Stretch);
        Log.Debug("[Shape] ResolveTransformedFigures completed with {Count} transformed figures", _cachedTransformedFigures.Count);
        return _cachedTransformedFigures;
    }

    private static IReadOnlyList<GeometryFigure> TransformFiguresToLayout(
        IReadOnlyList<GeometryFigure> figures,
        LayoutRect slot,
        Stretch stretch)
    {
        Log.Debug("[Shape] TransformFiguresToLayout called with figureCount={FigureCount}, slot={Slot}, stretch={Stretch}", figures.Count, slot, stretch);
        var bounds = GetBounds(figures);
        Log.Debug("[Shape] TransformFiguresToLayout bounds={Bounds}", bounds);
        if (bounds.Width <= 0f || bounds.Height <= 0f)
        {
            Log.Debug("[Shape] TransformFiguresToLayout early return: bounds non-positive, returning original figures");
            return figures;
        }

        var scaleX = 1f;
        var scaleY = 1f;
        if (stretch != Stretch.None)
        {
            scaleX = slot.Width / bounds.Width;
            scaleY = slot.Height / bounds.Height;
            Log.Debug("[Shape] TransformFiguresToLayout base scale: scaleX={ScaleX}, scaleY={ScaleY}", scaleX, scaleY);

            if (stretch == Stretch.Uniform)
            {
                var uniform = MathF.Min(scaleX, scaleY);
                scaleX = uniform;
                scaleY = uniform;
                Log.Debug("[Shape] TransformFiguresToLayout Stretch.Uniform, uniformScale={Uniform}", uniform);
            }
            else if (stretch == Stretch.UniformToFill)
            {
                var uniform = MathF.Max(scaleX, scaleY);
                scaleX = uniform;
                scaleY = uniform;
                Log.Debug("[Shape] TransformFiguresToLayout Stretch.UniformToFill, uniformScale={Uniform}", uniform);
            }
        }

        var transformed = new List<GeometryFigure>(figures.Count);
        var scaledWidth = bounds.Width * scaleX;
        var scaledHeight = bounds.Height * scaleY;
        var offsetX = slot.X + ((slot.Width - scaledWidth) / 2f);
        var offsetY = slot.Y + ((slot.Height - scaledHeight) / 2f);
        Log.Debug("[Shape] TransformFiguresToLayout transformed dimensions: scaledWidth={ScaledWidth}, scaledHeight={ScaledHeight}, offsetX={OffsetX}, offsetY={OffsetY}", scaledWidth, scaledHeight, offsetX, offsetY);

        foreach (var figure in figures)
        {
            var points = new Vector2[figure.Points.Count];
            for (var i = 0; i < figure.Points.Count; i++)
            {
                var point = figure.Points[i];
                var normalizedX = point.X - bounds.X;
                var normalizedY = point.Y - bounds.Y;
                points[i] = new Vector2(
                    offsetX + (normalizedX * scaleX),
                    offsetY + (normalizedY * scaleY));
            }

            transformed.Add(new GeometryFigure(points, figure.IsClosed));
        }

        Log.Debug("[Shape] TransformFiguresToLayout completed with {Count} transformed figures", transformed.Count);
        return transformed;
    }

    private static LayoutRect GetBounds(IReadOnlyList<GeometryFigure> figures)
    {
        Log.Debug("[Shape] GetBounds called with {FigureCount} figures", figures.Count);
        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;
        foreach (var figure in figures)
        {
            foreach (var point in figure.Points)
            {
                minX = MathF.Min(minX, point.X);
                minY = MathF.Min(minY, point.Y);
                maxX = MathF.Max(maxX, point.X);
                maxY = MathF.Max(maxY, point.Y);
            }
        }

        if (float.IsPositiveInfinity(minX))
        {
            Log.Debug("[Shape] GetBounds returning empty rect (no points), returning LayoutRect(0,0,0,0)");
            return new LayoutRect(0f, 0f, 0f, 0f);
        }

        var result = new LayoutRect(minX, minY, maxX - minX, maxY - minY);
        Log.Debug("[Shape] GetBounds completed with result={Result}", result);
        return result;
    }

    private static bool AreRectsEqual(LayoutRect left, LayoutRect right)
    {
        const float epsilon = 0.0001f;
        var result = MathF.Abs(left.X - right.X) <= epsilon &&
               MathF.Abs(left.Y - right.Y) <= epsilon &&
               MathF.Abs(left.Width - right.Width) <= epsilon &&
               MathF.Abs(left.Height - right.Height) <= epsilon;
        Log.Debug("[Shape] AreRectsEqual left={Left}, right={Right}, result={Result}", left, right, result);
        return result;
    }
}

public class RectangleShape : Shape
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RectangleShape>();

    public static readonly DependencyProperty RadiusXProperty =
        DependencyProperty.Register(
            nameof(RadiusX),
            typeof(float),
            typeof(RectangleShape),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RadiusYProperty =
        DependencyProperty.Register(
            nameof(RadiusY),
            typeof(float),
            typeof(RectangleShape),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override Geometry? DefiningGeometry => null;

    public float RadiusX
    {
        get => GetValue<float>(RadiusXProperty);
        set => SetValue(RadiusXProperty, value);
    }

    public float RadiusY
    {
        get => GetValue<float>(RadiusYProperty);
        set => SetValue(RadiusYProperty, value);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[RectangleShape] MeasureOverride called with availableSize={AvailableSize}, returning zero vector", availableSize);
        return new Vector2(0f, 0f);
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[RectangleShape] OnRender called");
        var slot = LayoutSlot;
        Log.Debug("[RectangleShape] OnRender LayoutSlot={Slot}, Fill={Fill}, Stroke={Stroke}, StrokeThickness={StrokeThickness}", slot, Fill, Stroke, StrokeThickness);
        if (Fill.A > 0)
        {
            Log.Debug("[RectangleShape] OnRender drawing filled rect");
            UiDrawing.DrawFilledRect(spriteBatch, slot, Fill, Opacity);
        }

        if (Stroke.A > 0 && StrokeThickness > 0f)
        {
            Log.Debug("[RectangleShape] OnRender drawing rect stroke");
            UiDrawing.DrawRectStroke(spriteBatch, slot, StrokeThickness, Stroke, Opacity);
        }

        Log.Debug("[RectangleShape] OnRender completed");
    }
}

public class EllipseShape : Shape
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<EllipseShape>();

    private Vector2[] _cachedPoints = Array.Empty<Vector2>();
    private LayoutRect _cachedPointSlot;
    private int _cachedPointRenderVersion = -1;
    private int _cachedPointLayoutVersion = -1;

    protected override Geometry? DefiningGeometry => null;

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[EllipseShape] OnRender called");
        var slot = LayoutSlot;
        var center = new Vector2(slot.X + (slot.Width / 2f), slot.Y + (slot.Height / 2f));
        var rx = MathF.Max(0f, slot.Width / 2f);
        var ry = MathF.Max(0f, slot.Height / 2f);
        Log.Debug("[EllipseShape] OnRender computed: center={Center}, radiusX={RadiusX}, radiusY={RadiusY}", center, rx, ry);
        if (rx <= 0f || ry <= 0f)
        {
            Log.Debug("[EllipseShape] OnRender early return: radius is zero (rx={Rx}, ry={Ry})", rx, ry);
            return;
        }

        var points = ResolveEllipsePoints(center, rx, ry, slot);
        Log.Debug("[EllipseShape] OnRender resolved {PointCount} ellipse points", points.Count);

        if (Fill.A > 0)
        {
            Log.Debug("[EllipseShape] OnRender drawing filled polygon");
            UiDrawing.DrawFilledPolygon(spriteBatch, points, Fill, Opacity);
        }

        if (Stroke.A > 0 && StrokeThickness > 0f)
        {
            Log.Debug("[EllipseShape] OnRender drawing polyline stroke");
            UiDrawing.DrawPolyline(spriteBatch, points, closed: true, StrokeThickness, Stroke, Opacity);
        }

        Log.Debug("[EllipseShape] OnRender completed");
    }

    private IReadOnlyList<Vector2> ResolveEllipsePoints(Vector2 center, float radiusX, float radiusY, LayoutRect slot)
    {
        Log.Debug("[EllipseShape] ResolveEllipsePoints called with center={Center}, radiusX={RadiusX}, radiusY={RadiusY}, slot={Slot}", center, radiusX, radiusY, slot);
        if (_cachedPointRenderVersion == RenderVersionStamp &&
            _cachedPointLayoutVersion == LayoutVersionStamp &&
            AreClose(_cachedPointSlot.X, slot.X) &&
            AreClose(_cachedPointSlot.Y, slot.Y) &&
            AreClose(_cachedPointSlot.Width, slot.Width) &&
            AreClose(_cachedPointSlot.Height, slot.Height))
        {
            Log.Debug("[EllipseShape] ResolveEllipsePoints cache HIT, returning {Count} cached points", _cachedPoints.Length);
            return _cachedPoints;
        }

        Log.Debug("[EllipseShape] ResolveEllipsePoints cache MISS");
        const int segments = 48;
        Log.Debug("[EllipseShape] ResolveEllipsePoints using {Segments} segments", segments);
        if (_cachedPoints.Length != segments)
        {
            Log.Debug("[EllipseShape] ResolveEllipsePoints allocating new points array for {Segments} segments", segments);
            _cachedPoints = new Vector2[segments];
        }

        for (var i = 0; i < segments; i++)
        {
            var angle = (MathF.PI * 2f * i) / segments;
            _cachedPoints[i] = new Vector2(
                center.X + (MathF.Cos(angle) * radiusX),
                center.Y + (MathF.Sin(angle) * radiusY));
            if (i == 0 || i == segments - 1)
            {
                Log.Debug("[EllipseShape] ResolveEllipsePoints computed point[{Index}]={Point}", i, _cachedPoints[i]);
            }
        }

        _cachedPointSlot = slot;
        _cachedPointRenderVersion = RenderVersionStamp;
        _cachedPointLayoutVersion = LayoutVersionStamp;
        Log.Debug("[EllipseShape] ResolveEllipsePoints cache updated, renderVersion={RenderVersion}, layoutVersion={LayoutVersion}", _cachedPointRenderVersion, _cachedPointLayoutVersion);
        return _cachedPoints;
    }

    private static bool AreClose(float left, float right)
    {
        var result = MathF.Abs(left - right) <= 0.01f;
        Log.Debug("[EllipseShape] AreClose left={Left}, right={Right}, result={Result}", left, right, result);
        return result;
    }
}

public class LineShape : Shape
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LineShape>();

    public static readonly DependencyProperty X1Property =
        DependencyProperty.Register(nameof(X1), typeof(float), typeof(LineShape), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty Y1Property =
        DependencyProperty.Register(nameof(Y1), typeof(float), typeof(LineShape), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty X2Property =
        DependencyProperty.Register(nameof(X2), typeof(float), typeof(LineShape), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty Y2Property =
        DependencyProperty.Register(nameof(Y2), typeof(float), typeof(LineShape), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override Geometry? DefiningGeometry => null;

    public float X1
    {
        get => GetValue<float>(X1Property);
        set => SetValue(X1Property, value);
    }

    public float Y1
    {
        get => GetValue<float>(Y1Property);
        set => SetValue(Y1Property, value);
    }

    public float X2
    {
        get => GetValue<float>(X2Property);
        set => SetValue(X2Property, value);
    }

    public float Y2
    {
        get => GetValue<float>(Y2Property);
        set => SetValue(Y2Property, value);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var result = new Vector2(MathF.Abs(X2 - X1), MathF.Abs(Y2 - Y1));
        Log.Debug("[LineShape] MeasureOverride called with availableSize={AvailableSize}, X1={X1}, Y1={Y1}, X2={X2}, Y2={Y2}, returning={Result}", availableSize, X1, Y1, X2, Y2, result);
        return result;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[LineShape] OnRender called with Stroke={Stroke}, StrokeThickness={StrokeThickness}", Stroke, StrokeThickness);
        if (Stroke.A == 0 || StrokeThickness <= 0f)
        {
            Log.Debug("[LineShape] OnRender early return: Stroke.A={StrokeA} or StrokeThickness={StrokeThickness} is zero", Stroke.A, StrokeThickness);
            return;
        }

        var slot = LayoutSlot;
        var minX = MathF.Min(X1, X2);
        var minY = MathF.Min(Y1, Y2);
        var width = MathF.Max(0.001f, MathF.Abs(X2 - X1));
        var height = MathF.Max(0.001f, MathF.Abs(Y2 - Y1));
        var start = new Vector2(
            slot.X + (((X1 - minX) / width) * slot.Width),
            slot.Y + (((Y1 - minY) / height) * slot.Height));
        var end = new Vector2(
            slot.X + (((X2 - minX) / width) * slot.Width),
            slot.Y + (((Y2 - minY) / height) * slot.Height));
        Log.Debug("[LineShape] OnRender drawing line from {Start} to {End}", start, end);
        UiDrawing.DrawLine(spriteBatch, start, end, StrokeThickness, Stroke, Opacity);
        Log.Debug("[LineShape] OnRender completed");
    }
}

public class PolylineShape : Shape
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PolylineShape>();

    public static readonly DependencyProperty PointsProperty =
        DependencyProperty.Register(
            nameof(Points),
            typeof(string),
            typeof(PolylineShape),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly PathGeometry _geometry = new();

    protected override Geometry? DefiningGeometry
    {
        get
        {
            Log.Debug("[PolylineShape] DefiningGeometry getter called with Points=\"{Points}\"", Points);
            var points = GeometryParsers.ParsePointList(Points);
            Log.Debug("[PolylineShape] DefiningGeometry parsed {PointCount} points", points.Count);
            _geometry.Figures.Clear();
            Log.Debug("[PolylineShape] DefiningGeometry cleared geometry figures");
            if (points.Count >= 2)
            {
                _geometry.Figures.Add(new GeometryFigure(points.ToArray(), isClosed: false));
                Log.Debug("[PolylineShape] DefiningGeometry added open figure with {PointCount} points", points.Count);
            }
            else
            {
                Log.Debug("[PolylineShape] DefiningGeometry not adding figure: point count {Count} < 2", points.Count);
            }

            return _geometry;
        }
    }

    public string Points
    {
        get => GetValue<string>(PointsProperty) ?? string.Empty;
        set => SetValue(PointsProperty, value);
    }
}

public class PolygonShape : Shape
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PolygonShape>();

    public static readonly DependencyProperty PointsProperty =
        DependencyProperty.Register(
            nameof(Points),
            typeof(string),
            typeof(PolygonShape),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly PathGeometry _geometry = new();

    protected override Geometry? DefiningGeometry
    {
        get
        {
            Log.Debug("[PolygonShape] DefiningGeometry getter called with Points=\"{Points}\"", Points);
            var points = GeometryParsers.ParsePointList(Points);
            Log.Debug("[PolygonShape] DefiningGeometry parsed {PointCount} points", points.Count);
            _geometry.Figures.Clear();
            Log.Debug("[PolygonShape] DefiningGeometry cleared geometry figures");
            if (points.Count >= 3)
            {
                _geometry.Figures.Add(new GeometryFigure(points.ToArray(), isClosed: true));
                Log.Debug("[PolygonShape] DefiningGeometry added closed figure with {PointCount} points", points.Count);
            }
            else
            {
                Log.Debug("[PolygonShape] DefiningGeometry not adding figure: point count {Count} < 3", points.Count);
            }

            return _geometry;
        }
    }

    public string Points
    {
        get => GetValue<string>(PointsProperty) ?? string.Empty;
        set => SetValue(PointsProperty, value);
    }
}

public class PathShape : Shape
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PathShape>();

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(
            nameof(Data),
            typeof(Geometry),
            typeof(PathShape),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    protected override Geometry? DefiningGeometry => Data;

    public Geometry? Data
    {
        get => GetValue<Geometry>(DataProperty);
        set => SetValue(DataProperty, value);
    }
}
