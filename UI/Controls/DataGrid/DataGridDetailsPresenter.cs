using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class DataGridDetailsPresenter : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridDetailsPresenter>();

    public static readonly DependencyProperty IsVisibleDetailsProperty =
        DependencyProperty.Register(
            nameof(IsVisibleDetails),
            typeof(bool),
            typeof(DataGridDetailsPresenter),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public bool IsVisibleDetails
    {
        get
        {
            Log.Debug("[DataGridDetailsPresenter] IsVisibleDetails getter returning value={Value}", GetValue<bool>(IsVisibleDetailsProperty));
            return GetValue<bool>(IsVisibleDetailsProperty);
        }
        set
        {
            Log.Debug("[DataGridDetailsPresenter] IsVisibleDetails setter called with value={Value}", value);
            SetValue(IsVisibleDetailsProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[DataGridDetailsPresenter] MeasureOverride entry with availableSize={AvailableSize}", availableSize);

        if (!IsVisibleDetails)
        {
            Log.Debug("[DataGridDetailsPresenter] MeasureOverride early return - IsVisibleDetails is false, returning Vector2.Zero");
            return Vector2.Zero;
        }

        var result = base.MeasureOverride(availableSize);
        Log.Debug("[DataGridDetailsPresenter] MeasureOverride exit returning result={Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[DataGridDetailsPresenter] ArrangeOverride entry with finalSize={FinalSize}", finalSize);

        if (!IsVisibleDetails)
        {
            Log.Debug("[DataGridDetailsPresenter] ArrangeOverride early return - IsVisibleDetails is false, content will be collapsed");

            if (ContentElement is FrameworkElement content)
            {
                Log.Debug("[DataGridDetailsPresenter] ArrangeOverride collapsing content element with zero bounds");
                content.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, 0f, 0f));
            }

            return Vector2.Zero;
        }

        var result = base.ArrangeOverride(finalSize);
        Log.Debug("[DataGridDetailsPresenter] ArrangeOverride exit returning result={Result}", result);
        return result;
    }
}
