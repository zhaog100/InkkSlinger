using InkkSlinger.Logging;

namespace InkkSlinger;

public class ToolTip : Popup
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ToolTip>();

    public ToolTip()
    {
        Log.Debug("[ToolTip] Constructor entry");
        CanDragMove = false;
        CanClose = false;
        DismissOnOutsideClick = true;
        PlacementMode = PopupPlacementMode.Bottom;
        TitleBarHeight = 0f;
        Title = string.Empty;
        Log.Debug("[ToolTip] Constructor completed with CanDragMove={CanDragMove}, CanClose={CanClose}, DismissOnOutsideClick={DismissOnOutsideClick}, PlacementMode={PlacementMode}, TitleBarHeight={TitleBarHeight}, Title={Title}", CanDragMove, CanClose, DismissOnOutsideClick, PlacementMode, TitleBarHeight, Title);
    }

    public void ShowFor(Panel host, UIElement target, float horizontalOffset = 0f, float verticalOffset = 6f)
    {
        Log.Debug("[ToolTip] ShowFor called with host={Host}, target={Target}, horizontalOffset={HorizontalOffset}, verticalOffset={VerticalOffset}", host, target, horizontalOffset, verticalOffset);

        PlacementTarget = target;
        Log.Debug("[ToolTip] ShowFor set PlacementTarget={PlacementTarget}", target);

        HorizontalOffset = horizontalOffset;
        Log.Debug("[ToolTip] ShowFor set HorizontalOffset={HorizontalOffset}", horizontalOffset);

        VerticalOffset = verticalOffset;
        Log.Debug("[ToolTip] ShowFor set VerticalOffset={VerticalOffset}", verticalOffset);

        Show(host);
        Log.Information("[ToolTip] ShowFor completed showing tooltip for target={Target}", target);
    }
}
