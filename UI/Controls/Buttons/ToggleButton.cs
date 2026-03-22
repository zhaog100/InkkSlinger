using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ToggleButton : Button
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ToggleButton>();
    private static readonly System.Lazy<Style> DefaultToggleButtonStyle = new(BuildDefaultToggleButtonStyle);

    public static readonly RoutedEvent CheckedEvent =
        new(nameof(Checked), RoutingStrategy.Bubble);

    public static readonly RoutedEvent UncheckedEvent =
        new(nameof(Unchecked), RoutingStrategy.Bubble);

    public static readonly RoutedEvent IndeterminateEvent =
        new(nameof(Indeterminate), RoutingStrategy.Bubble);

    public new static readonly DependencyProperty IsCheckedProperty =
        DependencyProperty.Register(
            nameof(IsChecked),
            typeof(bool?),
            typeof(ToggleButton),
            new FrameworkPropertyMetadata(
                false as bool?,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    Log.Debug("[ToggleButton] IsCheckedProperty property changed: NewValue={NewValue}", args.NewValue);
                    if (dependencyObject is not ToggleButton toggleButton)
                    {
                        Log.Warning("[ToggleButton] IsCheckedProperty changed but dependencyObject is not ToggleButton, returning early");
                        return;
                    }

                    toggleButton.OnIsCheckedChanged((bool?)args.NewValue);
                }));

    public static readonly DependencyProperty IsThreeStateProperty =
        DependencyProperty.Register(
            nameof(IsThreeState),
            typeof(bool),
            typeof(ToggleButton),
            new FrameworkPropertyMetadata(false));

    public event System.EventHandler<RoutedSimpleEventArgs> Checked
    {
        add
        {
            Log.Debug("[ToggleButton] Adding Checked event handler");
            AddHandler(CheckedEvent, value);
        }
        remove
        {
            Log.Debug("[ToggleButton] Removing Checked event handler");
            RemoveHandler(CheckedEvent, value);
        }
    }

    public event System.EventHandler<RoutedSimpleEventArgs> Unchecked
    {
        add
        {
            Log.Debug("[ToggleButton] Adding Unchecked event handler");
            AddHandler(UncheckedEvent, value);
        }
        remove
        {
            Log.Debug("[ToggleButton] Removing Unchecked event handler");
            RemoveHandler(UncheckedEvent, value);
        }
    }

    public event System.EventHandler<RoutedSimpleEventArgs> Indeterminate
    {
        add
        {
            Log.Debug("[ToggleButton] Adding Indeterminate event handler");
            AddHandler(IndeterminateEvent, value);
        }
        remove
        {
            Log.Debug("[ToggleButton] Removing Indeterminate event handler");
            RemoveHandler(IndeterminateEvent, value);
        }
    }

    public bool IsThreeState
    {
        get
        {
            var value = GetValue<bool>(IsThreeStateProperty);
            Log.Debug("[ToggleButton] IsThreeState getter returned {IsThreeState}", value);
            return value;
        }
        set
        {
            Log.Debug("[ToggleButton] IsThreeState setter called with {IsThreeState}", value);
            SetValue(IsThreeStateProperty, value);
        }
    }

    public new bool? IsChecked
    {
        get
        {
            var value = GetValue<bool?>(IsCheckedProperty);
            Log.Debug("[ToggleButton] IsChecked getter returned {IsChecked}", value);
            return value;
        }
        set
        {
            Log.Debug("[ToggleButton] IsChecked setter called with {IsChecked}", value);
            SetValue(IsCheckedProperty, value);
        }
    }

    protected virtual void OnToggle()
    {
        Log.Debug("[ToggleButton] OnToggle called. Current IsChecked={IsChecked}, IsThreeState={IsThreeState}", IsChecked, IsThreeState);
        IsChecked = IsChecked switch
        {
            true => IsThreeState ? null : false,
            false => true,
            null => false
        };
        Log.Debug("[ToggleButton] OnToggle completed. New IsChecked={IsChecked}", IsChecked);
    }

    protected override void OnClick()
    {
        Log.Debug("[ToggleButton] OnClick called");
        OnToggle();
        Log.Debug("[ToggleButton] OnClick invoking base.OnClick");
        base.OnClick();
        Log.Information("[ToggleButton] OnClick completed");
    }

    protected virtual void OnIsCheckedChanged(bool? isChecked)
    {
        Log.Debug("[ToggleButton] OnIsCheckedChanged called with isChecked={IsChecked}", isChecked);
        var routedEvent = isChecked switch
        {
            true => CheckedEvent,
            false => UncheckedEvent,
            null => IndeterminateEvent
        };
        Log.Debug("[ToggleButton] OnIsCheckedChanged resolved routedEvent={RoutedEvent}", routedEvent.Name);
        RaiseRoutedEvent(routedEvent, new RoutedSimpleEventArgs(routedEvent));
        Log.Information("[ToggleButton] OnIsCheckedChanged completed, raised {RoutedEventName}", routedEvent.Name);
    }

    protected override Style? GetFallbackStyle()
    {
        Log.Debug("[ToggleButton] GetFallbackStyle called");
        var style = DefaultToggleButtonStyle.Value;
        Log.Debug("[ToggleButton] GetFallbackStyle returning style with TriggerCount={TriggerCount}", style.Triggers.Count);
        return style;
    }

    private static Style BuildDefaultToggleButtonStyle()
    {
        Log.Debug("[ToggleButton] BuildDefaultToggleButtonStyle called");
        var style = new Style(typeof(ToggleButton));

        Log.Debug("[ToggleButton] Building checked trigger: IsCheckedProperty={IsCheckedProperty}, triggerValue={TriggerValue}", true);
        var checkedTrigger = new Trigger(IsCheckedProperty, true);
        checkedTrigger.Setters.Add(new Setter(BackgroundProperty, new Color(48, 85, 58)));
        checkedTrigger.Setters.Add(new Setter(BorderBrushProperty, new Color(131, 217, 161)));

        Log.Debug("[ToggleButton] Building hover trigger: IsMouseOverProperty={IsMouseOverProperty}", true);
        var hoverTrigger = new Trigger(IsMouseOverProperty, true);
        hoverTrigger.Setters.Add(new Setter(BackgroundProperty, new Color(66, 66, 66)));

        Log.Debug("[ToggleButton] Building pressed trigger: IsPressedProperty={IsPressedProperty}", true);
        var pressedTrigger = new Trigger(IsPressedProperty, true);
        pressedTrigger.Setters.Add(new Setter(BackgroundProperty, new Color(28, 28, 28)));

        Log.Debug("[ToggleButton] Building disabled trigger: IsEnabledProperty={IsEnabledProperty}", false);
        var disabledTrigger = new Trigger(IsEnabledProperty, false);
        disabledTrigger.Setters.Add(new Setter(BackgroundProperty, new Color(34, 34, 34)));
        disabledTrigger.Setters.Add(new Setter(ForegroundProperty, new Color(180, 180, 180)));

        Log.Debug("[ToggleButton] Adding {Count} triggers to style", 4);
        style.Triggers.Add(checkedTrigger);
        style.Triggers.Add(hoverTrigger);
        style.Triggers.Add(pressedTrigger);
        style.Triggers.Add(disabledTrigger);

        Log.Information("[ToggleButton] BuildDefaultToggleButtonStyle completed with {TriggerCount} triggers", style.Triggers.Count);
        return style;
    }
}
