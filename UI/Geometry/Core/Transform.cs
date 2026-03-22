using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class Transform : Freezable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Transform>();

    public new Transform Clone()
    {
        Log.Debug("[Transform] Clone entry");
        var result = (Transform)base.Clone();
        Log.Debug("[Transform] Clone exit, result={ResultType}", result.GetType().Name);
        return result;
    }

    public new Transform CloneCurrentValue()
    {
        Log.Debug("[Transform] CloneCurrentValue entry");
        var result = (Transform)base.CloneCurrentValue();
        Log.Debug("[Transform] CloneCurrentValue exit, result={ResultType}", result.GetType().Name);
        return result;
    }

    public abstract Matrix ToMatrix();

    public Vector2 TransformPoint(Vector2 point)
    {
        Log.Debug("[Transform] TransformPoint entry, point={Point}", point);
        var result = Vector2.Transform(point, ToMatrix());
        Log.Debug("[Transform] TransformPoint exit, result={Result}", result);
        return result;
    }

    protected static bool NearlyEqual(float left, float right)
    {
        Log.Debug("[Transform] NearlyEqual entry, left={Left}, right={Right}", left, right);
        var result = MathF.Abs(left - right) <= 0.0001f;
        Log.Debug("[Transform] NearlyEqual exit, result={Result}", result);
        return result;
    }

    protected bool SetField(ref float field, float value)
    {
        Log.Debug("[Transform] SetField entry, field={Field}, value={Value}", field, value);
        WritePreamble();
        if (NearlyEqual(field, value))
        {
            Log.Debug("[Transform] SetField early return - values nearly equal, field={Field}, value={Value}", field, value);
            return false;
        }

        field = value;
        WritePostscript();
        Log.Debug("[Transform] SetField exit, field={Field}, value={Value}", field, value);
        return true;
    }
}

public sealed class MatrixTransform : Transform
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MatrixTransform>();

    private Matrix _matrix;

    public MatrixTransform()
        : this(Matrix.Identity)
    {
        Log.Debug("[MatrixTransform] Default constructor entry");
    }

    public MatrixTransform(Matrix matrix)
    {
        Log.Debug("[MatrixTransform] Constructor entry, matrix={Matrix}", matrix);
        _matrix = matrix;
        Log.Debug("[MatrixTransform] Constructor exit");
    }

    public Matrix Matrix
    {
        get => _matrix;
        set
        {
            Log.Debug("[MatrixTransform] Matrix setter entry, value={Value}", value);
            WritePreamble();
            if (_matrix == value)
            {
                Log.Debug("[MatrixTransform] Matrix setter early return - value unchanged, value={Value}", value);
                return;
            }

            _matrix = value;
            WritePostscript();
            Log.Debug("[MatrixTransform] Matrix setter exit");
        }
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[MatrixTransform] CreateInstanceCore entry");
        var result = new MatrixTransform();
        Log.Debug("[MatrixTransform] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[MatrixTransform] CloneCore entry, source={SourceType}", source.GetType().Name);
        var typedSource = (MatrixTransform)source;
        _matrix = typedSource._matrix;
        Log.Debug("[MatrixTransform] CloneCore exit, _matrix={Matrix}", _matrix);
    }

    public override Matrix ToMatrix()
    {
        Log.Debug("[MatrixTransform] ToMatrix entry");
        var result = Matrix;
        Log.Debug("[MatrixTransform] ToMatrix exit, result={Result}", result);
        return result;
    }
}

public sealed class TranslateTransform : Transform
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TranslateTransform>();

    private float _x;
    private float _y;

    public float X
    {
        get => _x;
        set => _ = SetField(ref _x, value);
    }

    public float Y
    {
        get => _y;
        set => _ = SetField(ref _y, value);
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[TranslateTransform] CreateInstanceCore entry");
        var result = new TranslateTransform();
        Log.Debug("[TranslateTransform] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[TranslateTransform] CloneCore entry, source={SourceType}", source.GetType().Name);
        var typedSource = (TranslateTransform)source;
        _x = typedSource._x;
        _y = typedSource._y;
        Log.Debug("[TranslateTransform] CloneCore exit, _x={X}, _y={Y}", _x, _y);
    }

    public override Matrix ToMatrix()
    {
        Log.Debug("[TranslateTransform] ToMatrix entry, X={X}, Y={Y}", X, Y);
        var result = Matrix.CreateTranslation(X, Y, 0f);
        Log.Debug("[TranslateTransform] ToMatrix exit, result={Result}", result);
        return result;
    }
}

