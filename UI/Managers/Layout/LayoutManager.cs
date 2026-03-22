using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class LayoutManager
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LayoutManager>();
    private readonly FrameworkElement _root;

    public LayoutManager(FrameworkElement root)
    {
        Log.Debug("[LayoutManager] Constructor entry with root={RootType}", root?.GetType().Name ?? "null");
        _root = root;
        Log.Debug("[LayoutManager] Constructor exit, _root assigned");
    }

    public void UpdateLayout(Vector2 viewportSize)
    {
        Log.Debug("[LayoutManager] UpdateLayout entry with viewportSize={ViewportX},{ViewportY}", viewportSize.X, viewportSize.Y);
        try
        {
            _root.Measure(viewportSize);
            Log.Debug("[LayoutManager] Measure called with viewportSize={ViewportX},{ViewportY}", viewportSize.X, viewportSize.Y);

            var layoutRect = new LayoutRect(0f, 0f, viewportSize.X, viewportSize.Y);
            _root.Arrange(layoutRect);
            Log.Debug("[LayoutManager] Arrange called with rect={RectX},{RectY},{RectWidth},{RectHeight}", layoutRect.X, layoutRect.Y, layoutRect.Width, layoutRect.Height);

            _root.UpdateLayout();
            Log.Debug("[LayoutManager] UpdateLayout completed successfully");

            Log.Information("[LayoutManager] Layout pass completed for viewport={ViewportX},{ViewportY}", viewportSize.X, viewportSize.Y);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[LayoutManager] Exception during layout update with viewportSize={ViewportX},{ViewportY}", viewportSize.X, viewportSize.Y);
            throw;
        }
    }
}
