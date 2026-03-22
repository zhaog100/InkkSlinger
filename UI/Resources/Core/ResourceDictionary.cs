using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ResourceDictionary : IDictionary<object, object>
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ResourceDictionary>();

    private readonly Dictionary<object, object> _resources = new();
    private readonly List<ResourceDictionary> _mergedDictionaries = new();
    private readonly ReadOnlyCollection<ResourceDictionary> _readonlyMergedDictionaries;
    private int _notificationDeferralDepth;
    private bool _hasDeferredChange;
    private bool _suppressChangedNotifications;

    public ResourceDictionary()
    {
        Log.Debug("[ResourceDictionary] ResourceDictionary constructed with mergedDictionaries count={MergedDictionariesCount}", _mergedDictionaries.Count);
        _readonlyMergedDictionaries = _mergedDictionaries.AsReadOnly();
    }

    public event EventHandler<ResourceDictionaryChangedEventArgs>? Changed;

    public IReadOnlyList<ResourceDictionary> MergedDictionaries => _readonlyMergedDictionaries;

    public object this[object key]
    {
        get
        {
            Log.Debug("[ResourceDictionary] Indexer getter for key={Key}", key);
            return _resources[key];
        }
        set
        {
            Log.Debug("[ResourceDictionary] Indexer setter for key={Key}", key);
            var action = _resources.ContainsKey(key)
                ? ResourceDictionaryChangeAction.Update
                : ResourceDictionaryChangeAction.Add;

            Log.Debug("[ResourceDictionary] Indexer set action={Action} for key={Key}", action, key);
            _resources[key] = value;
            OnChanged(new ResourceDictionaryChangedEventArgs(action, key));
        }
    }

    public ICollection<object> Keys => _resources.Keys;

    public ICollection<object> Values => _resources.Values;

    public int Count => _resources.Count;

    public bool IsReadOnly => false;

    public void ReplaceContents(
        IEnumerable<KeyValuePair<object, object>> entries,
        IEnumerable<ResourceDictionary>? mergedDictionaries = null,
        bool notifyChanged = true)
    {
        Log.Debug("[ResourceDictionary] ReplaceContents called with notifyChanged={NotifyChanged}", notifyChanged);
        ArgumentNullException.ThrowIfNull(entries);

        var previousSuppression = _suppressChangedNotifications;
        _suppressChangedNotifications = !notifyChanged;
        Log.Debug("[ResourceDictionary] ReplaceContents suppression: previous={PreviousSuppression}, new={NewSuppression}", previousSuppression, _suppressChangedNotifications);
        try
        {
            using var _ = new NotificationDeferral(this);
            Log.Debug("[ResourceDictionary] ReplaceContents notification deferral entered");

            ClearMergedDictionariesCore();
            _resources.Clear();
            Log.Debug("[ResourceDictionary] ReplaceContents cleared existing resources and merged dictionaries");

            foreach (var entry in entries)
            {
                _resources[entry.Key] = entry.Value;
                Log.Debug("[ResourceDictionary] ReplaceContents added entry key={Key}", entry.Key);
            }

            if (mergedDictionaries != null)
            {
                Log.Debug("[ResourceDictionary] ReplaceContents processing mergedDictionaries");
                foreach (var dictionary in mergedDictionaries)
                {
                    AddMergedDictionaryCore(dictionary);
                    Log.Debug("[ResourceDictionary] ReplaceContents added merged dictionary");
                }
            }
            else
            {
                Log.Debug("[ResourceDictionary] ReplaceContents mergedDictionaries is null, skipping");
            }

            if (notifyChanged)
            {
                _hasDeferredChange = true;
                Log.Debug("[ResourceDictionary] ReplaceContents marked deferred change");
            }
            else
            {
                Log.Debug("[ResourceDictionary] ReplaceContents notifyChanged is false, no deferred change set");
            }
        }
        finally
        {
            Log.Debug("[ResourceDictionary] ReplaceContents finally block restoring suppression to={PreviousSuppression}", previousSuppression);
            _suppressChangedNotifications = previousSuppression;
            if (!notifyChanged)
            {
                _hasDeferredChange = false;
                Log.Debug("[ResourceDictionary] ReplaceContents cleared deferred change since notifyChanged=false");
            }
        }
    }

    public void AddMergedDictionary(ResourceDictionary dictionary)
    {
        Log.Debug("[ResourceDictionary] AddMergedDictionary called");
        AddMergedDictionaryCore(dictionary);
        OnChanged(new ResourceDictionaryChangedEventArgs(ResourceDictionaryChangeAction.MergeChanged, null));
        Log.Information("[ResourceDictionary] MergedDictionary added");
    }

    public bool RemoveMergedDictionary(ResourceDictionary dictionary)
    {
        Log.Debug("[ResourceDictionary] RemoveMergedDictionary called for dictionary={Dictionary}", dictionary);
        if (!_mergedDictionaries.Remove(dictionary))
        {
            Log.Debug("[ResourceDictionary] RemoveMergedDictionary dictionary not found in mergedDictionaries, returning false");
            return false;
        }

        dictionary.Changed -= OnMergedDictionaryChanged;
        OnChanged(new ResourceDictionaryChangedEventArgs(ResourceDictionaryChangeAction.MergeChanged, null));
        Log.Information("[ResourceDictionary] MergedDictionary removed");
        return true;
    }

    public void Add(object key, object value)
    {
        Log.Debug("[ResourceDictionary] Add called with key={Key}", key);
        _resources.Add(key, value);
        OnChanged(new ResourceDictionaryChangedEventArgs(ResourceDictionaryChangeAction.Add, key));
        Log.Information("[ResourceDictionary] Resource added with key={Key}", key);
    }

    public void Add(KeyValuePair<object, object> item)
    {
        Log.Debug("[ResourceDictionary] Add(KeyValuePair) called with key={Key}", item.Key);
        Add(item.Key, item.Value);
    }

    public void Clear()
    {
        Log.Debug("[ResourceDictionary] Clear called, current count={Count}", _resources.Count);
        if (_resources.Count == 0)
        {
            Log.Debug("[ResourceDictionary] Clear early return, resources already empty");
            return;
        }

        _resources.Clear();
        OnChanged(new ResourceDictionaryChangedEventArgs(ResourceDictionaryChangeAction.Clear, null));
        Log.Information("[ResourceDictionary] Resources cleared");
    }

    public bool Contains(KeyValuePair<object, object> item)
    {
        Log.Debug("[ResourceDictionary] Contains called for key={Key}", item.Key);
        var result = _resources.ContainsKey(item.Key);
        Log.Debug("[ResourceDictionary] Contains returning {Result} for key={Key}", result, item.Key);
        return result;
    }

    public bool ContainsKey(object key)
    {
        Log.Debug("[ResourceDictionary] ContainsKey called for key={Key}", key);
        if (_resources.ContainsKey(key))
        {
            Log.Debug("[ResourceDictionary] ContainsKey found in _resources, returning true");
            return true;
        }

        FindInMergedDictionaries(key, out var found);
        Log.Debug("[ResourceDictionary] ContainsKey found={Found} after checking merged dictionaries", found);
        return found;
    }

    public void CopyTo(KeyValuePair<object, object>[] array, int arrayIndex)
    {
        Log.Debug("[ResourceDictionary] CopyTo called with arrayIndex={ArrayIndex}", arrayIndex);
        ((ICollection<KeyValuePair<object, object>>)_resources).CopyTo(array, arrayIndex);
        Log.Debug("[ResourceDictionary] CopyTo completed");
    }

    public IEnumerator<KeyValuePair<object, object>> GetEnumerator()
    {
        Log.Debug("[ResourceDictionary] GetEnumerator called");
        return _resources.GetEnumerator();
    }

    public bool Remove(object key)
    {
        Log.Debug("[ResourceDictionary] Remove called for key={Key}", key);
        if (!_resources.Remove(key))
        {
            Log.Debug("[ResourceDictionary] Remove key={Key} not found, returning false", key);
            return false;
        }

        OnChanged(new ResourceDictionaryChangedEventArgs(ResourceDictionaryChangeAction.Remove, key));
        Log.Information("[ResourceDictionary] Resource removed with key={Key}", key);
        return true;
    }

    public bool Remove(KeyValuePair<object, object> item)
    {
        Log.Debug("[ResourceDictionary] Remove(KeyValuePair) called for key={Key}", item.Key);
        return Remove(item.Key);
    }

    public bool TryGetValue(object key, out object value)
    {
        Log.Debug("[ResourceDictionary] TryGetValue called for key={Key}", key);
        if (_resources.TryGetValue(key, out var directValue))
        {
            value = directValue!;
            Log.Debug("[ResourceDictionary] TryGetValue found in _resources, value={Value}", value);
            return true;
        }

        var merged = FindInMergedDictionaries(key, out var found);
        value = merged!;
        Log.Debug("[ResourceDictionary] TryGetValue found={Found} in merged dictionaries", found);
        return found;
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        Log.Debug("[ResourceDictionary] IEnumerable.GetEnumerator called");
        return _resources.GetEnumerator();
    }

    private object? FindInMergedDictionaries(object key, out bool found)
    {
        Log.Debug("[ResourceDictionary] FindInMergedDictionaries called for key={Key}, mergedCount={MergedCount}", key, _mergedDictionaries.Count);
        for (var index = _mergedDictionaries.Count - 1; index >= 0; index--)
        {
            var dictionary = _mergedDictionaries[index];
            if (dictionary.TryGetValue(key, out var value))
            {
                found = true;
                Log.Debug("[ResourceDictionary] FindInMergedDictionaries found key={Key} at index={Index}", key, index);
                return value;
            }
        }

        found = false;
        Log.Debug("[ResourceDictionary] FindInMergedDictionaries key={Key} not found in any merged dictionary", key);
        return null;
    }

    private bool ContainsMergedDictionaryReference(ResourceDictionary target)
    {
        Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReference called for target={Target}", target);
        var visited = new HashSet<ResourceDictionary>();
        var result = ContainsMergedDictionaryReferenceCore(this, target, visited);
        Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReference returning {Result}", result);
        return result;
    }

    private static bool ContainsMergedDictionaryReferenceCore(
        ResourceDictionary current,
        ResourceDictionary target,
        HashSet<ResourceDictionary> visited)
    {
        Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReferenceCore called, visited count={VisitedCount}", visited.Count);
        if (!visited.Add(current))
        {
            Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReferenceCore current already visited, returning false");
            return false;
        }

        foreach (var merged in current._mergedDictionaries)
        {
            Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReferenceCore checking merged dictionary");
            if (ReferenceEquals(merged, target))
            {
                Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReferenceCore found reference equals target, returning true");
                return true;
            }

            if (ContainsMergedDictionaryReferenceCore(merged, target, visited))
            {
                Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReferenceCore recursive call returned true");
                return true;
            }
        }

        Log.Debug("[ResourceDictionary] ContainsMergedDictionaryReferenceCore no reference found, returning false");
        return false;
    }

    private void OnMergedDictionaryChanged(object? sender, ResourceDictionaryChangedEventArgs e)
    {
        Log.Debug("[ResourceDictionary] OnMergedDictionaryChanged called with key={Key}", e.Key);
        OnChanged(new ResourceDictionaryChangedEventArgs(ResourceDictionaryChangeAction.MergeChanged, e.Key));
    }

    private void OnChanged(ResourceDictionaryChangedEventArgs args)
    {
        Log.Debug("[ResourceDictionary] OnChanged called with action={Action}, key={Key}, suppressNotifications={SuppressNotifications}, deferralDepth={DeferralDepth}",
            args.Action, args.Key, _suppressChangedNotifications, _notificationDeferralDepth);
        if (_suppressChangedNotifications)
        {
            Log.Debug("[ResourceDictionary] OnChanged early return, notifications suppressed");
            return;
        }

        if (_notificationDeferralDepth > 0)
        {
            _hasDeferredChange = true;
            Log.Debug("[ResourceDictionary] OnChanged deferred, setting _hasDeferredChange=true, deferralDepth={DeferralDepth}", _notificationDeferralDepth);
            return;
        }

        Log.Debug("[ResourceDictionary] OnChanged invoking Changed event");
        Changed?.Invoke(this, args);
    }

    private void AddMergedDictionaryCore(ResourceDictionary dictionary)
    {
        Log.Debug("[ResourceDictionary] AddMergedDictionaryCore called");
        ArgumentNullException.ThrowIfNull(dictionary);

        if (ReferenceEquals(dictionary, this))
        {
            Log.Error("[ResourceDictionary] AddMergedDictionaryCore self-reference detected");
            throw new InvalidOperationException("A ResourceDictionary cannot merge itself.");
        }

        if (dictionary.ContainsMergedDictionaryReference(this))
        {
            Log.Error("[ResourceDictionary] AddMergedDictionaryCore cycle detected");
            throw new InvalidOperationException("A ResourceDictionary merge cannot introduce a cycle.");
        }

        _mergedDictionaries.Add(dictionary);
        dictionary.Changed += OnMergedDictionaryChanged;
        Log.Information("[ResourceDictionary] AddMergedDictionaryCore added dictionary, mergedCount={MergedCount}", _mergedDictionaries.Count);
    }

    private void ClearMergedDictionariesCore()
    {
        Log.Debug("[ResourceDictionary] ClearMergedDictionariesCore called with mergedCount={MergedCount}", _mergedDictionaries.Count);
        foreach (var dictionary in _mergedDictionaries)
        {
            dictionary.Changed -= OnMergedDictionaryChanged;
            Log.Debug("[ResourceDictionary] ClearMergedDictionariesCore detached Changed handler from dictionary");
        }

        _mergedDictionaries.Clear();
        Log.Information("[ResourceDictionary] ClearMergedDictionariesCore cleared all merged dictionaries");
    }

    private void BeginNotificationDeferral()
    {
        _notificationDeferralDepth++;
        Log.Debug("[ResourceDictionary] BeginNotificationDeferral, depth now={Depth}", _notificationDeferralDepth);
    }

    private void EndNotificationDeferral()
    {
        Log.Debug("[ResourceDictionary] EndNotificationDeferral called, current depth={Depth}", _notificationDeferralDepth);
        if (_notificationDeferralDepth == 0)
        {
            Log.Debug("[ResourceDictionary] EndNotificationDeferral early return, depth already 0");
            return;
        }

        _notificationDeferralDepth--;
        Log.Debug("[ResourceDictionary] EndNotificationDeferral decremented depth to={Depth}", _notificationDeferralDepth);
        if (_notificationDeferralDepth != 0 || !_hasDeferredChange || _suppressChangedNotifications)
        {
            Log.Debug("[ResourceDictionary] EndNotificationDeferral skipping fire: depth={Depth}, hasDeferredChange={HasDeferredChange}, suppressNotifications={SuppressNotifications}",
                _notificationDeferralDepth, _hasDeferredChange, _suppressChangedNotifications);
            return;
        }

        _hasDeferredChange = false;
        Log.Debug("[ResourceDictionary] EndNotificationDeferral firing deferred Changed event");
        Changed?.Invoke(this, new ResourceDictionaryChangedEventArgs(ResourceDictionaryChangeAction.MergeChanged, null));
    }

    private sealed class NotificationDeferral : IDisposable
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<NotificationDeferral>();

        private readonly ResourceDictionary _owner;
        private bool _disposed;

        public NotificationDeferral(ResourceDictionary owner)
        {
            Log.Debug("[NotificationDeferral] Constructed with owner");
            _owner = owner;
            _owner.BeginNotificationDeferral();
        }

        public void Dispose()
        {
            Log.Debug("[NotificationDeferral] Dispose called, disposed={Disposed}", _disposed);
            if (_disposed)
            {
                Log.Debug("[NotificationDeferral] Dispose early return, already disposed");
                return;
            }

            _disposed = true;
            _owner.EndNotificationDeferral();
            Log.Debug("[NotificationDeferral] Dispose completed, notification deferral ended");
        }
    }
}