public sealed class ScaleTransform : Transform
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ScaleTransform>();

    private float _scaleX = 1f;
    private float _scaleY = 1f;
    private float _centerX;
    private float _centerY;

    public float ScaleX
    {
        get => _scaleX;
        set => _ = SetField(ref _scaleX, value);
    }

    public float ScaleY
    {
        get => _scaleY;
        set => _ = SetField(ref _scaleY, value);
    }

    public float CenterX
    {
        get => _centerX;
        set => _ = SetField(ref _centerX, value);
    }

    public float CenterY
    {
        get => _centerY;
        set => _ = SetField(ref _centerY, value);
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[ScaleTransform] CreateInstanceCore entry");
        var result = new ScaleTransform();
        Log.Debug("[ScaleTransform] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[ScaleTransform] CloneCore entry, source={SourceType}", source.GetType().Name);
        var typedSource = (ScaleTransform)source;
        _scaleX = typedSource._scaleX;
        _scaleY = typedSource._scaleY;
        _centerX = typedSource._centerX;
        _centerY = typedSource._centerY;
        Log.Debug("[ScaleTransform] CloneCore exit, _scaleX={ScaleX}, _scaleY={ScaleY}, _centerX={CenterX}, _centerY={CenterY}", _scaleX, _scaleY, _centerX, _centerY);
    }

    public override Matrix ToMatrix()
    {
        Log.Debug("[ScaleTransform] ToMatrix entry, ScaleX={ScaleX}, ScaleY={ScaleY}, CenterX={CenterX}, CenterY={CenterY}", ScaleX, ScaleY, CenterX, CenterY);
        if (MathF.Abs(CenterX) < 0.0001f && MathF.Abs(CenterY) < 0.0001f)
        {
            Log.Debug("[ScaleTransform] ToMatrix using simple scale (CenterX and CenterY nearly zero)");
            var result = Matrix.CreateScale(ScaleX, ScaleY, 1f);
            Log.Debug("[ScaleTransform] ToMatrix exit, result={Result}", result);
            return result;
        }

        Log.Debug("[ScaleTransform] ToMatrix using center-based scale");
        var resultCentered = Matrix.CreateTranslation(-CenterX, -CenterY, 0f)
            * Matrix.CreateScale(ScaleX, ScaleY, 1f)
            * Matrix.CreateTranslation(CenterX, CenterY, 0f);
        Log.Debug("[ScaleTransform] ToMatrix exit, result={Result}", resultCentered);
        return resultCentered;
    }
}

public sealed class RotateTransform : Transform
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RotateTransform>();

    private float _angle;
    private float _centerX;
    private float _centerY;

    public float Angle
    {
        get => _angle;
        set => _ = SetField(ref _angle, value);
    }

    public float CenterX
    {
        get => _centerX;
        set => _ = SetField(ref _centerX, value);
    }

    public float CenterY
    {
        get => _centerY;
        set => _ = SetField(ref _centerY, value);
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[RotateTransform] CreateInstanceCore entry");
        var result = new RotateTransform();
        Log.Debug("[RotateTransform] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[RotateTransform] CloneCore entry, source={SourceType}", source.GetType().Name);
        var typedSource = (RotateTransform)source;
        _angle = typedSource._angle;
        _centerX = typedSource._centerX;
        _centerY = typedSource._centerY;
        Log.Debug("[RotateTransform] CloneCore exit, _angle={Angle}, _centerX={CenterX}, _centerY={CenterY}", _angle, _centerX, _centerY);
    }

    public override Matrix ToMatrix()
    {
        Log.Debug("[RotateTransform] ToMatrix entry, Angle={Angle}, CenterX={CenterX}, CenterY={CenterY}", Angle, CenterX, CenterY);
        var radians = MathHelper.ToRadians(Angle);
        if (MathF.Abs(CenterX) < 0.0001f && MathF.Abs(CenterY) < 0.0001f)
        {
            Log.Debug("[RotateTransform] ToMatrix using simple rotation (CenterX and CenterY nearly zero), radians={Radians}", radians);
            var result = Matrix.CreateRotationZ(radians);
            Log.Debug("[RotateTransform] ToMatrix exit, result={Result}", result);
            return result;
        }

        Log.Debug("[RotateTransform] ToMatrix using center-based rotation, radians={Radians}", radians);
        var resultCentered = Matrix.CreateTranslation(-CenterX, -CenterY, 0f)
            * Matrix.CreateRotationZ(radians)
            * Matrix.CreateTranslation(CenterX, CenterY, 0f);
        Log.Debug("[RotateTransform] ToMatrix exit, result={Result}", resultCentered);
        return resultCentered;
    }
}

