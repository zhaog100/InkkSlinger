using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public enum FillRule
{
    EvenOdd,
    Nonzero
}

public enum GeometryCombineMode
{
    Union,
    Intersect,
    Exclude,
    Xor
}

public sealed class GeometryFigure
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GeometryFigure>();

    public GeometryFigure(IReadOnlyList<Vector2> points, bool isClosed)
    {
        Log.Debug("[GeometryFigure] Constructor entry: points.Count={PointsCount}, isClosed={IsClosed}", points?.Count ?? 0, isClosed);
        Points = points;
        IsClosed = isClosed;
        Log.Debug("[GeometryFigure] Constructor exit");
    }

    public IReadOnlyList<Vector2> Points { get; }

    public bool IsClosed { get; }
}

public abstract class Geometry : Freezable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Geometry>();

    private Transform? _transform;

    public new Geometry Clone()
    {
        Log.Debug("[Geometry] Clone entry");
        var result = (Geometry)base.Clone();
        Log.Information("[Geometry] Clone exit: result={Result}", result != null);
        return result;
    }

    public new Geometry CloneCurrentValue()
    {
        Log.Debug("[Geometry] CloneCurrentValue entry");
        var result = (Geometry)base.CloneCurrentValue();
        Log.Information("[Geometry] CloneCurrentValue exit: result={Result}", result != null);
        return result;
    }

    public Transform? Transform
    {
        get => _transform;
        set
        {
            Log.Debug("[Geometry] Transform set: value={Value}", value != null);
            WritePreamble();
            if (ReferenceEquals(_transform, value))
            {
                Log.Debug("[Geometry] Transform set early return: same reference");
                return;
            }

            _transform = value;
            WritePostscript();
            Log.Debug("[Geometry] Transform set complete");
        }
    }

    public IReadOnlyList<GeometryFigure> GetFlattenedFigures(float tolerance = 1f)
    {
        Log.Debug("[Geometry] GetFlattenedFigures entry: tolerance={Tolerance}", tolerance);
        var figures = new List<GeometryFigure>();
        CollectFigures(figures, MathF.Max(0.1f, tolerance));
        if (Transform == null)
        {
            Log.Debug("[Geometry] GetFlattenedFigures early return: no transform, figures.Count={FiguresCount}", figures.Count);
            return figures;
        }

        var matrix = Transform.ToMatrix();
        var transformed = new List<GeometryFigure>(figures.Count);
        foreach (var figure in figures)
        {
            var points = new Vector2[figure.Points.Count];
            for (var i = 0; i < figure.Points.Count; i++)
            {
                points[i] = Vector2.Transform(figure.Points[i], matrix);
            }

            transformed.Add(new GeometryFigure(points, figure.IsClosed));
        }

        Log.Debug("[Geometry] GetFlattenedFigures exit: transformed.Count={TransformedCount}", transformed.Count);
        return transformed;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[Geometry] CloneCore entry: source={Source}", source != null);
        var typedSource = (Geometry)source;
        _transform = typedSource._transform?.Clone();
        Log.Debug("[Geometry] CloneCore exit");
    }

    protected override bool FreezeCore(bool isChecking)
    {
        Log.Debug("[Geometry] FreezeCore entry: isChecking={IsChecking}", isChecking);
        var result = FreezeValue(_transform, isChecking);
        Log.Debug("[Geometry] FreezeCore exit: result={Result}", result);
        return result;
    }

    protected abstract void CollectFigures(List<GeometryFigure> figures, float tolerance);
}

