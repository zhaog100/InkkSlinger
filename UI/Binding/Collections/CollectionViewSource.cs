using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class CollectionViewSource : INotifyPropertyChanged
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CollectionViewSource>();

    private object? _source;
    private Predicate<object?>? _filter;
    private ICollectionView? _view;

    public CollectionViewSource()
    {
        Log.Debug("[CollectionViewSource] Constructor entry");
        SortDescriptions.CollectionChanged += OnDescriptorCollectionChanged;
        GroupDescriptions.CollectionChanged += OnDescriptorCollectionChanged;
        Log.Debug("[CollectionViewSource] Constructor exit - SortDescriptions and GroupDescriptions handlers attached");
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public object? Source
    {
        get => _source;
        set
        {
            Log.Debug("[CollectionViewSource] Source setter entry - value={Value}", value);
            if (ReferenceEquals(_source, value))
            {
                Log.Debug("[CollectionViewSource] Source setter early return - value is same reference");
                return;
            }

            Log.Debug("[CollectionViewSource] Source setter - changing _source from={OldSource} to={NewSource}", _source, value);
            _source = value;
            RebuildView();
            OnPropertyChanged(nameof(Source));
            Log.Debug("[CollectionViewSource] Source setter exit");
        }
    }

    public Predicate<object?>? Filter
    {
        get => _filter;
        set
        {
            Log.Debug("[CollectionViewSource] Filter setter entry - value={Filter}", value);
            if (ReferenceEquals(_filter, value))
            {
                Log.Debug("[CollectionViewSource] Filter setter early return - value is same reference");
                return;
            }

            Log.Debug("[CollectionViewSource] Filter setter - changing _filter");
            _filter = value;
            if (_view != null)
            {
                Log.Debug("[CollectionViewSource] Filter setter - applying filter to existing view and refreshing");
                _view.Filter = value;
                _view.Refresh();
            }
            else
            {
                Log.Debug("[CollectionViewSource] Filter setter - no existing view, skipping filter application");
            }

            OnPropertyChanged(nameof(Filter));
            Log.Debug("[CollectionViewSource] Filter setter exit");
        }
    }

    public ObservableCollection<SortDescription> SortDescriptions { get; } = [];

    public ObservableCollection<GroupDescription> GroupDescriptions { get; } = [];

    public ICollectionView? View
    {
        get => _view;
        private set
        {
            Log.Debug("[CollectionViewSource] View setter entry - value={View}", value);
            if (ReferenceEquals(_view, value))
            {
                Log.Debug("[CollectionViewSource] View setter early return - value is same reference");
                return;
            }

            Log.Debug("[CollectionViewSource] View setter - changing _view");
            _view = value;
            OnPropertyChanged(nameof(View));
            Log.Debug("[CollectionViewSource] View setter exit");
        }
    }

    public void Refresh()
    {
        Log.Information("[CollectionViewSource] Refresh entry");
        if (_view == null)
        {
            Log.Debug("[CollectionViewSource] Refresh early return - _view is null");
            return;
        }

        Log.Debug("[CollectionViewSource] Refresh calling _view.Refresh()");
        _view.Refresh();
        Log.Information("[CollectionViewSource] Refresh exit");
    }

    private void RebuildView()
    {
        Log.Debug("[CollectionViewSource] RebuildView entry - _source={Source}", _source);
        var view = CollectionViewFactory.GetDefaultView(_source);
        if (view == null)
        {
            Log.Debug("[CollectionViewSource] RebuildView - GetDefaultView returned null, setting View to null");
            View = null;
            Log.Debug("[CollectionViewSource] RebuildView early return exit");
            return;
        }

        Log.Debug("[CollectionViewSource] RebuildView - GetDefaultView returned view, applying SortDescriptions Count={SortCount}", SortDescriptions.Count);
        view.SortDescriptions.Clear();
        for (var i = 0; i < SortDescriptions.Count; i++)
        {
            view.SortDescriptions.Add(SortDescriptions[i]);
            Log.Debug("[CollectionViewSource] RebuildView - added SortDescription[{Index}]", i);
        }

        Log.Debug("[CollectionViewSource] RebuildView - applying GroupDescriptions Count={GroupCount}", GroupDescriptions.Count);
        view.GroupDescriptions.Clear();
        for (var i = 0; i < GroupDescriptions.Count; i++)
        {
            view.GroupDescriptions.Add(GroupDescriptions[i]);
            Log.Debug("[CollectionViewSource] RebuildView - added GroupDescription[{Index}]", i);
        }

        Log.Debug("[CollectionViewSource] RebuildView - applying filter _filter={Filter}", _filter);
        view.Filter = _filter;
        view.Refresh();
        View = view;
        Log.Debug("[CollectionViewSource] RebuildView exit");
    }

    private void OnDescriptorCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[CollectionViewSource] OnDescriptorCollectionChanged entry - sender={Sender}, action={Action}", sender, e?.Action);
        _ = sender;
        _ = e;
        if (_view == null)
        {
            Log.Debug("[CollectionViewSource] OnDescriptorCollectionChanged early return - _view is null");
            return;
        }

        Log.Debug("[CollectionViewSource] OnDescriptorCollectionChanged - triggering RebuildView");
        RebuildView();
        Log.Debug("[CollectionViewSource] OnDescriptorCollectionChanged exit");
    }

    private void OnPropertyChanged(string propertyName)
    {
        Log.Debug("[CollectionViewSource] OnPropertyChanged entry - propertyName={PropertyName}", propertyName);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        Log.Debug("[CollectionViewSource] OnPropertyChanged exit");
    }
}