public sealed class SkewTransform : Transform
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SkewTransform>();

    private float _angleX;
    private float _angleY;
    private float _centerX;
    private float _centerY;

    public float AngleX
    {
        get => _angleX;
        set => _ = SetField(ref _angleX, value);
    }

    public float AngleY
    {
        get => _angleY;
        set => _ = SetField(ref _angleY, value);
    }

    public float CenterX
    {
        get => _centerX;
        set => _ = SetField(ref _centerX, value);
    }

    public float CenterY
    {
        get => _centerY;
        set => _ = SetField(ref _centerY, value);
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[SkewTransform] CreateInstanceCore entry");
        var result = new SkewTransform();
        Log.Debug("[SkewTransform] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[SkewTransform] CloneCore entry, source={SourceType}", source.GetType().Name);
        var typedSource = (SkewTransform)source;
        _angleX = typedSource._angleX;
        _angleY = typedSource._angleY;
        _centerX = typedSource._centerX;
        _centerY = typedSource._centerY;
        Log.Debug("[SkewTransform] CloneCore exit, _angleX={AngleX}, _angleY={AngleY}, _centerX={CenterX}, _centerY={CenterY}", _angleX, _angleY, _centerX, _centerY);
    }

    public override Matrix ToMatrix()
    {
        Log.Debug("[SkewTransform] ToMatrix entry, AngleX={AngleX}, AngleY={AngleY}, CenterX={CenterX}, CenterY={CenterY}", AngleX, AngleY, CenterX, CenterY);
        var tanX = MathF.Tan(MathHelper.ToRadians(AngleX));
        var tanY = MathF.Tan(MathHelper.ToRadians(AngleY));
        var skew = new Matrix(
            1f, tanY, 0f, 0f,
            tanX, 1f, 0f, 0f,
            0f, 0f, 1f, 0f,
            0f, 0f, 0f, 1f);

        Log.Debug("[SkewTransform] ToMatrix computed tanX={TanX}, tanY={TanY}", tanX, tanY);

        if (MathF.Abs(CenterX) < 0.0001f && MathF.Abs(CenterY) < 0.0001f)
        {
            Log.Debug("[SkewTransform] ToMatrix returning simple skew (CenterX and CenterY nearly zero), skew={Skew}", skew);
            Log.Debug("[SkewTransform] ToMatrix exit, result={Result}", skew);
            return skew;
        }

        Log.Debug("[SkewTransform] ToMatrix using center-based skew");
        var result = Matrix.CreateTranslation(-CenterX, -CenterY, 0f)
            * skew
            * Matrix.CreateTranslation(CenterX, CenterY, 0f);
        Log.Debug("[SkewTransform] ToMatrix exit, result={Result}", result);
        return result;
    }
}