public sealed class PathGeometry : Geometry
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PathGeometry>();

    private string? _data;
    private FillRule _fillRule = FillRule.EvenOdd;

    public PathGeometry()
    {
        Log.Debug("[PathGeometry] Default constructor entry");
        Figures.SetOwner(this);
        Log.Debug("[PathGeometry] Default constructor exit");
    }

    public PathGeometry(string data)
    {
        Log.Debug("[PathGeometry] Data constructor entry: data={Data}", data);
        Figures.SetOwner(this);
        SetData(data);
        Log.Debug("[PathGeometry] Data constructor exit");
    }

    public GeometryFigureCollection Figures { get; } = new();

    public FillRule FillRule
    {
        get => _fillRule;
        set
        {
            Log.Debug("[PathGeometry] FillRule set: value={Value}", value);
            WritePreamble();
            if (_fillRule == value)
            {
                Log.Debug("[PathGeometry] FillRule set early return: same value");
                return;
            }

            _fillRule = value;
            WritePostscript();
            Log.Debug("[PathGeometry] FillRule set complete");
        }
    }

    public string? Data
    {
        get => _data;
        set => SetData(value);
    }

    public static PathGeometry Parse(string data)
    {
        Log.Debug("[PathGeometry] Parse entry: data={Data}", data);
        var result = PathMarkupParser.Parse(data);
        Log.Information("[PathGeometry] Parse exit: result={Result}", result != null);
        return result;
    }

    public void SetData(string? data)
    {
        Log.Debug("[PathGeometry] SetData entry: data={Data}", data);
        WritePreamble();
        _data = data;
        Figures.Clear();

        if (string.IsNullOrWhiteSpace(data))
        {
            Log.Debug("[PathGeometry] SetData early return: empty data");
            WritePostscript();
            return;
        }

        var parsed = Parse(data);
        Figures.AddRange(parsed.Figures);
        _fillRule = parsed._fillRule;
        if (parsed.Transform != null)
        {
            Transform = parsed.Transform;
        }

        WritePostscript();
        Log.Debug("[PathGeometry] SetData exit");
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[PathGeometry] CreateInstanceCore entry");
        var result = new PathGeometry();
        Log.Debug("[PathGeometry] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[PathGeometry] CloneCore entry: source={Source}", source != null);
        base.CloneCore(source);
        var typedSource = (PathGeometry)source;
        _data = typedSource._data;
        _fillRule = typedSource._fillRule;
        Figures.Clear();
        for (var i = 0; i < typedSource.Figures.Count; i++)
        {
            var figure = typedSource.Figures[i];
            var points = new Vector2[figure.Points.Count];
            for (var pointIndex = 0; pointIndex < figure.Points.Count; pointIndex++)
            {
                points[pointIndex] = figure.Points[pointIndex];
            }

            Figures.Add(new GeometryFigure(points, figure.IsClosed));
        }

        Log.Debug("[PathGeometry] CloneCore exit");
    }

    protected override bool FreezeCore(bool isChecking)
    {
        Log.Debug("[PathGeometry] FreezeCore entry: isChecking={IsChecking}", isChecking);
        var result = base.FreezeCore(isChecking);
        Log.Debug("[PathGeometry] FreezeCore exit: result={Result}", result);
        return result;
    }

    protected override void CollectFigures(List<GeometryFigure> figures, float tolerance)
    {
        Log.Debug("[PathGeometry] CollectFigures entry: tolerance={Tolerance}, Figures.Count={FiguresCount}", tolerance, Figures.Count);
        figures.AddRange(Figures);
        Log.Debug("[PathGeometry] CollectFigures exit");
    }

    public sealed class GeometryFigureCollection : IList<GeometryFigure>
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<PathGeometry>();

        private readonly List<GeometryFigure> _items = new();
        private PathGeometry? _owner;

        internal void SetOwner(PathGeometry owner)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] SetOwner entry: owner={Owner}", owner != null);
            _owner = owner;
            Log.Debug("[PathGeometry+GeometryFigureCollection] SetOwner exit");
        }

        public GeometryFigure this[int index]
        {
            get
            {
                Log.Debug("[PathGeometry+GeometryFigureCollection] Indexer get entry: index={Index}", index);
                var result = _items[index];
                Log.Debug("[PathGeometry+GeometryFigureCollection] Indexer get exit: result={Result}", result != null);
                return result;
            }
            set
            {
                Log.Debug("[PathGeometry+GeometryFigureCollection] Indexer set entry: index={Index}, value={Value}", index, value != null);
                ArgumentNullException.ThrowIfNull(value);
                _owner?.WritePreamble();
                _items[index] = value;
                _owner?.WritePostscript();
                Log.Debug("[PathGeometry+GeometryFigureCollection] Indexer set exit");
            }
        }

        public int Count => _items.Count;

        public bool IsReadOnly => false;

        public void Add(GeometryFigure item)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] Add entry: item={Item}", item != null);
            ArgumentNullException.ThrowIfNull(item);
            _owner?.WritePreamble();
            _items.Add(item);
            _owner?.WritePostscript();
            Log.Debug("[PathGeometry+GeometryFigureCollection] Add exit");
        }

        public void AddRange(IEnumerable<GeometryFigure> items)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] AddRange entry");
            _owner?.WritePreamble();
            _items.AddRange(items);
            _owner?.WritePostscript();
            Log.Debug("[PathGeometry+GeometryFigureCollection] AddRange exit: count={Count}", _items.Count);
        }

        public void Clear()
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] Clear entry: currentCount={CurrentCount}", _items.Count);
            _owner?.WritePreamble();
            if (_items.Count == 0)
            {
                Log.Debug("[PathGeometry+GeometryFigureCollection] Clear early return: already empty");
                return;
            }

            _items.Clear();
            _owner?.WritePostscript();
            Log.Debug("[PathGeometry+GeometryFigureCollection] Clear exit");
        }

        public bool Contains(GeometryFigure item)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] Contains entry: item={Item}", item != null);
            var result = _items.Contains(item);
            Log.Debug("[PathGeometry+GeometryFigureCollection] Contains exit: result={Result}", result);
            return result;
        }

        public void CopyTo(GeometryFigure[] array, int arrayIndex)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] CopyTo entry: arrayIndex={ArrayIndex}", arrayIndex);
            _items.CopyTo(array, arrayIndex);
            Log.Debug("[PathGeometry+GeometryFigureCollection] CopyTo exit");
        }

        public IEnumerator<GeometryFigure> GetEnumerator()
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] GetEnumerator entry");
            var result = _items.GetEnumerator();
            Log.Debug("[PathGeometry+GeometryFigureCollection] GetEnumerator exit");
            return result;
        }

        public int IndexOf(GeometryFigure item)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] IndexOf entry: item={Item}", item != null);
            var result = _items.IndexOf(item);
            Log.Debug("[PathGeometry+GeometryFigureCollection] IndexOf exit: result={Result}", result);
            return result;
        }

        public void Insert(int index, GeometryFigure item)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] Insert entry: index={Index}, item={Item}", index, item != null);
            ArgumentNullException.ThrowIfNull(item);
            _owner?.WritePreamble();
            _items.Insert(index, item);
            _owner?.WritePostscript();
            Log.Debug("[PathGeometry+GeometryFigureCollection] Insert exit");
        }

        public bool Remove(GeometryFigure item)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] Remove entry: item={Item}", item != null);
            _owner?.WritePreamble();
            var removed = _items.Remove(item);
            if (removed)
            {
                Log.Debug("[PathGeometry+GeometryFigureCollection] Remove: item was present");
                _owner?.WritePostscript();
            }

            Log.Debug("[PathGeometry+GeometryFigureCollection] Remove exit: removed={Removed}", removed);
            return removed;
        }

        public void RemoveAt(int index)
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] RemoveAt entry: index={Index}", index);
            _owner?.WritePreamble();
            _items.RemoveAt(index);
            _owner?.WritePostscript();
            Log.Debug("[PathGeometry+GeometryFigureCollection] RemoveAt exit");
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            Log.Debug("[PathGeometry+GeometryFigureCollection] IEnumerable.GetEnumerator entry");
            var result = _items.GetEnumerator();
            Log.Debug("[PathGeometry+GeometryFigureCollection] IEnumerable.GetEnumerator exit");
            return result;
        }
    }
}

