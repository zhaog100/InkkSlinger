using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class RepeatButton : Button, IUiRootUpdateParticipant
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RepeatButton>();

    public static readonly DependencyProperty RepeatDelayProperty =
        DependencyProperty.Register(
            nameof(RepeatDelay),
            typeof(float),
            typeof(RepeatButton),
            new FrameworkPropertyMetadata(
                0.35f,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public static readonly DependencyProperty RepeatIntervalProperty =
        DependencyProperty.Register(
            nameof(RepeatInterval),
            typeof(float),
            typeof(RepeatButton),
            new FrameworkPropertyMetadata(
                0.05f,
                coerceValueCallback: static (_, value) => value is float v && v > 0f ? v : 0.05f));

    private float _heldSeconds;
    private bool _repeatStarted;

    public float RepeatDelay
    {
        get => GetValue<float>(RepeatDelayProperty);
        set => SetValue(RepeatDelayProperty, value);
    }

    public float RepeatInterval
    {
        get => GetValue<float>(RepeatIntervalProperty);
        set => SetValue(RepeatIntervalProperty, value);
    }

    public override void Update(GameTime gameTime)
    {
        Log.Debug("[RepeatButton] Update entry gameTime={GameTime}", gameTime.TotalGameTime);
        base.Update(gameTime);
        UpdateRepeatState(gameTime);
        Log.Debug("[RepeatButton] Update exit");
    }

    bool IUiRootUpdateParticipant.IsFrameUpdateActive => IsEnabled && IsPressed;

    void IUiRootUpdateParticipant.UpdateFromUiRoot(GameTime gameTime)
    {
        Log.Debug("[RepeatButton] UpdateFromUiRoot entry gameTime={GameTime}", gameTime.TotalGameTime);
        RecordUpdateCallFromUiRoot();
        UpdateRepeatState(gameTime);
        Log.Debug("[RepeatButton] UpdateFromUiRoot exit");
    }

    private void UpdateRepeatState(GameTime gameTime)
    {
        Log.Debug("[RepeatButton] UpdateRepeatState entry gameTime={GameTime} isEnabled={IsEnabled} isPressed={IsPressed}", gameTime.TotalGameTime, IsEnabled, IsPressed);

        var isHeld = IsEnabled && IsPressed;
        Log.Debug("[RepeatButton] isHeld={IsHeld}", isHeld);

        if (!isHeld)
        {
            Log.Debug("[RepeatButton] Not held, resetting _heldSeconds={OldHeldSeconds} _repeatStarted={OldRepeatStarted}", _heldSeconds, _repeatStarted);
            _heldSeconds = 0f;
            _repeatStarted = false;
            Log.Debug("[RepeatButton] UpdateRepeatState early exit (not held)");
            return;
        }

        _heldSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;
        Log.Debug("[RepeatButton] Accumulated _heldSeconds={HeldSeconds} repeatDelay={RepeatDelay}", _heldSeconds, RepeatDelay);

        if (!_repeatStarted)
        {
            Log.Debug("[RepeatButton] Repeat not yet started, checking delay threshold");

            if (_heldSeconds < RepeatDelay)
            {
                Log.Debug("[RepeatButton] _heldSeconds={HeldSeconds} < RepeatDelay={Delay},UpdateRepeatState early exit (waiting for delay)", _heldSeconds, RepeatDelay);
                return;
            }

            Log.Information("[RepeatButton] Delay threshold met, transitioning to repeat phase _heldSeconds={HeldSeconds} RepeatDelay={Delay}", _heldSeconds, RepeatDelay);
            _repeatStarted = true;
            _heldSeconds -= RepeatDelay;
            Log.Debug("[RepeatButton] After delay subtract _heldSeconds={HeldSeconds}, firing OnClick", _heldSeconds);
            OnClick();
        }

        var fireCount = 0;
        while (_heldSeconds >= RepeatInterval)
        {
            _heldSeconds -= RepeatInterval;
            fireCount++;
            Log.Debug("[RepeatButton] Repeat fire #{FireCount}, _heldSeconds after subtract={HeldSeconds} repeatInterval={RepeatInterval}", fireCount, _heldSeconds, RepeatInterval);
            OnClick();
        }

        if (fireCount > 0)
        {
            Log.Information("[RepeatButton] RepeatButton fired {FireCount} times during repeat phase", fireCount);
        }

        Log.Debug("[RepeatButton] UpdateRepeatState exit _heldSeconds={HeldSeconds} _repeatStarted={RepeatStarted}", _heldSeconds, _repeatStarted);
    }

}
