using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class DoubleCollection : Freezable, IList<double>, IList
{
    private readonly List<double> _items = [];
    private static readonly Serilog.ILogger Log = Logger.GetFor<DoubleCollection>();

    public static DoubleCollection Parse(string value)
    {
        Log.Debug("[DoubleCollection] Parse entered with value={Value}", value);
        if (string.IsNullOrWhiteSpace(value))
        {
            Log.Debug("[DoubleCollection] Parse early return - value is null/empty/whitespace");
            return [];
        }

        var collection = new DoubleCollection();
        var tokens = value.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Log.Debug("[DoubleCollection] Parse split into {TokenCount} tokens", tokens.Length);
        foreach (var token in tokens)
        {
            collection.Add(double.Parse(token, CultureInfo.InvariantCulture));
        }

        Log.Information("[DoubleCollection] Parse completed with {ItemCount} items", collection.Count);
        return collection;
    }

    public int Count
    {
        get
        {
            Log.Debug("[DoubleCollection] Count getter accessed, returning {Count}", _items.Count);
            return _items.Count;
        }
    }

    public bool IsReadOnly => IsFrozen;

    bool IList.IsFixedSize => IsFrozen;

    bool IList.IsReadOnly => IsFrozen;

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    public double this[int index]
    {
        get
        {
            Log.Debug("[DoubleCollection] Indexer getter accessed with index={Index}", index);
            ReadPreamble();
            var value = _items[index];
            Log.Debug("[DoubleCollection] Indexer getter returning {Value} at index={Index}", value, index);
            return value;
        }
        set
        {
            Log.Debug("[DoubleCollection] Indexer setter called with index={Index}, value={Value}", index, value);
            WritePreamble();
            _items[index] = value;
            WritePostscript();
            Log.Debug("[DoubleCollection] Indexer setter completed at index={Index}", index);
        }
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => this[index] = ConvertToDouble(value);
    }

    public void Add(double item)
    {
        Log.Debug("[DoubleCollection] Add entered with item={Item}", item);
        WritePreamble();
        _items.Add(item);
        WritePostscript();
        Log.Information("[DoubleCollection] Add completed, new Count={Count}", _items.Count);
    }

    public void Clear()
    {
        Log.Debug("[DoubleCollection] Clear entered, current Count={Count}", _items.Count);
        if (_items.Count == 0)
        {
            Log.Debug("[DoubleCollection] Clear early return - collection is already empty");
            return;
        }

        WritePreamble();
        _items.Clear();
        WritePostscript();
        Log.Information("[DoubleCollection] Clear completed, collection is now empty");
    }

    public bool Contains(double item)
    {
        Log.Debug("[DoubleCollection] Contains entered with item={Item}", item);
        ReadPreamble();
        var result = _items.Contains(item);
        Log.Debug("[DoubleCollection] Contains returning {Result} for item={Item}", result, item);
        return result;
    }

    public void CopyTo(double[] array, int arrayIndex)
    {
        Log.Debug("[DoubleCollection] CopyTo entered with arrayIndex={ArrayIndex}, Count={Count}", arrayIndex, _items.Count);
        ReadPreamble();
        _items.CopyTo(array, arrayIndex);
        Log.Debug("[DoubleCollection] CopyTo completed, copied {Count} items to array", _items.Count);
    }

    public IEnumerator<double> GetEnumerator()
    {
        Log.Debug("[DoubleCollection] GetEnumerator entered, Count={Count}", _items.Count);
        ReadPreamble();
        var enumerator = _items.GetEnumerator();
        Log.Debug("[DoubleCollection] GetEnumerator returning enumerator");
        return enumerator;
    }

    public int IndexOf(double item)
    {
        Log.Debug("[DoubleCollection] IndexOf entered with item={Item}", item);
        ReadPreamble();
        var index = _items.IndexOf(item);
        Log.Debug("[DoubleCollection] IndexOf returning {Index} for item={Item}", index, item);
        return index;
    }

    public void Insert(int index, double item)
    {
        Log.Debug("[DoubleCollection] Insert entered with index={Index}, item={Item}", index, item);
        WritePreamble();
        _items.Insert(index, item);
        WritePostscript();
        Log.Information("[DoubleCollection] Insert completed at index={Index}, new Count={Count}", index, _items.Count);
    }

    public bool Remove(double item)
    {
        Log.Debug("[DoubleCollection] Remove entered with item={Item}", item);
        WritePreamble();
        var removed = _items.Remove(item);
        if (removed)
        {
            Log.Information("[DoubleCollection] Remove succeeded, removed item={Item}, new Count={Count}", item, _items.Count);
            WritePostscript();
        }
        else
        {
            Log.Debug("[DoubleCollection] Remove failed - item={Item} not found in collection", item);
        }

        return removed;
    }

    public void RemoveAt(int index)
    {
        Log.Debug("[DoubleCollection] RemoveAt entered with index={Index}", index);
        WritePreamble();
        _items.RemoveAt(index);
        WritePostscript();
        Log.Information("[DoubleCollection] RemoveAt completed, removed index={Index}, new Count={Count}", index, _items.Count);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        Log.Debug("[DoubleCollection] IEnumerable.GetEnumerator entered");
        var result = GetEnumerator();
        Log.Debug("[DoubleCollection] IEnumerable.GetEnumerator returning enumerator");
        return result;
    }

    int IList.Add(object? value)
    {
        Log.Debug("[DoubleCollection] IList.Add entered with value={Value}", value);
        Add(ConvertToDouble(value));
        var result = _items.Count - 1;
        Log.Information("[DoubleCollection] IList.Add returning index={Index}", result);
        return result;
    }

    bool IList.Contains(object? value)
    {
        Log.Debug("[DoubleCollection] IList.Contains entered with value={Value}", value);
        var result = value is double numeric && Contains(numeric);
        Log.Debug("[DoubleCollection] IList.Contains returning {Result} for value={Value}", result, value);
        return result;
    }

    int IList.IndexOf(object? value)
    {
        Log.Debug("[DoubleCollection] IList.IndexOf entered with value={Value}", value);
        var result = value is double numeric ? IndexOf(numeric) : -1;
        Log.Debug("[DoubleCollection] IList.IndexOf returning {Index} for value={Value}", result, value);
        return result;
    }

    void IList.Insert(int index, object? value)
    {
        Log.Debug("[DoubleCollection] IList.Insert entered with index={Index}, value={Value}", index, value);
        Insert(index, ConvertToDouble(value));
        Log.Debug("[DoubleCollection] IList.Insert completed");
    }

    void IList.Remove(object? value)
    {
        Log.Debug("[DoubleCollection] IList.Remove entered with value={Value}", value);
        if (value is double numeric)
        {
            Log.Debug("[DoubleCollection] IList.Remove removing numeric value={Value}", numeric);
            _ = Remove(numeric);
        }
        else
        {
            Log.Debug("[DoubleCollection] IList.Remove early return - value is not double");
        }
    }

    void ICollection.CopyTo(Array array, int index)
    {
        Log.Debug("[DoubleCollection] ICollection.CopyTo entered with index={Index}, Count={Count}", index, _items.Count);
        ReadPreamble();
        ((ICollection)_items).CopyTo(array, index);
        Log.Debug("[DoubleCollection] ICollection.CopyTo completed, copied {Count} items", _items.Count);
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[DoubleCollection] CreateInstanceCore entered");
        var result = new DoubleCollection();
        Log.Information("[DoubleCollection] CreateInstanceCore returning new DoubleCollection instance");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[DoubleCollection] CloneCore entered with source={SourceType}", source.GetType().Name);
        if (source is not DoubleCollection collection)
        {
            Log.Warning("[DoubleCollection] CloneCore early return - source is not DoubleCollection, type={SourceType}", source.GetType().Name);
            return;
        }

        _items.Clear();
        Log.Debug("[DoubleCollection] CloneCore cleared target collection");
        _items.AddRange(collection._items);
        Log.Information("[DoubleCollection] CloneCore completed, cloned {ItemCount} items", collection._items.Count);
    }

    public override string ToString()
    {
        Log.Debug("[DoubleCollection] ToString entered");
        var result = string.Join(",", _items.ConvertAll(static value => value.ToString(CultureInfo.InvariantCulture)));
        Log.Debug("[DoubleCollection] ToString returning string of length {Length}", result.Length);
        return result;
    }

    private static double ConvertToDouble(object? value)
    {
        Log.Debug("[DoubleCollection] ConvertToDouble entered with value={Value}, type={TypeName}", value, value?.GetType().Name ?? "null");
        var result = value switch
        {
            double numeric => numeric,
            float numeric => numeric,
            int numeric => numeric,
            long numeric => numeric,
            decimal numeric => (double)numeric,
            string text => double.Parse(text, CultureInfo.InvariantCulture),
            _ => throw new ArgumentException("DoubleCollection values must be numeric.", nameof(value))
        };
        Log.Debug("[DoubleCollection] ConvertToDouble returning {Result}", result);
        return result;
    }
}