public sealed class GeometryGroup : Geometry
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GeometryGroup>();

    private FillRule _fillRule = FillRule.EvenOdd;

    public GeometryGroup()
    {
        Log.Debug("[GeometryGroup] Default constructor entry");
        Children = new GeometryCollection(this);
        Log.Debug("[GeometryGroup] Default constructor exit");
    }

    public GeometryCollection Children { get; }

    public FillRule FillRule
    {
        get => _fillRule;
        set
        {
            Log.Debug("[GeometryGroup] FillRule set: value={Value}", value);
            WritePreamble();
            if (_fillRule == value)
            {
                Log.Debug("[GeometryGroup] FillRule set early return: same value");
                return;
            }

            _fillRule = value;
            WritePostscript();
            Log.Debug("[GeometryGroup] FillRule set complete");
        }
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[GeometryGroup] CreateInstanceCore entry");
        var result = new GeometryGroup();
        Log.Debug("[GeometryGroup] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[GeometryGroup] CloneCore entry: source={Source}", source != null);
        base.CloneCore(source);
        var typedSource = (GeometryGroup)source;
        _fillRule = typedSource._fillRule;
        Children.Clear();
        foreach (var child in typedSource.Children)
        {
            Children.Add(child.Clone());
        }

        Log.Debug("[GeometryGroup] CloneCore exit");
    }

    protected override bool FreezeCore(bool isChecking)
    {
        Log.Debug("[GeometryGroup] FreezeCore entry: isChecking={IsChecking}", isChecking);
        if (!base.FreezeCore(isChecking))
        {
            Log.Debug("[GeometryGroup] FreezeCore early return: base returned false");
            return false;
        }

        foreach (var child in Children)
        {
            if (!FreezeValue(child, isChecking))
            {
                Log.Debug("[GeometryGroup] FreezeCore early return: child freeze failed");
                return false;
            }
        }

        Log.Debug("[GeometryGroup] FreezeCore exit: result=true");
        return true;
    }

    protected override void CollectFigures(List<GeometryFigure> figures, float tolerance)
    {
        Log.Debug("[GeometryGroup] CollectFigures entry: tolerance={Tolerance}, Children.Count={ChildrenCount}", tolerance, Children.Count);
        foreach (var child in Children)
        {
            figures.AddRange(child.GetFlattenedFigures(tolerance));
        }

        Log.Debug("[GeometryGroup] CollectFigures exit");
    }

    public sealed class GeometryCollection : IList<Geometry>
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<GeometryGroup>();

        private readonly GeometryGroup _owner;
        private readonly List<Geometry> _items = new();

        public GeometryCollection(GeometryGroup owner)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] Constructor entry: owner={Owner}", owner != null);
            _owner = owner;
            Log.Debug("[GeometryGroup+GeometryCollection] Constructor exit");
        }

        public Geometry this[int index]
        {
            get
            {
                Log.Debug("[GeometryGroup+GeometryCollection] Indexer get entry: index={Index}", index);
                var result = _items[index];
                Log.Debug("[GeometryGroup+GeometryCollection] Indexer get exit: result={Result}", result != null);
                return result;
            }
            set
            {
                Log.Debug("[GeometryGroup+GeometryCollection] Indexer set entry: index={Index}, value={Value}", index, value != null);
                ArgumentNullException.ThrowIfNull(value);
                _owner.WritePreamble();
                _items[index] = value;
                _owner.WritePostscript();
                Log.Debug("[GeometryGroup+GeometryCollection] Indexer set exit");
            }
        }

        public int Count => _items.Count;

        public bool IsReadOnly => false;

        public void Add(Geometry item)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] Add entry: item={Item}", item != null);
            ArgumentNullException.ThrowIfNull(item);
            _owner.WritePreamble();
            _items.Add(item);
            _owner.WritePostscript();
            Log.Debug("[GeometryGroup+GeometryCollection] Add exit");
        }

        public void Clear()
        {
            Log.Debug("[GeometryGroup+GeometryCollection] Clear entry: currentCount={CurrentCount}", _items.Count);
            _owner.WritePreamble();
            if (_items.Count == 0)
            {
                Log.Debug("[GeometryGroup+GeometryCollection] Clear early return: already empty");
                return;
            }

            _items.Clear();
            _owner.WritePostscript();
            Log.Debug("[GeometryGroup+GeometryCollection] Clear exit");
        }

        public bool Contains(Geometry item)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] Contains entry: item={Item}", item != null);
            var result = _items.Contains(item);
            Log.Debug("[GeometryGroup+GeometryCollection] Contains exit: result={Result}", result);
            return result;
        }

        public void CopyTo(Geometry[] array, int arrayIndex)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] CopyTo entry: arrayIndex={ArrayIndex}", arrayIndex);
            _items.CopyTo(array, arrayIndex);
            Log.Debug("[GeometryGroup+GeometryCollection] CopyTo exit");
        }

        public IEnumerator<Geometry> GetEnumerator()
        {
            Log.Debug("[GeometryGroup+GeometryCollection] GetEnumerator entry");
            var result = _items.GetEnumerator();
            Log.Debug("[GeometryGroup+GeometryCollection] GetEnumerator exit");
            return result;
        }

        public int IndexOf(Geometry item)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] IndexOf entry: item={Item}", item != null);
            var result = _items.IndexOf(item);
            Log.Debug("[GeometryGroup+GeometryCollection] IndexOf exit: result={Result}", result);
            return result;
        }

        public void Insert(int index, Geometry item)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] Insert entry: index={Index}, item={Item}", index, item != null);
            ArgumentNullException.ThrowIfNull(item);
            _owner.WritePreamble();
            _items.Insert(index, item);
            _owner.WritePostscript();
            Log.Debug("[GeometryGroup+GeometryCollection] Insert exit");
        }

        public bool Remove(Geometry item)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] Remove entry: item={Item}", item != null);
            _owner.WritePreamble();
            var removed = _items.Remove(item);
            if (removed)
            {
                Log.Debug("[GeometryGroup+GeometryCollection] Remove: item was present");
                _owner.WritePostscript();
            }

            Log.Debug("[GeometryGroup+GeometryCollection] Remove exit: removed={Removed}", removed);
            return removed;
        }

        public void RemoveAt(int index)
        {
            Log.Debug("[GeometryGroup+GeometryCollection] RemoveAt entry: index={Index}", index);
            _owner.WritePreamble();
            _items.RemoveAt(index);
            _owner.WritePostscript();
            Log.Debug("[GeometryGroup+GeometryCollection] RemoveAt exit");
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            Log.Debug("[GeometryGroup+GeometryCollection] IEnumerable.GetEnumerator entry");
            var result = _items.GetEnumerator();
            Log.Debug("[GeometryGroup+GeometryCollection] IEnumerable.GetEnumerator exit");
            return result;
        }
    }
}

