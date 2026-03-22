using System;
using System.Collections.Concurrent;
using System.IO;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;

namespace InkkSlinger;

public class Image : SurfacePresenterBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Image>();

    public static readonly DependencyProperty SourceProperty =
        DependencyProperty.Register(
            nameof(Source),
            typeof(ImageSource),
            typeof(Image),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    Log.Debug("[Image] SourceProperty property changed on dependencyObject={DependencyObjectType}", dependencyObject?.GetType().Name ?? "null");
                    if (dependencyObject is Image image)
                    {
                        Log.Debug("[Image] InvalidateResolvedSurfaceCache called on image");
                        image.InvalidateResolvedSurfaceCache();
                    }
                }));

    public ImageSource? Source
    {
        get
        {
            Log.Debug("[Image] Source getter called");
            var value = GetValue<ImageSource>(SourceProperty);
            Log.Debug("[Image] Source getter returning value={SourceValue}", value != null ? value.GetType().Name : "null");
            return value;
        }
        set
        {
            Log.Debug("[Image] Source setter called with value={SourceValue}", value != null ? value.GetType().Name : "null");
            SetValue(SourceProperty, value);
            Log.Debug("[Image] Source setter completed");
        }
    }

    protected override ImageSource? RequestedSurface
    {
        get
        {
            Log.Debug("[Image] RequestedSurface getter called");
            var surface = Source;
            Log.Debug("[Image] RequestedSurface returning Source={SourceType}", surface != null ? surface.GetType().Name : "null");
            return surface;
        }
    }
}