public sealed class TransformGroup : Transform
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TransformGroup>();

    private readonly TransformCollection _children;

    public TransformGroup()
    {
        Log.Debug("[TransformGroup] Default constructor entry");
        _children = new TransformCollection(this, OnChildrenChanged);
        Log.Debug("[TransformGroup] Default constructor exit");
    }

    public IList<Transform> Children => _children;

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[TransformGroup] CreateInstanceCore entry");
        var result = new TransformGroup();
        Log.Debug("[TransformGroup] CreateInstanceCore exit");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[TransformGroup] CloneCore entry, source={SourceType}", source.GetType().Name);
        var typedSource = (TransformGroup)source;
        Log.Debug("[TransformGroup] CloneCore clearing existing children");
        _children.Clear();
        Log.Debug("[TransformGroup] CloneCore iterating source children, count={Count}", typedSource.Children.Count);
        foreach (var child in typedSource.Children)
        {
            Log.Debug("[TransformGroup] CloneCore adding cloned child, childType={ChildType}", child.GetType().Name);
            _children.Add(child.Clone());
        }

        Log.Debug("[TransformGroup] CloneCore exit");
    }

    protected override bool FreezeCore(bool isChecking)
    {
        Log.Debug("[TransformGroup] FreezeCore entry, isChecking={IsChecking}", isChecking);
        foreach (var child in _children)
        {
            Log.Debug("[TransformGroup] FreezeCore checking child, childType={ChildType}", child.GetType().Name);
            if (!FreezeValue(child, isChecking))
            {
                Log.Debug("[TransformGroup] FreezeCore early return - child could not be frozen, childType={ChildType}", child.GetType().Name);
                return false;
            }
        }

        Log.Debug("[TransformGroup] FreezeCore exit, result=true");
        return true;
    }

    public override Matrix ToMatrix()
    {
        Log.Debug("[TransformGroup] ToMatrix entry, childCount={ChildCount}", _children.Count);
        var matrix = Matrix.Identity;
        for (var index = 0; index < _children.Count; index++)
        {
            var transform = _children[index];
            Log.Debug("[TransformGroup] ToMatrix accumulating transform at index={Index}, transformType={TransformType}", index, transform.GetType().Name);
            matrix *= transform.ToMatrix();
        }

        Log.Debug("[TransformGroup] ToMatrix exit, result={Result}", matrix);
        return matrix;
    }

    private void OnChildrenChanged()
    {
        Log.Debug("[TransformGroup] OnChildrenChanged entry");
        WritePostscript();
        Log.Debug("[TransformGroup] OnChildrenChanged exit");
    }

    private sealed class TransformCollection : IList<Transform>
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(TransformCollection));

        private readonly TransformGroup _owner;
        private readonly List<Transform> _items = new();
        private readonly Action _onChanged;

        public TransformCollection(TransformGroup owner, Action onChanged)
        {
            Log.Debug("[TransformCollection] Constructor entry, owner={OwnerType}", owner.GetType().Name);
            _owner = owner;
            _onChanged = onChanged;
            Log.Debug("[TransformCollection] Constructor exit");
        }

        public Transform this[int index]
        {
            get
            {
                Log.Debug("[TransformCollection] get_Item entry, index={Index}", index);
                var result = _items[index];
                Log.Debug("[TransformCollection] get_Item exit, result={ResultType}", result.GetType().Name);
                return result;
            }
            set
            {
                Log.Debug("[TransformCollection] set_Item entry, index={Index}, value={ValueType}", index, value.GetType().Name);
                ArgumentNullException.ThrowIfNull(value);
                _owner.WritePreamble();
                var existing = _items[index];
                Log.Debug("[TransformCollection] set_Item existing item, existingType={ExistingType}", existing?.GetType().Name);
                if (ReferenceEquals(existing, value))
                {
                    Log.Debug("[TransformCollection] set_Item early return - same reference");
                    return;
                }

                Log.Debug("[TransformCollection] set_Item detaching existing");
                Detach(existing);
                _items[index] = value;
                Log.Debug("[TransformCollection] set_Item attaching new value");
                Attach(value);
                Log.Debug("[TransformCollection] set_Item invoking onChanged");
                _onChanged();
                Log.Debug("[TransformCollection] set_Item exit");
            }
        }

        public int Count => _items.Count;

        public bool IsReadOnly => false;

        public void Add(Transform item)
        {
            Log.Debug("[TransformCollection] Add entry, item={ItemType}", item.GetType().Name);
            ArgumentNullException.ThrowIfNull(item);
            _owner.WritePreamble();
            Log.Debug("[TransformCollection] Add adding item to collection");
            _items.Add(item);
            Log.Debug("[TransformCollection] Add attaching item");
            Attach(item);
            Log.Debug("[TransformCollection] Add invoking onChanged");
            _onChanged();
            Log.Debug("[TransformCollection] Add exit, newCount={Count}", _items.Count);
        }

        public void Clear()
        {
            Log.Debug("[TransformCollection] Clear entry");
            _owner.WritePreamble();
            if (_items.Count == 0)
            {
                Log.Debug("[TransformCollection] Clear early return - already empty");
                return;
            }

            Log.Debug("[TransformCollection] Clear detaching all items, count={Count}", _items.Count);
            for (var i = 0; i < _items.Count; i++)
            {
                Detach(_items[i]);
            }

            Log.Debug("[TransformCollection] Clear clearing items list");
            _items.Clear();
            Log.Debug("[TransformCollection] Clear invoking onChanged");
            _onChanged();
            Log.Debug("[TransformCollection] Clear exit");
        }

        public bool Contains(Transform item)
        {
            Log.Debug("[TransformCollection] Contains entry, item={ItemType}", item?.GetType().Name ?? "null");
            var result = _items.Contains(item);
            Log.Debug("[TransformCollection] Contains exit, result={Result}", result);
            return result;
        }

        public void CopyTo(Transform[] array, int arrayIndex)
        {
            Log.Debug("[TransformCollection] CopyTo entry, arrayIndex={ArrayIndex}", arrayIndex);
            _items.CopyTo(array, arrayIndex);
            Log.Debug("[TransformCollection] CopyTo exit");
        }

        public IEnumerator<Transform> GetEnumerator()
        {
            Log.Debug("[TransformCollection] GetEnumerator entry");
            var result = _items.GetEnumerator();
            Log.Debug("[TransformCollection] GetEnumerator exit");
            return result;
        }

        public int IndexOf(Transform item)
        {
            Log.Debug("[TransformCollection] IndexOf entry, item={ItemType}", item?.GetType().Name ?? "null");
            var result = _items.IndexOf(item);
            Log.Debug("[TransformCollection] IndexOf exit, result={Result}", result);
            return result;
        }

        public void Insert(int index, Transform item)
        {
            Log.Debug("[TransformCollection] Insert entry, index={Index}, item={ItemType}", index, item.GetType().Name);
            ArgumentNullException.ThrowIfNull(item);
            _owner.WritePreamble();
            Log.Debug("[TransformCollection] Insert inserting item");
            _items.Insert(index, item);
            Log.Debug("[TransformCollection] Insert attaching item");
            Attach(item);
            Log.Debug("[TransformCollection] Insert invoking onChanged");
            _onChanged();
            Log.Debug("[TransformCollection] Insert exit");
        }

        public bool Remove(Transform item)
        {
            Log.Debug("[TransformCollection] Remove entry, item={ItemType}", item?.GetType().Name ?? "null");
            _owner.WritePreamble();
            if (!_items.Remove(item))
            {
                Log.Debug("[TransformCollection] Remove early return - item not found");
                return false;
            }

            Log.Debug("[TransformCollection] Remove detaching item");
            Detach(item);
            Log.Debug("[TransformCollection] Remove invoking onChanged");
            _onChanged();
            Log.Debug("[TransformCollection] Remove exit, result=true");
            return true;
        }

        public void RemoveAt(int index)
        {
            Log.Debug("[TransformCollection] RemoveAt entry, index={Index}", index);
            _owner.WritePreamble();
            var item = _items[index];
            Log.Debug("[TransformCollection] RemoveAt removing item at index, itemType={ItemType}", item.GetType().Name);
            _items.RemoveAt(index);
            Log.Debug("[TransformCollection] RemoveAt detaching item");
            Detach(item);
            Log.Debug("[TransformCollection] RemoveAt invoking onChanged");
            _onChanged();
            Log.Debug("[TransformCollection] RemoveAt exit");
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            Log.Debug("[TransformCollection] IEnumerable.GetEnumerator entry");
            var result = _items.GetEnumerator();
            Log.Debug("[TransformCollection] IEnumerable.GetEnumerator exit");
            return result;
        }

        private void Attach(Transform transform)
        {
            Log.Debug("[TransformCollection] Attach entry, transform={TransformType}", transform.GetType().Name);
            transform.Changed += OnChildChanged;
            Log.Debug("[TransformCollection] Attach exit");
        }

        private void Detach(Transform transform)
        {
            Log.Debug("[TransformCollection] Detach entry, transform={TransformType}", transform?.GetType().Name ?? "null");
            if (transform != null)
            {
                transform.Changed -= OnChildChanged;
            }

            Log.Debug("[TransformCollection] Detach exit");
        }

        private void OnChildChanged()
        {
            Log.Debug("[TransformCollection] OnChildChanged entry");
            _onChanged();
            Log.Debug("[TransformCollection] OnChildChanged exit");
        }
    }
}