public sealed class CombinedGeometry : Geometry
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CombinedGeometry>();

    private GeometryCombineMode _geometryCombineMode = GeometryCombineMode.Union;
    private Geometry? _geometry1;
    private Geometry? _geometry2;

    public GeometryCombineMode GeometryCombineMode
    {
        get => _geometryCombineMode;
        set
        {
            Log.Debug("[CombinedGeometry] GeometryCombineMode set: value={Value}", value);
            WritePreamble();
            if (_geometryCombineMode == value)
            {
                Log.Debug("[CombinedGeometry] GeometryCombineMode set early return: same value");
                return;
            }

            _geometryCombineMode = value;
            WritePostscript();
            Log.Debug("[CombinedGeometry] GeometryCombineMode set complete");
        }
    }

    public Geometry? Geometry1
    {
        get => _geometry1;
        set
        {
            Log.Debug("[CombinedGeometry] Geometry1 set: value={Value}", value != null);
            WritePreamble();
            if (ReferenceEquals(_geometry1, value))
            {
                Log.Debug("[CombinedGeometry] Geometry1 set early return: same reference");
                return;
            }

            _geometry1 = value;
            WritePostscript();
            Log.Debug("[CombinedGeometry] Geometry1 set complete");
        }
    }

    public Geometry? Geometry2
    {
        get => _geometry2;
        set
        {
            Log.Debug("[CombinedGeometry] Geometry2 set: value={Value}", value != null);
            WritePreamble();
            if (ReferenceEquals(_geometry2, value))
            {
                Log.Debug("[CombinedGeometry] Geometry2 set early return: same reference");
                return;
            }

            _geometry2 = value;
            WritePostscript();
            Log.Debug("[CombinedGeometry] Geometry2 set complete");
        }
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[CombinedGeometry] CreateInstanceCore entry");
        var result = new CombinedGeometry();
        Log.Debug("[CombinedGeometry] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[CombinedGeometry] CloneCore entry: source={Source}", source != null);
        base.CloneCore(source);
        var typedSource = (CombinedGeometry)source;
        _geometryCombineMode = typedSource._geometryCombineMode;
        _geometry1 = typedSource._geometry1?.Clone();
        _geometry2 = typedSource._geometry2?.Clone();
        Log.Debug("[CombinedGeometry] CloneCore exit");
    }

    protected override bool FreezeCore(bool isChecking)
    {
        Log.Debug("[CombinedGeometry] FreezeCore entry: isChecking={IsChecking}", isChecking);
        if (!base.FreezeCore(isChecking))
        {
            Log.Debug("[CombinedGeometry] FreezeCore early return: base returned false");
            return false;
        }

        var result = FreezeValue(_geometry1, isChecking) &&
               FreezeValue(_geometry2, isChecking);
        Log.Debug("[CombinedGeometry] FreezeCore exit: result={Result}", result);
        return result;
    }

    protected override void CollectFigures(List<GeometryFigure> figures, float tolerance)
    {
        Log.Debug("[CombinedGeometry] CollectFigures entry: tolerance={Tolerance}, GeometryCombineMode={GeometryCombineMode}", tolerance, GeometryCombineMode);
        if (Geometry1 == null && Geometry2 == null)
        {
            Log.Debug("[CombinedGeometry] CollectFigures early return: both geometries are null");
            return;
        }

        var first = Geometry1?.GetFlattenedFigures(tolerance) ?? Array.Empty<GeometryFigure>();
        var second = Geometry2?.GetFlattenedFigures(tolerance) ?? Array.Empty<GeometryFigure>();

        // The renderer is polygon/line based, so boolean region ops are approximated.
        switch (GeometryCombineMode)
        {
            case GeometryCombineMode.Union:
                Log.Debug("[CombinedGeometry] CollectFigures mode: Union");
                figures.AddRange(first);
                figures.AddRange(second);
                break;
            case GeometryCombineMode.Xor:
                Log.Debug("[CombinedGeometry] CollectFigures mode: Xor");
                figures.AddRange(first);
                figures.AddRange(second);
                break;
            case GeometryCombineMode.Intersect:
                Log.Debug("[CombinedGeometry] CollectFigures mode: Intersect");
                figures.AddRange(first.Count <= second.Count ? first : second);
                break;
            case GeometryCombineMode.Exclude:
                Log.Debug("[CombinedGeometry] CollectFigures mode: Exclude");
                figures.AddRange(first);
                break;
        }

        Log.Debug("[CombinedGeometry] CollectFigures exit: figures.Count={FiguresCount}", figures.Count);
    }
}

