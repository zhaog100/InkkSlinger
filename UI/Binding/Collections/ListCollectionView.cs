using System.Collections;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class ListCollectionView : CollectionView
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ListCollectionView>();

    public ListCollectionView(IEnumerable source)
        : base(source)
    {
        Log.Debug("[ListCollectionView] Constructor entered with source={SourceType}", source?.GetType().Name ?? "null");
        Log.Information("[ListCollectionView] ListCollectionView created with source type {SourceType}", source?.GetType().Name ?? "null");
    }
}