internal static class GeometryParsers
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(GeometryParsers));

    public static List<Vector2> ParsePointList(string value)
    {
        Log.Debug("[GeometryParsers] ParsePointList entry: value={Value}", value);
        if (string.IsNullOrWhiteSpace(value))
        {
            Log.Debug("[GeometryParsers] ParsePointList early return: empty string");
            return new List<Vector2>();
        }

        var tokens = value
            .Split(new[] { ' ', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        var points = new List<Vector2>(tokens.Length);
        foreach (var token in tokens)
        {
            points.Add(ParsePoint(token));
        }

        Log.Debug("[GeometryParsers] ParsePointList exit: points.Count={PointsCount}", points.Count);
        return points;
    }

    public static Vector2 ParsePoint(string token)
    {
        Log.Debug("[GeometryParsers] ParsePoint entry: token={Token}", token);
        var parts = token.Split(',');
        if (parts.Length != 2)
        {
            Log.Error("[GeometryParsers] ParsePoint throwing FormatException: token={Token}", token);
            throw new FormatException($"Point token '{token}' must use 'x,y'.");
        }

        var result = new Vector2(
            float.Parse(parts[0], CultureInfo.InvariantCulture),
            float.Parse(parts[1], CultureInfo.InvariantCulture));
        Log.Debug("[GeometryParsers] ParsePoint exit: result={Result}", result);
        return result;
    }
}
